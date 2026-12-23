// ============================================================
//  AscendedRules — Volcom2BossWaveHardcoded.cs
// ============================================================
//
// Volcom 2.0 only: the boss floor gets back the wave of monsters that the
// game spawns around the boss at the start of a boss level.
//
// Natively, AIDirectorController2.SpawnBossAndMinions places the boss and
// then ends with a CustomSpawn around it (spawn zone of the boss, budget
// dataHelper.GetDifficultPowerIndexLevel(current level), zone saturation on,
// monsters costing 5 to 99, SpawnType 5, bloodhound on). HouseRules'
// MonsterDeckOverridden replaces the whole method with its own prefix, which
// places the Boss (the Root Lord) and nothing else, so that wave never came,
// and the transpilers of BossSpawnBudgetAdjustedHardcoded and
// BossSpawnPowerIndexBudgetAdjustedHardcoded, written on the native method,
// never run either.
//
// Fix: a postfix on SpawnBossAndMinions (it runs even though the original
// was skipped) does the native CustomSpawn again, in a spawn zone picked the
// same way as MotherCySecondKeyholderHardcoded does for MotherCy
// (PickSpawnZoneForKeyholder, tag 3), with the budget multiplied by
// BudgetMultiplier. On a boss level the monsters come from the BossDeck.
//
// Then one BigBoiMutant is placed near the exit (the spawn zone closest to
// it), on a random free tile, with the AIDirectorAmbientEnemy state like the
// director's own monsters. Its kit (RaiseRoots, Grapple...) is in the JSON.
// The one near the entrance was removed on 12 Nov 2026.
//
// Patch: Postfix on AIDirectorController2.SpawnBossAndMinions

namespace AscendedRules.Internal
{

    using System;
    using System.Linq;
    using System.Reflection;
    using Boardgame;
    using Boardgame.AIDirector;
    using Boardgame.Board;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;

    public static class Volcom2BossWaveHardcoded
    {
        private const int SpawnTypeAmbient = 5, KeyholderZoneTag = 3; // native values
        private const int NativeMinCost = 5, NativeMaxCost = 99;

        // Read while the game runs, never when the patch is applied (the rule's
        // Config may not be set yet then).
        private static BossWaveConfig? Wave => BossWaveRule.Active ? BossWaveRule.Config : null;
        public static int MinCost() => Wave?.MinCost ?? NativeMinCost;
        public static int MaxCost() => Wave?.MaxCost ?? NativeMaxCost;
        public static int ScaleBudget(int budget) => Wave == null ? budget : (int)Math.Round(budget * Wave.BudgetMultiplier);

        // MonsterDeckOverridden replaces SpawnBossAndMinions with its own prefix, which
        // places the boss and nothing else: the wave must then be spawned again here.
        private static bool MonsterDeckReplacesBossSpawn() =>
            HouseRules.Core.HR.SelectedRuleset?.Rules?.Any(r => r.GetType().Name == "MonsterDeckOverriddenRule") == true;

        private static MethodInfo? _pickZone, _customSpawn;
        private static FieldInfo? _spawnZone;

        public static void Patch(Harmony harmony)
        {
            var spawnBoss = AccessTools.Method(typeof(AIDirectorController2), "SpawnBossAndMinions");
            _pickZone = AccessTools.Method(typeof(AIDirectorController2), "PickSpawnZoneForKeyholder");
            _customSpawn = AccessTools.Method(typeof(AIDirectorController2), "CustomSpawn");
            var resultType = AccessTools.Inner(typeof(AIDirectorController2), "PickSpawnZoneForKeyholderResult");
            _spawnZone = resultType == null ? null : AccessTools.Field(resultType, "spawnZone");
            if (spawnBoss == null || _pickZone == null || _customSpawn == null || _spawnZone == null)
            {
                Plugin.Log?.LogWarning("[Volcom2BossWaveHardcoded] A game member was not found — no wave around the boss in Volcom 2.0.");
                return;
            }
            harmony.Patch(spawnBoss, postfix: new HarmonyMethod(typeof(Volcom2BossWaveHardcoded), nameof(Postfix)),
                transpiler: new HarmonyMethod(typeof(Volcom2BossWaveHardcoded), nameof(Transpiler)));
            Plugin.Log?.LogInfo("[Volcom2BossWaveHardcoded] Patch applied: wave of monsters around the boss (BossWave).");
        }

        private static void Postfix(AIDirectorController2 __instance, AIDirectorContext context, Utils.IRnd rng, ref TransientBoardState boardState)
        {
            try
            {
                if (context == null || Wave == null || !MonsterDeckReplacesBossSpawn()) return;

                var pickArgs = new object?[] { context, rng, boardState, Enum.ToObject(_pickZone!.GetParameters()[3].ParameterType, KeyholderZoneTag) };
                var result = _pickZone.Invoke(__instance, pickArgs);
                boardState = (TransientBoardState)pickArgs[2]!;
                var zone = result == null ? null : _spawnZone!.GetValue(result);
                if (zone == null)
                {
                    Plugin.Log?.LogWarning("[Volcom2BossWaveHardcoded] No spawn zone found — no wave around the boss.");
                    return;
                }

                var helper = context.dataHelper;
                var baseBudget = helper.GetDifficultPowerIndexLevel(helper.GetCurrentLevelIndex(), context);
                var budget = ScaleBudget(baseBudget);
                var p = _customSpawn!.GetParameters();
                var args = new object?[]
                {
                    context, zone, rng, budget, true, MinCost(), MaxCost(),
                    Enum.ToObject(p[7].ParameterType, SpawnTypeAmbient), boardState, true,
                };
                var spawned = _customSpawn.Invoke(__instance, args);
                boardState = (TransientBoardState)args[8]!;
                Plugin.Log?.LogInfo($"[Volcom2BossWaveHardcoded] Wave around the boss: budget {baseBudget} x{Wave.BudgetMultiplier} = {budget}, {spawned} monster(s) spawned.");

                var zones = context.spawnZoneModel.GetAllZones();
                var exit = zones.OrderBy(z => z.NumStepsToExit).FirstOrDefault();
                if (Wave.NearExit is BoardPieceId extra) PlaceMutant(context, rng, exit, "exit", extra, ref boardState);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Volcom2BossWaveHardcoded] Wave not spawned: {ex.Message}");
            }
        }

        // The native SpawnBossAndMinions ends with CustomSpawn(..., budget, ..., 5, 99, ...):
        // the cost bounds become MinCost()/MaxCost() and the budget goes through ScaleBudget().
        private static System.Collections.Generic.IEnumerable<CodeInstruction> Transpiler(System.Collections.Generic.IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var call = list.FindIndex(ci => ci.opcode == System.Reflection.Emit.OpCodes.Call && ci.operand is MethodInfo mi && mi.Name == "CustomSpawn");
            if (call < 7
                || list[call - 5].opcode != System.Reflection.Emit.OpCodes.Ldc_I4_5
                || !(list[call - 4].opcode == System.Reflection.Emit.OpCodes.Ldc_I4_S && list[call - 4].operand is sbyte sb && sb == 99)
                || !(list[call - 7].opcode == System.Reflection.Emit.OpCodes.Callvirt && list[call - 7].operand is MethodInfo pi && pi.Name == "GetDifficultPowerIndexLevel"))
            {
                Plugin.Log?.LogWarning("[Volcom2BossWaveHardcoded] SpawnBossAndMinions does not look as expected: native boss wave values kept.");
                return list;
            }
            list[call - 5] = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(Volcom2BossWaveHardcoded), nameof(MinCost)));
            list[call - 4] = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(Volcom2BossWaveHardcoded), nameof(MaxCost)));
            list.Insert(call - 6, new CodeInstruction(System.Reflection.Emit.OpCodes.Call, AccessTools.Method(typeof(Volcom2BossWaveHardcoded), nameof(ScaleBudget))));
            return list;
        }

        private static void PlaceMutant(AIDirectorContext context, Utils.IRnd rng, SpawnZone? zone, string where, BoardPieceId piece, ref TransientBoardState boardState)
        {
            try
            {
                if (zone == null) { Plugin.Log?.LogWarning($"[Volcom2BossWaveHardcoded] No spawn zone near the {where} — {piece} not placed."); return; }
                var tiles = zone.GetAllFreeTiles(ref boardState);
                if (tiles == null || tiles.Count == 0) { Plugin.Log?.LogWarning($"[Volcom2BossWaveHardcoded] No free tile near the {where} — {piece} not placed."); return; }
                rng.DeterministicShuffle(ref tiles);
                var tile = tiles[0];
                var settings = new PieceSpawnSettings(piece, (Team)2).SetRandomRotation(rng).SetSpawnTile(tile);
                settings.AddEffectState(EffectStateType.AIDirectorAmbientEnemy);
                context.spawner.SpawnPiece(context, settings, ref boardState);
                Plugin.Log?.LogInfo($"[Volcom2BossWaveHardcoded] {piece} placed near the {where} at {tile.x},{tile.y}.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Volcom2BossWaveHardcoded] BigBoiMutant near the {where} not placed: {ex.Message}");
            }
        }
    }
}
