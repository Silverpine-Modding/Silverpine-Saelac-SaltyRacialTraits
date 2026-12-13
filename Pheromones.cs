using HarmonyLib;

namespace SaltyRacialTraits;

// Racial effects have unlimited duration. Inheriting Irresistible also lets
// the game's dialogue recognize the trait through its normal status checks.
public sealed class Pheromones : StatusEffect_Irresistible
{
    public override string Name => "Pheromones";
    public override string Description => "Your scent makes sapient creatures find you irresistible at all times.";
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
        if (__instance is Pheromones)
            return !target.HasStatusEffectOfType<StatusEffect_Irresistible>();
        return !target.HasStatusEffectOfType<Pheromones>();
    }
}
