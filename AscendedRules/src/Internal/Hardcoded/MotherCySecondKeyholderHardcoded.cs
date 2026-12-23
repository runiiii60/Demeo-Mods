// ============================================================
//  AscendedRules — MotherCySecondKeyholderHardcoded.cs
// ============================================================
//
// SecondKeyholder: on the last floor, a second piece joins the boss as
// an end-of-level keyholder; both must die to finish the level.
//
// This is the vanilla forest finale. There, AIDirectorController2.
// SpawnBossAndMinions spawns the Root Lord and MotherCy each with the same
// three states (35, 33 and KeyEndChest), and BoardgameActionPieceDied counts
// the pieces still holding KeyEndChest before ending the level. HouseRules'
// MonsterDeckOverridden replaces that method with its own and spawns a single
// Boss, so the second piece is added here, after it: a keyholder spawn zone is
// picked with the native PickSpawnZoneForKeyholder (same tag as the native
// non-forest boss, 3) and the piece is spawned there with the same states as
// the boss. Its stats and kit come from the ruleset JSON (and from
// KeyholderStats, which sees its KeyEndChest).
//
// Key of the first boss killed: the forest finale (this run's game type) flies
// it to the second lock of the forest end chest (ForestBossKilledSequence);
// any other game type hides it. On a non-forest map there is no such chest
// and the key stayed floating, so when the first end-chest piece is not a
// ForestEndLevelChest the game type is switched off Forest for that one call
// and the native "hide the key" path runs.
//
// Any error leaves the single native boss / the native key.
//
// Patch: Postfix on Boardgame.AIDirector.AIDirectorController2.SpawnBossAndMinions;
//        Prefix + Finalizer on BoardgameActionPieceDied.AddBossKilledSequences

namespace AscendedRules.Internal
{

    using System;
    using System.Reflection;
    using Boardgame;
    using Boardgame.AIDirector;
    using Boardgame.Board;
    using Boardgame.BoardgameActions;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;

    public static class MotherCySecondKeyholderHardcoded
    {
        private const int KeyholderZoneTag = 3; // native tag for the boss outside the forest adventure

        private static MethodInfo? _pickZone;
        private static FieldInfo? _keyHolderPosition, _spawner;
        private static AccessTools.FieldRef<BoardgameActionPieceDied, LevelSequence.GameType>? _gameType;
        private static BoardgameActionPieceDied? _switched;
        private static FieldInfo? _killedBosses;

        public static void Patch(Harmony harmony)
        {
            var spawnBoss = AccessTools.Method(typeof(AIDirectorController2), "SpawnBossAndMinions");
            _pickZone = AccessTools.Method(typeof(AIDirectorController2), "PickSpawnZoneForKeyholder");
            var resultType = AccessTools.Inner(typeof(AIDirectorController2), "PickSpawnZoneForKeyholderResult");
            _keyHolderPosition = resultType == null ? null : AccessTools.Field(resultType, "keyHolderPosition");
            _spawner = AccessTools.Field(typeof(AIDirectorContext), "spawner");

            if (spawnBoss == null || _pickZone == null || _keyHolderPosition == null || _spawner == null)
            {
                Plugin.Log?.LogWarning("[MotherCySecondKeyholderHardcoded] A game member was not found — patch skipped, the last floor keeps a single keyholder.");
                return;
            }

            harmony.Patch(spawnBoss, postfix: new HarmonyMethod(typeof(MotherCySecondKeyholderHardcoded), nameof(Postfix)));

            Plugin.Log?.LogInfo("[MotherCySecondKeyholderHardcoded] Patch applied — last floor: a second keyholder next to the boss.");

            var bossKilled = AccessTools.Method(typeof(BoardgameActionPieceDied), "AddBossKilledSequences");
            _gameType = AccessTools.FieldRefAccess<BoardgameActionPieceDied, LevelSequence.GameType>("currentGameType");
            _killedBosses = AccessTools.Field(typeof(BoardgameActionPieceDied), "killedBosses");
            if (bossKilled == null || _gameType == null || _killedBosses == null)
            {
                Plugin.Log?.LogWarning("[MotherCySecondKeyholderHardcoded] AddBossKilledSequences not found — the first boss's key keeps its native path.");
                return;
            }
            harmony.Patch(bossKilled, prefix: new HarmonyMethod(typeof(MotherCySecondKeyholderHardcoded), nameof(Key_Prefix)),
                finalizer: new HarmonyMethod(typeof(MotherCySecondKeyholderHardcoded), nameof(Key_Finalizer)));
        }

        // No forest end chest on this map: take the native non-forest path (the key disappears) instead of floating.
        private static void Key_Prefix(BoardgameActionPieceDied __instance, PieceAndTurnController pieceAndTurnController)
        {
            try
            {
                if (!SecondKeyholderRule.Active) return;
                if (!(_killedBosses!.GetValue(__instance) is System.Collections.ICollection bosses) || bosses.Count == 0) return; // runs on every death: only a boss key matters

                if (_gameType!(__instance) != LevelSequence.GameType.Forest) return;
                var chest = pieceAndTurnController.FindFirstPiece(p => p.HasPieceType(PieceType.EndLevelChest), PieceAndTurnController.SearchPiece.All);
                if (chest != null && chest.boardPieceId == BoardPieceId.ForestEndLevelChest) return; // two-lock chest: the key goes into its lock
                _gameType(__instance) = LevelSequence.GameType.Invalid;
                _switched = __instance;
                Plugin.Log?.LogInfo($"[MotherCySecondKeyholderHardcoded] No forest end chest ({(chest == null ? "none" : chest.boardPieceId.ToString())}) — the boss key disappears.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[MotherCySecondKeyholderHardcoded] Key check error (native key path): {ex.Message}");
            }
        }

        private static void Key_Finalizer()
        {
            if (_switched == null) return;
            _gameType!(_switched) = LevelSequence.GameType.Forest;
            _switched = null;
        }

        private static void Postfix(AIDirectorController2 __instance, AIDirectorContext context, Utils.IRnd rng, ref TransientBoardState boardState)
        {
            try
            {
                if (!SecondKeyholderRule.Active) return;

                var args = new object?[] { context, rng, boardState, Enum.ToObject(_pickZone!.GetParameters()[3].ParameterType, KeyholderZoneTag) };
                var result = _pickZone.Invoke(__instance, args);
                boardState = (TransientBoardState)args[2]!;
                if (result == null) { Plugin.Log?.LogWarning("[MotherCySecondKeyholderHardcoded] No spawn zone found for the second keyholder."); return; }

                var tile = (Boardgame.Data.IntPoint2D)_keyHolderPosition!.GetValue(result);
                var settings = new PieceSpawnSettings(SecondKeyholderRule.Config, TeamData.PVE_ENEMY_TEAM)
                    .SetSpawnTile(tile)
                    .SetRandomRotation(rng)
                    .SetHasBloodhound((PieceSpawnSettings.BloodHoundStatus)1)
                    .AddEffectState((EffectStateType)35)
                    .AddEffectState((EffectStateType)33)
                    .AddEffectState(EffectStateType.KeyEndChest);

                var spawner = (AIDirectorSpawner)_spawner!.GetValue(context);
                spawner.SpawnPiece(context, settings, ref boardState);

                Plugin.Log?.LogInfo($"[MotherCySecondKeyholderHardcoded] {SecondKeyholderRule.Config} spawned as second keyholder at {tile}.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[MotherCySecondKeyholderHardcoded] Error (single keyholder kept): {ex}");
            }
        }
    }
}
