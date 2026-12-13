using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SaltyRacialTraits;

internal static class AquaticWater
{
    private static AquaticWaterTile GetOpenDeepWater(Vector2Int position)
    {
        if (!Turfs.TryGetTurfComponent<AquaticWaterTile>(position, out var water)) return null;
        var collider = water.GetComponent<TurfCollider>();
        if (!collider || !collider.abyss || collider.passable) return null;

        // A deck can share the water's grid position. SeasonWater clears abyss on ice.
        bool covered = Turfs.GetTurfGameObjects(position).Exists(tile => SerializationManager.GetPrefabName(tile) is
            "prefab_tile_wood_bridge" or "prefab_tile_wood" or "prefab_tile_rock");
        return covered ? null : water;
    }

    internal static AquaticWaterTile WaterUnder(GameObject character)
    {
        var player = Player.Instance;
        if (!player || character != player.gameObject || player.entityMover.Flying ||
            !player.statusEffectsTarget.HasStatusEffectOfType<Aquatic>()) return null;
        return GetOpenDeepWater(character.transform.GetVector2IntPosition());
    }

    internal static void RestoreContact(Player player)
    {
        var water = WaterUnder(player.gameObject);
        if (water) water.SoakInDeepWater(player.gameObject);
        RefreshSprite(player);
    }

    internal static void RefreshSprite(Player player)
    {
        var renderer = player.gameObject.GetSpriteRendererExtended();
        if (renderer && renderer.sprite && player.TryGetComponent<SubmergeVisualsHandler>(out var visuals))
            visuals.OnSpriteSet(renderer.sprite);
    }

    [HarmonyPatch(typeof(SeasonWater), "Awake")]
    private static class DeepWaterTilePatch
    {
        private static void Postfix(SeasonWater __instance)
        {
            if (__instance.TryGetComponent<TurfCollider>(out _) && !__instance.TryGetComponent<AquaticWaterTile>(out _))
                __instance.gameObject.AddComponent<AquaticWaterTile>();
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.Teleport))]
    private static class TeleportPatch
    {
        // Teleport already dispatches the tile's stepped-on callback.
        private static void Postfix(Player __instance)
        {
            if (__instance.statusEffectsTarget.HasStatusEffectOfType<Aquatic>())
                RefreshSprite(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.Deserialize))]
    private static class LoadPatch
    {
        // Silverpine restores equipped items one frame after deserializing the player.
        private static void Postfix(Player __instance) => ActionQueue.Instance.DoAfterXFrames(2, () =>
        {
            if (__instance && __instance == Player.Instance && __instance.statusEffectsTarget.HasStatusEffectOfType<Aquatic>())
                RestoreContact(__instance);
        });
    }

    [HarmonyPatch(typeof(SubmergeVisualsHandler), "CheckSubmergedState")]
    private static class WaterlinePatch
    {
        // Extend only the renderer's water check. The native handler still owns
        // flight, directional sprites, shadows, and the bathwater alpha gradient.
        private static bool HasWaterline(Vector2Int position, TileTag tag, SubmergeVisualsHandler visuals)
        {
            if (TileTags.HasTileTag(position, tag)) return true;
            return tag == TileTag.Submerge && WaterUnder(visuals.gameObject);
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

// The game dispatches these interfaces on entry and on turns spent standing still.
// Delegate to the bathwater component for inventory wetness, Soaked, and the splash.
internal sealed class AquaticWaterTile : SoakClothesOnStep, ISteppedOnHandler, IStayedOnHandler
{
    void ISteppedOnHandler.OnSteppedOn(GameObject caller) => TouchWater(caller);
    void IStayedOnHandler.OnStayedOn(GameObject caller) => TouchWater(caller);

    private void TouchWater(GameObject caller)
    {
        if (AquaticWater.WaterUnder(caller) == this)
            SoakInDeepWater(caller);
    }

    internal void SoakInDeepWater(GameObject caller)
    {
        // A shallow-water overlay on this grid square already has a native handler.
        var position = transform.GetVector2IntPosition();
        if (!TileTags.HasTileTag(position, TileTag.Submerge) ||
            !Turfs.GetTurfComponents<SoakClothesOnStep>(position).Exists(handler => !(handler is AquaticWaterTile)))
            base.OnSteppedOn(caller);
    }
}
