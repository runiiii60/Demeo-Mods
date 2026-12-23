// ============================================================
//  AscendedRules — Plugin.cs
// ============================================================
//
// BepInEx entry point. It only registers the rules with HouseRules: what a rule
// changes in the game happens while a ruleset that lists it is running, never
// at load. HouseRules calls each rule's static Patch method once when the game
// starts; every patch then checks that its own rule is active before doing
// anything, so a ruleset without AscendedRules rules plays as if the DLL were
// not installed.
//
// To add a rule: one file under Rules\, then one line in the list below.
//
// Since 0.9.11 (18 Dec 2026) the DLL holds only the shared rules. ruNIIII's own
// rules are in ExtendedRules.dll, which needs this DLL: it reaches the internals
// below (InternalsVisibleTo) and plugs into a few hooks (CritHook, SummonListHardcoded.External,
// RiftCorruptionLookHardcoded.Tiers / PermanentCharge, LevelUpRule.StartLevel / HeroSummonSetsStats).

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ExtendedRules")]

namespace AscendedRules
{
    using System;
    using AscendedRules.Rules;
    using BepInEx;
    using BepInEx.Logging;
    using AscendedRules.Internal;
    using HarmonyLib;
    using HouseRules.Core;

    [BepInPlugin(PluginInfo.GUID, PluginInfo.NAME, PluginInfo.VERSION)]
    [BepInDependency("com.orendain.demeomods.houserules.core")]
    [BepInDependency(OldBoardSync, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource? Log;

        // The separate AdvancedBoardSync plugin: loaded first when it is still installed (soft dependency).
        private const string OldBoardSync = "com.runiiii.advancedboardsync";

        private static readonly Type[] Rules =
        {
            // Progression
            typeof(LevelUpRule),
            typeof(LevelLossOnReviveRule),
            typeof(ActionPointsCounterRule),
            // Critical hits
            typeof(FreeBuffOnCritRule),
            typeof(FreeArmorOnCritRule),
            // Heroes' hand
            typeof(CardLimitExtendedRule),
            // Enemies: strength and spawns
            typeof(PartyScaledEnemiesRule),
            typeof(AIDirectorRule),
            typeof(FloorSpawnBudgetRule),
            typeof(BossWaveRule),
            // Monster behaviours
            typeof(ChargedShockwaveRule),
            typeof(SpendAllActionPointsRule),
            // Summons
            typeof(PieceAbilitySummonListRule),
            // Keyholders and bosses
            typeof(KeyholderStatsRule),
            typeof(SecondKeyholderRule),
            typeof(MapPoolEveryGameRule),
            // States
            typeof(BornWithStateRule),
            // Multiplayer
            typeof(AdvancedBoardSyncRule),
            // Display
            typeof(HudRule),
            typeof(HideAdvancedStatsRule),
            typeof(IntroTextRule),
        };

        // The game patches, applied by Gate while a ruleset uses AscendedRules (rule patches first).
        // ExtendedRules adds its own with Gate.AddPatches.
        private static readonly Action<Harmony>[] Patches =
        {
            PieceSpec.Patch,
            LevelUpRule.Patch,
            LevelLossOnReviveRule.Patch,
            CritHook.Patch,
            PartyScaledEnemiesRule.Patch,
            AIDirectorRule.Patch,
            CardLimitExtendedRule.Patch,
            // The six fixes, always on while a ruleset uses AscendedRules.
            ElectricHitsEnemyPropsHardcoded.Patch,
            FixBerserkEndTurnHardcoded.Patch,
            FixLampExplosionFreezeHardcoded.Patch,
            FixLampSlotHardcoded.Patch,
            FixTeamlessFreezeHardcoded.Patch,
            LevelRecapLogHardcoded.Patch,
            HudRule.Patch,
            HideAdvancedStatsRule.Patch,
            IntroTextRule.Patch,
            AscendedPointsHardcoded.Patch,
            BoardSyncHardcoded.Patch,
            BossExtraActionsHardcoded.Patch,
            KeyholderHardcoded.Patch,
            LevelSequencePoolHardcoded.Patch,
            MotherCySecondKeyholderHardcoded.Patch,
            RatKingShockwaveHardcoded.Patch,
            RiftCorruptionLookHardcoded.Patch,
            SummonListHardcoded.Patch,
            Volcom2BossWaveHardcoded.Patch,
            Volcom2Floor2BudgetHardcoded.Patch,
        };

        private void Awake()
        {
            Log = Logger;
            Gate.Init(Patches);

            // Always on: writes the game's own data once, before any mode changes it.
            try { GameDataExport.Patch(new Harmony(PluginInfo.GUID + ".export")); }
            catch (Exception ex) { Log.LogWarning($"[GameDataExport] Not patched: {ex.Message}"); }

            // One rule that fails to register must not keep the others out.
            var registered = 0;
            foreach (var rule in Rules)
            {
                // Two rules of the same name: a ruleset could not tell them apart.
                if (rule == typeof(AdvancedBoardSyncRule) && BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(OldBoardSync))
                {
                    Log.LogWarning("[Plugin] AdvancedBoardSync.BIE.dll is still installed: its AdvancedBoardSync rule is used. That DLL can be removed.");
                    continue;
                }

                try
                {
                    HR.Rulebook.Register(rule);
                    registered++;
                }
                catch (Exception ex)
                {
                    Log.LogError($"[Plugin] {rule.Name} not registered: {ex.Message}");
                }
            }

            Log.LogInfo($"{PluginInfo.NAME} v{PluginInfo.VERSION} loaded, {registered} of {Rules.Length} rules registered.");
        }
    }

    internal static class PluginInfo
    {
        public const string GUID = "com.runiiii.demeomods.ascendedrules";
        public const string NAME = "AscendedRules";
        public const string VERSION = "0.9.13";
    }
}
