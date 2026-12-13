using BepInEx;
using HarmonyLib;
using Silverpine.ModdingTools;

namespace SaltyRacialTraits;

[BepInPlugin(Id, "Salty Racial Traits", "1.3.0")]
[BepInDependency("Saelac.Silverpine.ModdingTools", "1.15.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Id = "salt.silverpine.racialtraits";
    private static readonly ModContext Traits = new ModContext(Id);

    private void Awake()
    {
        var harmony = new Harmony(Id);
        try
        {
            harmony.PatchAll(typeof(Plugin).Assembly);
            Traits.RegisterRacialTrait<Aquatic>(new RacialTraitDefinition
                { Id = "aquatic", NpcDescription = "%NAME% can wade through deep water." });
            Traits.RegisterRacialTrait<Pheromones>(new RacialTraitDefinition
            {
                Id = "pheromones",
                NpcDescription = "%NAME% gives off a scent that sapient creatures find irresistible.",
                NpcVisibleDescription = "Sapient creatures nearby find %NAME%'s scent irresistible."
            });
        }
        catch
        {
            Traits.Dispose();
            harmony.UnpatchSelf();
            throw;
        }
    }
}

public sealed class Aquatic : StatusEffect
{
    public override string Name => "Aquatic";
    public override string Description => "You can wade through deep water. Your clothing gets wet just as it does in bathwater.";
    public override string SpriteName => "soaked";

    public override void OnApply()
    {
        var player = Player.Instance;
        if (player && player.statusEffectsTarget == target)
            AquaticWater.RestoreContact(player);
    }

    public override void OnExpire()
    {
        var player = Player.Instance;
        if (player && player.statusEffectsTarget == target)
            AquaticWater.RefreshSprite(player);
    }

    public override void OnPostProcessTurn()
    {
        // Flight and seasonal ice can change the waterline during a stationary turn.
        var player = Player.Instance;
        if (player && player.statusEffectsTarget == target && !player.entityMover.Moved)
            AquaticWater.RefreshSprite(player);
    }
}
