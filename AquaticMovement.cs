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
    private static bool HasAquatic(GameObject character) =>
        RacialTraits.HasTrait<Aquatic>(character);

    // The native path search omits the mover from its neighbor collision query.
    [ThreadStatic] private static bool planningAquaticPath;

    [HarmonyPatch(typeof(PathfindingEntity), nameof(PathfindingEntity.SetTargetPosition))]
    private static class AquaticRoute
    {
        private static void Prefix(PathfindingEntity __instance, out bool __state)
        {
            __state = planningAquaticPath;
            planningAquaticPath = HasAquatic(__instance.gameObject);
        }

        private static void Finalizer(bool __state) => planningAquaticPath = __state;
    }

    [HarmonyPatch(typeof(TurfCollider), nameof(TurfCollider.TryGetImpassableColliders))]
    private static class RouteBlockers
    {
        private static void Postfix(List<TurfCollider> impassableTurfColliders, ref bool __result)
        {
            if (!__result || !planningAquaticPath) return;
            impassableTurfColliders.RemoveAll(IsWater);
            __result = impassableTurfColliders.Count != 0;
        }
    }

    // Deep river, lake and swamp tiles carry SeasonWater on the collider's own object.
    // Other objects can share that grid position, including walls and creatures.
    internal static bool IsWater(TurfCollider collider) => collider.TryGetComponent<SeasonWater>(out _);

    private static bool StillBlocked(bool blocked, List<TurfCollider> blockers, EntityMover mover)
    {
        if (!blocked || !HasAquatic(mover.gameObject))
            return blocked;

        // The game's collision query returns a fresh list for this move.
        blockers.RemoveAll(IsWater);
        return blockers.Count != 0;
    }

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(EntityMover), nameof(EntityMover.TryMove));
        yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(EntityMover), "DoubleCheckAndAnimate"));
    }

    // Leave the query in place so Woodland Passage can wrap it. Our filter then
    // receives its result on both the initial step and the queued animation check.
    [HarmonyBefore("silverpine.woodlandpassage")]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var query = AccessTools.Method(typeof(TurfCollider), nameof(TurfCollider.TryGetImpassableColliders));
        var filter = AccessTools.Method(typeof(AquaticMovement), nameof(StillBlocked));
        var code = instructions.ToList();
        int call = code.FindIndex(i => i.Calls(query));
        if (call < 1 || code.FindLastIndex(i => i.Calls(query)) != call ||
            (code[call - 1].opcode != OpCodes.Ldloca_S && code[call - 1].opcode != OpCodes.Ldloca))
            throw new InvalidOperationException($"Cannot locate the movement blocker list in {original}.");

        var extra = new List<CodeInstruction>
        {
            new CodeInstruction(OpCodes.Ldloc, code[call - 1].operand),
            new CodeInstruction(OpCodes.Ldarg_0)
        };
        if (original.DeclaringType != typeof(EntityMover))
        {
            var mover = AccessTools.GetDeclaredFields(original.DeclaringType).Single(f => f.FieldType == typeof(EntityMover));
            extra.Add(new CodeInstruction(OpCodes.Ldfld, mover));
        }
        extra.Add(new CodeInstruction(OpCodes.Call, filter));
        code.InsertRange(call + 1, extra);
        return code;
    }

    // Silverpine also runs its lethal abyss check each turn spent in deep water.
    [HarmonyPatch(typeof(TurfCollider), nameof(TurfCollider.OnStayedOn))]
    private static class AquaticFooting
    {
        private static bool Prefix(TurfCollider __instance, GameObject caller) =>
            !__instance.abyss || !IsWater(__instance) || !HasAquatic(caller);
    }
}
