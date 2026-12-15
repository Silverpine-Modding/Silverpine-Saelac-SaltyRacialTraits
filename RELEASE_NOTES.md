# Salty Racial Traits 1.3.1

- Aquatic NPCs can plan direct routes through water and keep valid water destinations when the map changes. Other obstacles still block movement.
- Aquatic uses a single bathwater handler per player and skips redundant sprite refreshes while standing still. Taking off and landing update the waterline immediately.
- Repeated loads detach the previous Aquatic movement callback. A native soaking tile sharing a water square handles the splash and wetness once.
- Pheromones reuses its saved participant list during dialogue and checks NPC trait assignments before recording that Allure wore off.

Requires Silverpine 1.7.3, BepInEx 5, and ModdingTools 1.15.0 or later.

## 1.3.0

- **Aquatic** lets characters with the trait move through deep water. On the player, open water uses the game's bathwater visuals and clothing-soaking rules.
- **Pheromones** gives the player a permanent Irresistible effect, including after a temporary Allure effect expires.
- Both traits provide descriptions for NPC integrations. NPCs assigned Aquatic can also plan routes through deep water.

Requires Silverpine 1.7.3, BepInEx 5, and **ModdingTools 1.15.0 or later**. The latest packaged ModdingTools release at the time of publication is 1.13.1. If you need 1.15.0, build it from the published source. [ModdingTools 1.15.0 source and build instructions](https://github.com/Silverpine-Modding/Silverpine-Saelac-Modding-Tools/tree/ab053a439e3b1d1ed26903b2a2be63ad0997091e#building-from-source)

Extract `SaltyRacialTraits-1.3.0.zip` into your Silverpine directory, or install the standalone DLL in `BepInEx/plugins/SaltyRacialTraits/`. The release includes SHA-256 checksums for both downloads.
