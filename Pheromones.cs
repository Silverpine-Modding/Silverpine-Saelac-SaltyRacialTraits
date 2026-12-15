using System.Collections.Generic;
using HarmonyLib;
using Silverpine.ModdingTools;

namespace SaltyRacialTraits;

// Racial effects have unlimited duration. Inheriting Irresistible also lets
// the game's dialogue recognize the trait through its normal status checks.
public sealed class Pheromones : StatusEffect_Irresistible, IOnOnInputCallbackCallbackReceiverStatusEffect
{
    public override string Name => "Pheromones";
    public override string Description => "Your scent makes sapient creatures find you irresistible at all times.";

    // Reuse the native serialized list for expiry memories. The permanent effect
    // doesn't need to rebuild it with Distinct().ToList() on every dialogue line.
    private static readonly AccessTools.FieldRef<StatusEffect_Irresistible, List<NPCName>> Participants =
        AccessTools.FieldRefAccess<StatusEffect_Irresistible, List<NPCName>>("targetNPCNames");

    void IOnOnInputCallbackCallbackReceiverStatusEffect.OnOnInputCallback()
    {
        var names = Participants(this);
        if (NeuralNPC.multiDialogParticipants != null)
        {
            foreach (var npc in NeuralNPC.multiDialogParticipants)
                if (npc && !names.Contains(npc.npcName)) names.Add(npc.npcName);
        }
        else
        {
            var npc = NeuralNPC.currentActiveDialogNeuralNPC;
            if (npc && !names.Contains(npc.npcName)) names.Add(npc.npcName);
        }
    }
}

[HarmonyPatch(typeof(StatusEffect_Irresistible), nameof(StatusEffect_Irresistible.OnExpire))]
internal static class IrresistibleExpiry
{
    private static bool Prefix(StatusEffect_Irresistible __instance)
    {
        // The game removes the expiring effect before writing an NPC's
        // "worn off" memory. An Allure potion and Pheromones can overlap.
        var target = __instance.target;
        if (!target) return true;
        if (__instance is Pheromones && target.HasStatusEffectOfType<StatusEffect_Irresistible>())
            return false;
        return !RacialTraits.HasTrait<Pheromones>(target.gameObject);
    }
}
