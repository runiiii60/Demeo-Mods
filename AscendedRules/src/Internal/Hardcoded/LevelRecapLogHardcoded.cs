// ============================================================
//  AscendedRules — LevelRecapLogHardcoded.cs
// ============================================================
//
// Writes an end-of-level summary to the BepInEx log: how many creatures spawned,
// type by type, how many were killed, and the heroes' levels. It changes nothing
// in play; it is there so that decks and spawn budgets can be judged on real
// numbers.
//
// The summary is written when a hero holding the key uses the level exit, then
// the counters start again for the next floor. Only creatures are counted, so
// gold piles, chests and doors do not inflate the numbers.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.Data;
    using Boardgame.TurnOrder;
    using DataKeys;
    using HarmonyLib;

    internal static class LevelRecapLogHardcoded
    {
        private static readonly Dictionary<BoardPieceId, int> _spawned = new Dictionary<BoardPieceId, int>();
        private static int _killed;
        private static int _levelIndex = 1;
        private static List<Piece> _playerPieces = new List<Piece>();

        // Runs each time a ruleset using AscendedRules starts: the counters start again.
        internal static void Patch(Harmony harmony)
        {
            _spawned.Clear();
            _killed = 0;
            _levelIndex = 1;
            harmony.Patch(
                original: AccessTools.Method(typeof(Piece), "CreatePiece"),
                postfix: new HarmonyMethod(typeof(LevelRecapLogHardcoded), nameof(Piece_CreatePiece_Postfix)));

            harmony.Patch(
                original: AccessTools.Method(typeof(MotherTracker), "TrackUnitDefeated"),
                prefix: new HarmonyMethod(typeof(LevelRecapLogHardcoded), nameof(TrackUnitDefeated_Prefix)));

            harmony.Patch(
                original: AccessTools.Method(
                    typeof(Interactable),
                    "OnInteraction",
                    new[] { typeof(int), typeof(IntPoint2D), typeof(GameContext), typeof(int) }),
                prefix: new HarmonyMethod(typeof(LevelRecapLogHardcoded), nameof(OnInteraction_Prefix)));

            harmony.Patch(
                original: AccessTools.Constructor(typeof(RearrangePlayerTurnOrder), new[] { typeof(TurnQueue) }),
                postfix: new HarmonyMethod(typeof(LevelRecapLogHardcoded), nameof(TurnOrder_Postfix)));
        }

        private static void TurnOrder_Postfix(TurnQueue turnQueue)
        {
            try
            {
                _playerPieces = turnQueue.GetPlayerPieces();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelRecapLog] Player list unavailable: {ex.Message}");
            }
        }

        private static void Piece_CreatePiece_Postfix(ref Piece __result)
        {
            try
            {
                if (__result == null || __result.IsPlayer() || !__result.HasPieceType(PieceType.Creature)) return;
                var id = __result.boardPieceId;
                _spawned[id] = _spawned.TryGetValue(id, out var n) ? n + 1 : 1;
            }
            catch
            {
                // A counter must never break piece creation.
            }
        }

        private static void TrackUnitDefeated_Prefix(Piece defeatedUnit)
        {
            try
            {
                if (defeatedUnit != null && !defeatedUnit.IsPlayer() && defeatedUnit.HasPieceType(PieceType.Creature))
                {
                    _killed++;
                }
            }
            catch
            {
            }
        }

        private static void OnInteraction_Prefix(int pieceId, GameContext gameContext, IntPoint2D targetTile)
        {
            try
            {
                var interactable = gameContext.pieceAndTurnController.GetInteractableAtPosition(targetTile);
                if (interactable == null || interactable.type != Interactable.Type.LevelExit) return;

                // The exit only opens with the key; without it the level is not over.
                if (!gameContext.pieceAndTurnController.TryGetPiece(pieceId, out var piece)) return;
                if (!piece.IsPlayer() || !piece.HasEffectState(EffectStateType.Key)) return;

                LogRecap();
                _spawned.Clear();
                _killed = 0;
                _levelIndex++;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelRecapLog] Recap unavailable: {ex.Message}");
            }
        }

        private static void LogRecap()
        {
            var sb = new StringBuilder();
            sb.Append($"[LevelRecapLog] End of level {_levelIndex}: {_spawned.Values.Sum()} creatures spawned, {_killed} killed");

            if (_playerPieces != null && _playerPieces.Count > 0)
            {
                // Displayed level = CritChance - 1, the convention of the level rules.
                var levels = _playerPieces
                    .Where(p => p != null && p.IsPlayer())
                    .Select(p => p.GetStatMax(Stats.Type.CritChance) - 1)
                    .ToList();
                if (levels.Count > 0)
                {
                    sb.Append($", party levels {string.Join("/", levels.Select(l => l.ToString()).ToArray())} (average {levels.Average():0.0})");
                }
            }

            Plugin.Log?.LogInfo(sb.ToString());

            // Most numerous first: the line used to judge a deck or a spawn budget.
            foreach (var kv in _spawned.OrderByDescending(kv => kv.Value))
            {
                Plugin.Log?.LogInfo($"[LevelRecapLog]     {kv.Value,4} x {kv.Key}");
            }
        }
    }
}
