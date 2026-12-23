# AscendedRules

A collection of rules for HouseRules, built to make progressive game modes for Demeo: heroes that level up, enemies that scale with them, configurable bosses and summons.

AscendedRules is a BepInEx plugin that adds its rules to HouseRules. Every rule is configured from the ruleset JSON, exactly like the HouseRules.Essentials rules, and every rule is multiplayer safe: only the host needs the mod.

See the [HouseRules.Essentials readme](https://github.com/orendain/DemeoMods/blob/main/HouseRules.Essentials/README.md) for the rules that come with HouseRules, and the [HouseRules.Core readme](https://github.com/orendain/DemeoMods/blob/main/HouseRules.Core/README.md) for more information about the HouseRules API.

## Installation

- Requires [Demeo Revolutions](https://github.com/TheGrayAlien/DemeoMods/releases), TheGrayAlien's enhanced version of HouseRules (Demeo 1.39 or later).
- Copy `AscendedRules.dll` into `<GAME_DIR>/BepInEx/plugins/`.
- Start Demeo. The BepInEx log shows `AscendedRules v0.9.13 loaded, 21 of 21 rules registered.`
- A ruleset that uses no AscendedRules rule plays exactly as if the mod were not installed.

## Rulesets

### Example Ruleset

- [__Volcom Point Progressive__](../Rulesets/Volcom%20Point%20Progressive.json) : ruNIIII's ruleset.
  It uses all 21 AscendedRules rules, and nothing else than HouseRules and AscendedRules. A `//` comment in the JSON describes most of them.

### JSON Rulesets

Rulesets are JSON files stored within the game directory `<GAME_DIR>/HouseRules/<rulesetname>.json`, as for any HouseRules ruleset. AscendedRules rules are written in the same `Rules` list as the HouseRules.Essentials rules:

```json
{
  "Name": "My Ruleset",
  "Description": "A short description of the ruleset.",
  "Rules": [
    // Comments are allowed on their own line.
    {
      "Rule": "CardLimitExtended",
      "Config": 18
    },
    {
      "Rule": "EnemyRespawnDisabled",
      "Config": true
    }
  ]
}
```

The [Settings Reference](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md) contains lists of all different BehaviourIDs, AbilityKeys, BoardPieceIds and EffectStateTypes used by the rules.

### Piece Keys

Several rules (BornWithState, PieceAbilitySummonList, SpendAllActionPoints) take a piece name as key. A key is a [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids), optionally followed by a qualifier after `:`:

- `RatKing` : every Rat King.
- `TheUnheard:Keyholder` : only the piece holding a key (the floor key, or the last floor boss).
- `SummoningRiftSmall:Heroes` : only a piece on the heroes' team (a rift opened by a hero, a summon).
- `SummoningRiftSmall:Enemies` : only a piece that is not on the heroes' team.

When several keys fit a piece, the one with a qualifier wins over the plain one.

## Rules and Configurations

#### __ActionPointsCounter__: Each hero's points are shown on the Strength in Numbers icon.
  - With LevelUp in `"Points"` mode, the counter shows the percentage of the next level (the counter is shown in that mode even without this rule).
  - Without it, the counter is a running total of the points earned during the whole run (display only, capped at 998).
  - Hits, kills, chests, potion stands, doors, fountains, gold pickups and revives all earn points; a hero's summons credit their owner.
  - To configure:
    - Specify `true` to enable the counter.

  ###### _Example JSON config for ActionPointsCounter_

  ```json
  {
    "Rule": "ActionPointsCounter",
    "Config": true
  },
  ```

#### __AdvancedBoardSync__: Players who join see the same summoned monsters as the host.
  - Without it, a guest can see another monster than the host's after an enemy summon, until reconnecting.
  - Only the host needs the rule.
  - Replaces the separate `AdvancedBoardSync.BIE.dll`, which can be removed. If that DLL is still installed, its own rule is used.
  - To configure:
    - Specify `true` to enable it.

  ###### _Example JSON config for AdvancedBoardSync_

  ```json
  {
    "Rule": "AdvancedBoardSync",
    "Config": true
  },
  ```

#### __AIDirector__: The constants of the game's monster director are overridden.
  - Only the values given are changed. The game's own values are put back when the ruleset ends.
  - An unknown name is ignored and reported in the BepInEx log.
  - To configure:
    - `EasySpawnBudgetMultiplier` / `NormalSpawnBudgetMultiplier`: monster budget on easy / normal difficulty.
    - `ActivePowerIndexInLevelSoftRoof`: soft cap on the total power of the monsters on the map.
    - `MaxNumberOfUnitsOnBoardHardCap`: the most monsters on the board at once.
    - `AllowedSpawnZoneSaturation`: how full a spawn zone may get, from 0 to 1.
    - `SpikeTrigger_MediumMap_ZoneDiscoveryPercentage` / `SpikeTrigger_LargeMap_ZoneDiscoveryPercentage`: share of the map explored before the spike wave comes (lower = sooner).
    - `MaxNumberOfEasyUnitsPerZone` / `MaxNumberOfMediumUnitsPerZone` / `MaxNumberOfStrongUnitsPerZone`: the most weak / medium / strong monsters per zone.
    - The example below gives the game's own values.

  ###### _Example JSON config for AIDirector_

  ```json
  {
    "Rule": "AIDirector",
    "Config": {
      "EasySpawnBudgetMultiplier": 0.3,
      "NormalSpawnBudgetMultiplier": 1,
      "ActivePowerIndexInLevelSoftRoof": 275,
      "MaxNumberOfUnitsOnBoardHardCap": 50,
      "AllowedSpawnZoneSaturation": 0.8,
      "SpikeTrigger_MediumMap_ZoneDiscoveryPercentage": 0.5,
      "SpikeTrigger_LargeMap_ZoneDiscoveryPercentage": 0.6,
      "MaxNumberOfEasyUnitsPerZone": 7,
      "MaxNumberOfMediumUnitsPerZone": 5,
      "MaxNumberOfStrongUnitsPerZone": 4
    }
  },
  ```

#### __BornWithState__: Some ♟️BoardPieces are born with states and keep them for good.
  - The states never wear off.
  - To configure:
    - Specify a [piece key](#piece-keys).
    - Specify a list of [EffectStateTypes](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#effectstatetypes).

  ###### _Example JSON config for BornWithState_

  ```json
  {
    "Rule": "BornWithState",
    "Config": {
      "VortexLamp": [ "Overcharge" ],
      "SummoningRiftSmall:Enemies": [ "Overcharge", "Corruption" ],
      "TheUnheard:Keyholder": [ "Overcharge" ]
    }
  },
  ```

#### __BossWave__: A wave of monsters is spawned around the boss at the start of the last floor.
  - Without MonsterDeckOverridden, the game's own wave is changed. With it (MonsterDeckOverridden alone places only the boss), the wave is spawned again with these values.
  - The monsters come from the BossDeck.
  - To configure:
    - `BudgetMultiplier`: how many monsters, as a multiple of the game's own wave (`2` = twice as many).
    - `MinCost` / `MaxCost`: only monsters whose power cost is in this range (`5` and `99` are the game's own).
    - `NearExit`: one more [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids) placed near the exit. Leave it out for none.

  ###### _Example JSON config for BossWave_

  ```json
  {
    "Rule": "BossWave",
    "Config": {
      "BudgetMultiplier": 2,
      "MinCost": 5,
      "MaxCost": 99,
      "NearExit": "BigBoiMutant"
    }
  },
  ```

#### __CardLimitExtended__: Every hero's hand holds at least this many 🎴cards🎴 in all.
  - Multiplayer safe, unlike CardLimitModified: the limit is the same on every machine.
  - The native limit is 9 plus the number of replenishable cards. A hand natively bigger keeps its size.
  - LevelUp's `HandSize` adds places on top of this number, per hero.
  - To configure:
    - Specify an integer, the total number of cards a hand may hold.

  ###### _Example JSON config for CardLimitExtended_

  ```json
  {
    "Rule": "CardLimitExtended",
    "Config": 13
  },
  ```

#### __ChargedShockwave__: Pieces use the Mad Elven King's charged shockwave.
  - The piece charges for one turn and the area lights up; the wave (BossShockwave) goes off first thing on its next turn.
  - The pieces do not need BossShockwave in their ability list.
  - To configure:
    - `Pieces`: the [BoardPieceIds](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids) that use it.
    - `NotWhenDisabled`: `true` = a petrified, stunned or frozen piece neither charges nor fires.
    - `ChargeWhenTurnEnds`: pieces that may also charge when their turn ends early (otherwise only on their last action point). Needed for the Rat King, whose turn ends right after an attack.

  ###### _Example JSON config for ChargedShockwave_

  ```json
  {
    "Rule": "ChargedShockwave",
    "Config": {
      "Pieces": [ "RatKing" ],
      "NotWhenDisabled": true,
      "ChargeWhenTurnEnds": [ "RatKing" ]
    }
  },
  ```

#### __FloorSpawnBudget__: The spawn budget of some floors is multiplied.
  - Applies to the ambient spawns and the spike waves of that floor.
  - A floor left out keeps the game's budget.
  - To configure:
    - Specify the floor number (`"1"`, `"2"`, `"3"`).
    - Specify a decimal multiplier (`1.2` = 20% more monsters).

  ###### _Example JSON config for FloorSpawnBudget_

  ```json
  {
    "Rule": "FloorSpawnBudget",
    "Config": {
      "2": 1.2,
      "3": 1.3
    }
  },
  ```

#### __FreeArmorOnCrit__: A Critical Hit rewards a hero with 🛡️armor🛡️.
  - Classic armor, which stays until hits take it away.
  - With LevelUp, a hero gets it from the level where `FreeArmorOnCrit` is in its `Unlock` list (`FreeArmorOnCrit:LastAction` = only on a crit made with the last action point). Without an `Unlock`, from the start.
  - To configure:
    - Specify a hero [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids).
    - Specify `"N"` to add N armor, up to the hero's own max armor.
    - Or specify `"N:max"` to add N armor, up to max. A max above the hero's own raises it: `"1:5"` = +1 armor per crit, 5 at most.

  ###### _Example JSON config for FreeArmorOnCrit_

  ```json
  {
    "Rule": "FreeArmorOnCrit",
    "Config": {
      "HeroBard": "1:5",
      "HeroGuardian": "1"
    }
  },
  ```

#### __FreeBuffOnCrit__: A Critical Hit rewards a hero with an effect of its class.
  - One effect per hero.
  - With LevelUp, a hero gets it from the level where `FreeBuffOnCrit` is in its `Unlock` list (`FreeBuffOnCrit:LastAction` = only on a crit made with the last action point). Without an `Unlock`, from the start.
  - For classic armor, use FreeArmorOnCrit.
  - To configure:
    - Specify a hero [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids).
    - Specify an [EffectStateType](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#effectstatetypes), or `Bark` or `MagicArmor`, optionally followed by `:N`. The number depends on the effect:
      - `"Bark:N"`: bark armor raised to N points. It does not add: at N or more, nothing changes. It stays until hits take it away.
      - `"MagicArmor:N"`: +N magic armor points.
      - `"MarkOfVerga:N"`: +N Verga points, added to what is left.
      - Any other state (`"Deflect:N"`, `"Invisibility:N"`, `"ExtraAction:N"`...): the state lasts N turns. Without a number, 1 turn.

  ###### _Example JSON config for FreeBuffOnCrit_

  ```json
  {
    "Rule": "FreeBuffOnCrit",
    "Config": {
      "HeroBard": "Deflect:2",
      "HeroHunter": "Bark:1",
      "HeroWarlock": "MagicArmor:1",
      "HeroBarbarian": "MarkOfVerga:4",
      "HeroRogue": "Invisibility",
      "HeroGuardian": "ExtraAction"
    }
  },
  ```

#### __HideAdvancedStats__: The AdvancedStats text is hidden.
  - Hides the text shown by The Gray Alien's AdvancedStats mod while the ruleset runs.
  - To configure:
    - Specify `true` to hide it.

  ###### _Example JSON config for HideAdvancedStats_

  ```json
  {
    "Rule": "HideAdvancedStats",
    "Config": true
  },
  ```

#### __Hud__: The text shown when a hero is grabbed (VR) or selected (PC) is set by the ruleset.
  - To configure:
    - `Hud`: the lines to show, in this order:
      - `Name`, `Level`: the hero's name and level.
      - `CurrentPerk`, `NextPerk`: the text of the current level and of the next one (from LevelUp).
      - `Knockdowns`: the knockdowns left.
      - `Replenishable`: the cards that come back.
      - `Strength`, `Swiftness`, `Magic`, `Resist`, `Immunities`: the hero's stats.
      - `CritEffects`: the hero's `CritText` line.
    - `HudSeconds`: how long the text stays, in seconds (12 by default).
    - `CritText`: one line per hero, shown under "Critical hit" by `CritEffects`.

  ###### _Example JSON config for Hud_

  ```json
  {
    "Rule": "Hud",
    "Config": {
      "Hud": [ "Name", "Level", "CurrentPerk", "NextPerk", "Knockdowns", "Replenishable", "Strength", "Swiftness", "Magic", "Resist", "Immunities", "CritEffects" ],
      "HudSeconds": 12,
      "CritText": {
        "HeroBard": "Deflect on CRIT"
      }
    }
  },
  ```

#### __IntroText__: The text at the top of the "Active Rules" panel is set by the ruleset.
  - Replaces the line with the ruleset's name. The rule itself is not listed in that panel.
  - `<color=#RRGGBB>...</color>` colours a part of the text, `\n` starts a new line.
  - To configure:
    - Specify the text.

  ###### _Example JSON config for IntroText_

  ```json
  {
    "Rule": "IntroText",
    "Config": "<color=#000000>Playing</color> <color=#FFD700>My Ruleset</color> <color=#000000>ruleset!</color>\n<color=#0080FF><b>by Me</b></color>"
  },
  ```

#### __KeyholderStats__: The piece holding a 🔑key🔑 gets its own stats.
  - Applies to the piece holding a floor key, or to the last floor boss. The other pieces of its kind keep their own data.
  - To configure:
    - Specify a [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids).
    - Specify any piece data name of HouseRules' PieceConfigAdjusted with its value: `StartHealth` (the health with 4 heroes, less with fewer), `ActionPoint`, `BarkArmor`, `BerserkBelowHealth`...
    - `Immunities`: [EffectStateTypes](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#effectstatetypes) added to the piece's own.
    - `Abilities`: [AbilityKeys](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#abilitykeys) that replace the piece's list, for the keyholder only.
    - `Behaviours`: [Behaviours](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#behaviours) that replace the piece's list, for the keyholder only.

  ###### _Example JSON config for KeyholderStats_

  ```json
  {
    "Rule": "KeyholderStats",
    "Config": {
      "TheUnheard": {
        "StartHealth": 85,
        "ActionPoint": 3,
        "BarkArmor": 0,
        "BerserkBelowHealth": 0.5,
        "Immunities": [ "Stunned" ],
        "Abilities": [ "EnemyMelee", "Electricity" ],
        "Behaviours": [ "Patrol", "AttackPlayer", "RangedSpellCaster" ]
      }
    }
  },
  ```

#### __LevelLossOnRevive__: Heroes lose a level if revived without using magic or a potion.
  - A hero picked up by another player (the Revive action) loses a level and what that level gave.
  - A hero picked up by a healing card, a potion or a fountain keeps its level.
  - With LevelUp in `"Points"` mode, the hero starts the lower level again from 0 points.
  - Needs LevelUp.
  - To configure:
    - Specify `true` to enable it.

  ###### _Example JSON config for LevelLossOnRevive_

  ```json
  {
    "Rule": "LevelLossOnRevive",
    "Config": true
  },
  ```

#### __LevelUp__: Heroes level up by filling the mana bar or by earning points.
  - Heroes start at level 1. Each new level heals the hero fully, stands it up if it was downed, and gives the perks written for that level.
  - The whole level table is in the JSON, so any progressive ruleset can be built by changing it.
  - To configure:
    - `MaxLevel`: the highest level (10 by default).
    - `Progression`: `"Mana"` = a level each time the mana bar fills up. `"Points"` = a level each time the hero's points reach 100; the mana bar then gives its normal card.
    - `Points` (`"Points"` mode only): what each action is worth. Every gain is multiplied by `LevelPercentage` (`3.25` = a hit is 3.25% of a level). A negative total cancels the gain but never takes points away.
      - `KillEnemy`, `HurtEnemy`, `HurtBoss`, `KillBoss`, `HurtSelf`, `KillSelf`, `BuffPlayer`, `HurtPlayer`, `KillPlayer`, `RevivePlayer`, `LootGold`, `LootChest`, `LootStand`, `OpenDoor`, `UnlockDoor`, `UseFountain`.
      - `Keyholder`: added to every gain while the hero carries the key.
      - `CritBonus`: paid once per critical attack. `FloorClearBonus`: paid to the whole party when the floor exit is crossed.
      - `KillHealthDivisor`: +1 point per N max health of a killed enemy (bosses excluded; 0 = none).
      - `BossPieces`: kill value of these pieces in place of `KillBoss`; a piece listed here counts as a boss.
    - `Heroes`: `"All"` or a hero [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids), then the level number, then what that level gives. `"All"` and the hero's own entry both apply.
      - `Text`: the text shown on level-up.
      - `Free`: [AbilityKeys](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#abilitykeys) that cost no action point to this hero from this level on.
      - `Card`: from this level, the hero has exactly one of this card. `N > 0` = it comes back every N turns, `0` = one use. A later level can change the rhythm; the highest level reached wins.
      - `Take`: a card taken away; it comes back after N turns if the level is lost.
      - `Knockdowns`: knockdowns added (one more knockdown before the hero is down for good).
      - `HandSize`: places added to the hero's hand.
      - `Stats`: stats added to the hero, base and max (`Health`, `Strength`, `MagicBonus`, `MoveRange`...).
      - `Minions`: stats given to the hero's summons of this kind, created from this level on.
      - `Unlock`: rules that act for this hero only from this level on. The rule itself still says what each hero gets; a hero with no `Unlock` for a rule has it from the start. Add `:LastAction` to act only on a hit or kill made with the hero's last action point. Works with HouseRules' FreeHealOnCrit, FreeGoldOnCrit, FreeActionPointsOnCrit, FreeAbilityOnCrit, FreeHealOnHit, FreeBuffOnKill, FreeRandomBuffOnKill and FreeMaxHealthOnKill, and with FreeBuffOnCrit and FreeArmorOnCrit.
    - `Texts`: every level-up text in one place, `"All"` or a hero, then the level. It wins over the level's own `Text`.
    - `Message`: shown before the level's text on every level-up.
    - `StartKnockdowns`: knockdowns given at the first turn, before any level-up.
    - `AlwaysFree`: cards that cost no action point to any hero, whatever the level.
    - `PanelHeader` / `PanelText`: a panel shown next to the game board in VR (none when `PanelText` is empty).

  ###### _Example JSON config for LevelUp_

  ```json
  {
    "Rule": "LevelUp",
    "Config": {
      "MaxLevel": 9,
      "Progression": "Points",
      "Points": {
        "KillEnemy": 1,
        "HurtEnemy": 1,
        "HurtBoss": 2,
        "KillBoss": 10,
        "LootChest": 3,
        "RevivePlayer": 4,
        "LevelPercentage": 3.45
      },
      "AlwaysFree": [ "SummonMinion" ],
      "Heroes": {
        "All": {
          "4": { "Stats": { "Health": 2 }, "HandSize": 1 }
        },
        "HeroWarlock": {
          "2": { "Free": [ "MagicMissile" ], "Unlock": [ "FreeHealOnCrit", "FreeArmorOnCrit:LastAction" ] },
          "3": { "Free": [ "MinionCharge" ], "Unlock": [ "FreeGoldOnCrit", "FreeBuffOnCrit" ] },
          "4": { "Card": { "EnemyFrostball": 2 }, "Minions": { "WarlockMinion": { "Strength": 1, "MoveRange": 1 } } },
          "6": { "Card": { "Freeze": 3 }, "Take": { "Zap": 1 }, "Knockdowns": 1 },
          "8": { "Stats": { "MagicBonus": 1 } }
        }
      },
      "Texts": {
        "All": { "4": "+2 Max Health" },
        "HeroWarlock": { "2": "MagicMissile is now FREE" }
      },
      "PanelText": "<b>Welcome to My Ruleset!</b>\nHeroes LEVEL UP by earning points."
    }
  },
  ```

#### __MapPoolEveryGame__: Every game draws its floors from the map pool.
  - Every new game, "Play again" included, plays the maps drawn by HouseRules' MyRandomLevelSequenceOverridden.
  - The last floor is never a boss arena: it is replaced by another map of the pool.
  - Needs MyRandomLevelSequenceOverridden. A saved game that is continued keeps its maps.
  - To configure:
    - Specify `true` to enable it.

  ###### _Example JSON config for MapPoolEveryGame_

  ```json
  {
    "Rule": "MapPoolEveryGame",
    "Config": true
  },
  ```

#### __PartyScaledEnemies__: Enemies get stronger as the heroes' average level goes up.
  - The multiplier is computed each time an enemy is created.
  - Needs LevelUp. Replaces HouseRules' EnemyAttackScaled and EnemyHealthScaled, which must not be in the same ruleset or the scaling counts twice.
  - To configure:
    - `Attack` / `Health`: `[multiplier at the start, multiplier at MaxAverageLevel]`. `[1, 1.3]` = normal at first, +30% at the top.
    - `MaxAverageLevel`: the party's average level where the second value is reached.
    - `Curve`: `1` = the same rise at each level, `2` = gentle at first, steep at the end.
    - `AssumeMaxLevel`: `true` = scaled as at `MaxAverageLevel` from the start.
    - `Attacks` / `Healths`: fixed values for these monsters instead of the scaled ones.
    - `FixedHealthFollowsPartySize`: `true` = a fixed health is the one for 4 heroes and still shrinks with fewer.
    - `SecondRatKingHealth`: health of a Rat King brought back by its own death (`0` = scaled as usual).

  ###### _Example JSON config for PartyScaledEnemies_

  ```json
  {
    "Rule": "PartyScaledEnemies",
    "Config": {
      "Attack": [ 1, 1.2 ],
      "Health": [ 1, 1.3 ],
      "MaxAverageLevel": 9,
      "Curve": 1,
      "AssumeMaxLevel": false,
      "Attacks": { "RatKing": 9 },
      "Healths": { "RootLord": 125 },
      "FixedHealthFollowsPartySize": true,
      "SecondRatKingHealth": 0
    }
  },
  ```

#### __PieceAbilitySummonList__: Summons are set per piece and per ability.
  - Sets what a summoning ability brings when this piece uses it, alive or dying.
  - The piece must have the ability (PieceAbilityListOverridden, or PieceUseWhenKilledOverridden for a death ability).
  - A piece or an ability not listed here keeps AbilityRandomPieceList, or the game's own list.
  - Not for SpawnTombstone, SpawnExplodingBarrel or SummoningRiftFusion.
  - To configure:
    - Specify a [piece key](#piece-keys): the piece that casts (a monster, a rift or a hero).
    - Specify the [AbilityKey](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#abilitykeys) of the summoning ability, then:
      - `Pieces`: exactly what comes out, in this order. A piece written twice comes twice.
      - `OncePerGame`: `true` = only the first time in a game.
      - `Caps`: a piece already alive this many times is left out.
      - `MaxDistance`: how far to look for a free tile (`0` = the ability's own).

  ###### _Example JSON config for PieceAbilitySummonList_

  ```json
  {
    "Rule": "PieceAbilitySummonList",
    "Config": {
      "RootLord": {
        "SpawnBossMinions": {
          "Pieces": [ "RootCreeper", "RootCreeper", "RootBeast" ],
          "OncePerGame": true,
          "Caps": { "RootBeast": 2 },
          "MaxDistance": 6
        }
      },
      "RatKing": {
        "SpawnBossMinions": {
          "Pieces": [ "Rat", "Rat", "ScabRat" ]
        }
      },
      "SummoningRiftSmall:Heroes": {
        "SpawnLesserMonster": {
          "Pieces": [ "Verochka" ]
        }
      }
    }
  },
  ```

#### __SecondKeyholder__: The last floor has two keyholders.
  - This piece joins the boss as a second keyholder: two keys, and both must die.
  - The first key taken goes into the second lock of the end chest, or disappears when there is no such chest.
  - To configure:
    - Specify a [BoardPieceId](https://github.com/orendain/DemeoMods/blob/main/docs/SettingsReference.md#boardpieceids).

  ###### _Example JSON config for SecondKeyholder_

  ```json
  {
    "Rule": "SecondKeyholder",
    "Config": "MotherCy"
  },
  ```

#### __SpendAllActionPoints__: Bosses spend all their action points.
  - These pieces keep playing while they have action points left, instead of ending their turn after an attack.
  - To configure:
    - Specify a list of [piece keys](#piece-keys).

  ###### _Example JSON config for SpendAllActionPoints_

  ```json
  {
    "Rule": "SpendAllActionPoints",
    "Config": [ "MotherCy", "RootLord", "TheUnheard:Keyholder" ]
  },
  ```

## Built-in Fixes

These fixes are always on while a ruleset uses at least one AscendedRules rule. They have no JSON entry and are not shown in the rules panel.

- __Berserk end of turn__: a monster in Berserk no longer keeps its turn forever (it stays Berserk).
- __Electric hits on enemy props__: with PartyDamageOverridden, the heroes' electric abilities still damage enemy props such as the HealingBeacon, SmiteWard and SporeFungus.
- __Lamp explosion freeze__: a lamp that explodes in gas no longer freezes the game.
- __Lamp slot__: a lamp grabbed with a full hand no longer leaves the lamp slot "full" for good.
- __Teamless freeze__: a confused lamp, barrel or prop no longer freezes the game when it is hit.
- __Level recap__: an end-of-floor summary is written to the BepInEx log (monsters spawned and killed, type by type, and the heroes' levels).
