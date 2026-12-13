# Salty Racial Traits

Salty Racial Traits adds two choices to Silverpine's custom-character creation screen.

- **Aquatic** lets your character wade through deep rivers, lakes, and swamps. When the player stands in open water, Silverpine draws its bathwater waterline and applies its usual bathwater rules for soaking clothing. Walking over a bridge, crossing ice, or flying over the water keeps the player above the surface.
- **Pheromones** gives your character Silverpine's Irresistible effect for as long as they have the trait. A temporary Allure effect can expire while Pheromones stays active.

## Installation

Use Silverpine 1.7.3 with BepInEx 5 and **ModdingTools 1.15.0 or later**. If your copy of ModdingTools is older, the 1.15.0 source includes instructions for building the dependency. [ModdingTools 1.15.0 build instructions](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/tree/ab053a439e3b1d1ed26903b2a2be63ad0997091e#building-from-source)

1. Close Silverpine and extract `SaltyRacialTraits-1.3.0.zip` into the game directory. For a manual install, put `SaltyRacialTraits.dll` in `BepInEx/plugins/SaltyRacialTraits/`. [Download version 1.3.0](https://github.com/Silverpine-Modding/Silverpine-Saelac-SaltyRacialTraits/releases/tag/v1.3.0)
2. Start the game and select **Aquatic** or **Pheromones** when creating a custom character.

## Building from source

Clone this repository into `Plugin Development/SaltyRacialTraits` under your Silverpine installation. Install the dependencies above, then run the following command from the clone with the .NET SDK installed.

```sh
dotnet build SaltyRacialTraits.csproj -c Release
```

The plugin is written to `bin/Release/netstandard2.1/SaltyRacialTraits.dll`.
