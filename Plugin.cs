using BepInEx;
using HarmonyLib;
using Silverpine.ModdingTools;

namespace SaltyRacialTraits;

[BepInPlugin(Id, "Salty Racial Traits", "1.3.1")]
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
