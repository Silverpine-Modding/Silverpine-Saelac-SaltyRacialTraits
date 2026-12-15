using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SaltyRacialTraits;

public sealed class Aquatic : StatusEffect
{
    public override string Name => "Aquatic";
    public override string Description => "You can wade through deep water. Your clothing gets wet just as it does in bathwater.";
    public override string SpriteName => "soaked";

    private SoakClothesOnStep bathwater;
    private bool wading;

    private static Aquatic Current(StatusEffectsTarget effects)
    {
        if (!effects) return null;
        foreach (var effect in effects.statusEffects)
            if (effect is Aquatic aquatic) return aquatic;
        return null;
    }

    public override void OnApply()
    {
        var player = Player.Instance;
        if (player && player.statusEffectsTarget == target)
            RestoreContact(player);
    }

    private void RestoreContact(Player player)
    {
        // A save may restore the effect without OnApply. Subscribe only once.
        player.entityMover.OnReRegistration -= OnStep;
        player.entityMover.OnReRegistration += OnStep;
        UpdateContact(player, refresh: true);
    }

    public override void OnExpire()
    {
        var player = Player.Instance;
        if (!player || player.statusEffectsTarget != target) return;
        Detach(player);
        RefreshSprite(player);
    }

    private void Detach(Player player)
    {
        player.entityMover.OnReRegistration -= OnStep;
        if (bathwater) UnityEngine.Object.Destroy(bathwater.gameObject);
    }

    private void OnStep()
    {
        // The movement queue also re-registers a character after a blocked step.
        var player = Player.Instance;
        if (player && player.statusEffectsTarget == target && player.entityMover.Moved)
            UpdateContact(player, refresh: false);
    }

    public override void OnPostProcessTurn()
    {
        var player = Player.Instance;
        if (!player || player.statusEffectsTarget != target || player.entityMover.Moved) return;
        bool wasWading = wading;
        UpdateContact(player, refresh: false);
        // A stationary tile can freeze, thaw, or acquire a deck.
        if (wasWading != wading) RefreshSprite(player);
    }

    private static bool IsDeck(GameObject tile)
    {
        // Use the same prefab delimiters as SerializationManager without Split's arrays.
        var name = tile.name.AsSpan();
        int end = name.IndexOfAny(' ', '(');
        if (end >= 0) name = name.Slice(0, end);
        return name.SequenceEqual("prefab_tile_wood_bridge".AsSpan()) ||
            name.SequenceEqual("prefab_tile_wood".AsSpan()) || name.SequenceEqual("prefab_tile_rock".AsSpan());
    }

    private static bool OpenWater(Vector2Int position, GameObject character, out bool nativeSoak)
    {
        nativeSoak = false;
        if (!Turfs.TryGetTurfGameObjects(position, out var tiles)) return false;
        GameObject water = null;
        foreach (var tile in tiles)
        {
            if (tile != character && tile.TryGetComponent<TurfCollider>(out var collider) &&
                collider.abyss && !collider.passable && tile.TryGetComponent<SeasonWater>(out _))
            {
                water = tile;
                break;
            }
        }
        if (!water) return false;

        foreach (var tile in tiles)
        {
            if (tile == character) continue;
            if (tile != water && IsDeck(tile)) return false;
            if (tile.TryGetComponent<SoakClothesOnStep>(out _)) nativeSoak = true;
        }
        return true;
    }

    private void UpdateContact(Player player, bool refresh)
    {
        bool nativeSoak = false;
        wading = !player.entityMover.Flying &&
            OpenWater(player.transform.GetVector2IntPosition(), player.gameObject, out nativeSoak);
        if (wading && !nativeSoak)
        {
            // One unregistered child follows the player. The native handler uses
            // its position for season and splash, and owns all inventory rules.
            if (!bathwater)
            {
                var source = new GameObject("Aquatic water");
                source.transform.SetParent(player.transform, false);
                bathwater = source.AddComponent<SoakClothesOnStep>();
            }
            bathwater.OnSteppedOn(player.gameObject);
        }
        if (refresh) RefreshSprite(player);
    }

    private static void RefreshSprite(Player player)
    {
        var renderer = player.gameObject.GetSpriteRendererExtended();
        if (renderer && renderer.sprite && player.TryGetComponent<SubmergeVisualsHandler>(out var visuals))
            visuals.OnSpriteSet(renderer.sprite);
    }

    [HarmonyPatch(typeof(Player), nameof(Player.Teleport))]
    private static class TeleportPatch
    {
        private static void Postfix(Player __instance)
        {
            if (__instance == Player.Instance)
                Current(__instance.statusEffectsTarget)?.UpdateContact(__instance, refresh: true);
        }
    }

    [HarmonyPatch(typeof(EntityMover), nameof(EntityMover.Flying), MethodType.Setter)]
    private static class FlightPatch
    {
        private static void Prefix(EntityMover __instance, out bool __state) => __state = __instance.Flying;

        private static void Postfix(EntityMover __instance, bool __state)
        {
            var player = Player.Instance;
            if (player && player.entityMover == __instance && __state != __instance.Flying)
                Current(player.statusEffectsTarget)?.UpdateContact(player, refresh: true);
        }
    }

    [HarmonyPatch(typeof(StatusEffectsTarget), nameof(StatusEffectsTarget.Deserialize))]
    private static class LoadPatch
    {
        private static void Prefix(StatusEffectsTarget __instance, out Aquatic __state)
        {
            var player = Player.Instance;
            __state = player && player.statusEffectsTarget == __instance ? Current(__instance) : null;
        }

        private static void Postfix(StatusEffectsTarget __instance, Aquatic __state)
        {
            if (!__instance.TryGetComponent<Player>(out var player)) return;
            // Deserialization replaces the entire list without calling OnExpire.
            var loaded = Current(__instance);
            if (__state != null && __state != loaded) __state.Detach(player);
            if (loaded == null && __state == null) return;

            // Equipment is restored one frame later. Ignore superseded loads.
            ActionQueue.Instance.DoAfterXFrames(2, () =>
            {
                if (!player || player != Player.Instance || player.statusEffectsTarget != __instance ||
                    Current(__instance) != loaded) return;
                if (loaded != null) loaded.RestoreContact(player);
                else RefreshSprite(player);
            });
        }
    }

    [HarmonyPatch(typeof(SubmergeVisualsHandler), "CheckSubmergedState")]
    private static class WaterlinePatch
    {
        // The native handler still owns flight, directional sprites, shadows,
        // and the bathwater alpha gradient.
        private static bool HasWaterline(Vector2Int position, TileTag tag, SubmergeVisualsHandler visuals)
        {
            if (TileTags.HasTileTag(position, tag)) return true;
            var player = Player.Instance;
            return tag == TileTag.Submerge && player && visuals.gameObject == player.gameObject &&
                Current(player.statusEffectsTarget) != null && OpenWater(position, player.gameObject, out _);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var query = AccessTools.Method(typeof(TileTags), nameof(TileTags.HasTileTag));
            var extended = AccessTools.Method(typeof(WaterlinePatch), nameof(HasWaterline));
            int matches = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(query))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                    instruction.operand = extended;
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Could not identify the native submersion check.");
        }
    }
}
