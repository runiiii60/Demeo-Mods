# Demeo Mods by ruNIIII

Tools for making your own [Demeo](https://demeogame.com/) game modes with [HouseRules](https://github.com/orendain/DemeoMods).

| Folder | What it is | Status |
|---|---|---|
| [`AscendedRules/`](AscendedRules/) | A BepInEx plugin that adds 21 rules to HouseRules: level progression, scaling enemies, bosses and summons. | 0.9.13 |
| [`Rulesets/`](Rulesets/) | Volcom Point Progressive, an example game mode that uses every AscendedRules rule. | |
| [`Demeo-Workshop/`](Demeo-Workshop/) | A Windows app to create and edit game modes. | 0.1.8, test version |
| [`Demeo-Workshop-Mac/`](Demeo-Workshop-Mac/) | The same app for macOS. | 0.1.8, test version |

## AscendedRules

Every rule is set in the ruleset JSON, and only the host needs the mod. Installation and the full settings of each rule are in the [AscendedRules readme](AscendedRules/README.md).

| Group | Rule | What it does |
|---|---|---|
| Progression | `LevelUp` | Heroes level up by filling the mana bar or by earning points. |
|  | `LevelLossOnRevive` | Heroes lose a level if revived without using magic or a potion. |
|  | `ActionPointsCounter` | Each hero's points are shown on the Strength in Numbers icon. |
| Critical hits | `FreeBuffOnCrit` | A Critical Hit rewards a hero with an effect of its class. |
|  | `FreeArmorOnCrit` | A Critical Hit rewards a hero with 🛡️armor🛡️. |
| Heroes' hand | `CardLimitExtended` | Every hero's hand holds at least this many 🎴cards🎴 in all. |
| Enemies and spawns | `PartyScaledEnemies` | Enemies get stronger as the heroes' average level goes up. |
|  | `AIDirector` | The constants of the game's monster director are overridden. |
|  | `FloorSpawnBudget` | The spawn budget of some floors is multiplied. |
|  | `BossWave` | A wave of monsters is spawned around the boss at the start of the last floor. |
| Monsters and bosses | `SpendAllActionPoints` | Bosses spend all their action points. |
|  | `ChargedShockwave` | Pieces use the Mad Elven King's charged shockwave. |
|  | `PieceAbilitySummonList` | Summons are set per piece and per ability. |
|  | `KeyholderStats` | The piece holding a 🔑key🔑 gets its own stats. |
|  | `SecondKeyholder` | The last floor has two keyholders. |
|  | `BornWithState` | Some ♟️BoardPieces are born with states and keep them for good. |
| Maps | `MapPoolEveryGame` | Every game draws its floors from the map pool. |
| Multiplayer | `AdvancedBoardSync` | Players who join see the same summoned monsters as the host. |
| Display | `Hud` | The text shown when a hero is grabbed (VR) or selected (PC) is set by the ruleset. |
|  | `HideAdvancedStats` | The AdvancedStats text is hidden. |
|  | `IntroText` | The text at the top of the "Active Rules" panel is set by the ruleset. |

## Installation

1. Install [Demeo Revolutions](https://github.com/TheGrayAlien/DemeoMods/releases), TheGrayAlien's enhanced version of HouseRules. The example ruleset uses its rules: the original HouseRules would refuse it.
2. Download `AscendedRules.dll` from the [releases](../../releases) and copy it into the game's `BepInEx/plugins/` folder.
3. Copy a ruleset `.json` (your own, or the one in `Rulesets/`) into the game's `HouseRules/` folder.
4. Start Demeo and pick your ruleset from the HouseRules menu.
