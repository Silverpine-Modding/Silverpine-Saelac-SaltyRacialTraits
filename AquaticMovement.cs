using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Silverpine.ModdingTools;
using UnityEngine;

namespace SaltyRacialTraits;

[HarmonyPatch]
internal static class AquaticMovement
{
    private static readonly Predicate<TurfCollider> IsWater =
        collider => collider.abyss && collider.TryGetComponent<SeasonWater>(out _);

    // ProcessNeighbors and the fallback destination callback don't receive the
    // requester. Resolve membership at most once per search, only near water.
    [ThreadStatic] private static Route route;

    private struct Route
    {
        internal GameObject Actor;
        private bool? aquatic;
        internal bool KnownLandWalker => aquatic == false;
        internal bool Aquatic => aquatic ??= RacialTraits.HasTrait<Aquatic>(Actor);
    }

    [HarmonyPatch]
    private static class Destination
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PathfindingEntity), nameof(PathfindingEntity.SetTargetPosition));
            yield return AccessTools.Method(typeof(PathfindingEntity), "OnWorldTileChanged");
        }

        private static void Prefix(PathfindingEntity __instance, out Route __state)
        {
            __state = route;
            route = new Route { Actor = __instance.gameObject };
        }

        private static void Finalizer(Route __state) => route = __state;
    }

    [HarmonyPatch(typeof(Pathfinding), nameof(Pathfinding.FindPath))]
    private static class Search
    {
        private static void Prefix(GameObject requester, out Route __state)
        {
            __state = route;
            if (requester != route.Actor)
                route = new Route { Actor = requester };
        }

        private static void Finalizer(Route __state) => route = __state;
    }

    private static bool StillBlocked(bool blocked, List<TurfCollider> blockers, EntityMover mover)
    {
        if (!blocked || (mover is null && route.KnownLandWalker) || !blockers.Exists(IsWater))
            return blocked;

        // Recheck the live mover when the queued animation starts. Only the
        // pathfinder can reuse a membership result across multiple queries.
        bool aquatic = mover is null ? route.Aquatic : RacialTraits.HasTrait<Aquatic>(mover.gameObject);
        if (!aquatic) return true;
        if (blockers.Count == 1) blockers.Clear();
        else blockers.RemoveAll(IsWater);
        return blockers.Count != 0;
    }

    private static bool StillOccupied(Vector2Int position, bool blocked)
    {
        if (!blocked || !route.Aquatic ||
            !TurfCollider.TryGetImpassableColliders(position, out var blockers) || !blockers.Exists(IsWater))
            return blocked;

        // The NPC may already be standing on the water during a map change.
        foreach (var blocker in blockers)
            if (!IsWater(blocker) && blocker.gameObject != route.Actor)
                return true;
        return false;
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(EntityMover), nameof(EntityMover.TryMove));
        yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(EntityMover), "DoubleCheckAndAnimate"));
        yield return AccessTools.Method(typeof(Pathfinding), "ProcessNeighbors");
        yield return AccessTools.Method(typeof(PathfindingEntity), nameof(PathfindingEntity.SetTargetPosition));
        yield return AccessTools.Method(typeof(PathfindingEntity), "OnWorldTileChanged");
        yield return typeof(PathfindingEntity).GetNestedTypes(BindingFlags.NonPublic)
            .SelectMany(AccessTools.GetDeclaredMethods)
            .Single(m => m.Name.StartsWith("<SetTargetPosition>", StringComparison.Ordinal) &&
                m.ReturnType == typeof(void) && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType == typeof(Vector2Int));
    }

    // Filter only the mover's own queries. Leave the calls in place so Woodland
    // Passage can wrap them, and unrelated queries in path rules stay vanilla.
    [HarmonyBefore("silverpine.woodlandpassage")]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var query = AccessTools.Method(typeof(TurfCollider), nameof(TurfCollider.TryGetImpassableColliders));
        var occupied = AccessTools.Method(typeof(TurfCollider), nameof(TurfCollider.HasImpassableCollider));
        var filter = AccessTools.Method(typeof(AquaticMovement), nameof(StillBlocked));
        var check = AccessTools.Method(typeof(AquaticMovement), nameof(StillOccupied));
        var type = original.DeclaringType;
        var queuedMover = type.DeclaringType == typeof(EntityMover)
            ? AccessTools.GetDeclaredFields(type).Single(f => f.FieldType == typeof(EntityMover)) : null;
        CodeInstruction previous = null;
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(occupied))
            {
                yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(instruction);
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Call, check);
                matches++;
            }
            else if (instruction.Calls(query))
            {
                if (previous?.opcode != OpCodes.Ldloca_S && previous?.opcode != OpCodes.Ldloca)
                    throw new InvalidOperationException($"Cannot locate the movement blocker list in {original}.");
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Ldloc, previous.operand);
                yield return new CodeInstruction(type == typeof(EntityMover) || queuedMover != null ? OpCodes.Ldarg_0 : OpCodes.Ldnull);
                if (queuedMover != null)
                    yield return new CodeInstruction(OpCodes.Ldfld, queuedMover);
                yield return new CodeInstruction(OpCodes.Call, filter);
                matches++;
            }
            else
                yield return instruction;
            previous = instruction;
        }
        if (matches == 0) throw new InvalidOperationException($"No collision query found in {original}.");
    }

    // Silverpine also runs its lethal abyss check each turn spent in deep water.
    [HarmonyPatch(typeof(TurfCollider), nameof(TurfCollider.OnStayedOn))]
    private static class AquaticFooting
    {
        private static bool Prefix(TurfCollider __instance, GameObject caller) =>
            !IsWater(__instance) || !RacialTraits.HasTrait<Aquatic>(caller);
    }
}
