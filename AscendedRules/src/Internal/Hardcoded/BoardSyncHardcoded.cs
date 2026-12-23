// ============================================================
//  AscendedRules — BoardSyncHardcoded.cs
// ============================================================
//
// Host only: players who joined the game see the same monster as the host
// after an enemy summon (a rift, a piece spawning another).
//
// The problem. A summon cast by an ability is computed on every player's
// game: the host only sends "this ability was used", and each game builds
// the spawned pieces itself in GameplaySequence.GetAbilityPieceSpawnSettings,
// from its own lists, numbering them with
// NetworkIDController.GenerateLocalNetworkID (50 000 000 + a local counter).
// A guest does not have the ruleset's lists (JSON decks, random lists and
// summon lists), so it can create another piece (a scorpion where
// the host has a goblin) under the same number.
// HouseRules then sends the whole board to everyone (BoardSyncer, a
// "Recovery"), but the guest's game keeps the model already on screen for
// any piece whose number it knows (PieceAndTurnController.UpdateFullState):
// the piece becomes a goblin in the rules and stays a scorpion on screen
// until the guest reconnects.
//
// The fix. On the host, just before a summon cast by a piece the game plays
// itself (an enemy, or an ally of the heroes such as a rift a hero opened)
// builds its pieces, the local counter jumps ahead by Skip. The host's new
// pieces get numbers the guest has never used, so at the next board sync the guest creates the
// right models and removes its wrong ones (UpdateFullState destroys the
// models left without a piece). The board sync also carries the host's
// counter, so both games count from the same value again afterwards.
// A board sync is asked from HouseRules after every such summon
// (BoardSyncer.ScheduleSync): HouseRules sends it at the end of the
// monster's action, or at once during a hero's turn. On its own it only
// reacts to abilities whose name has Spawn, Summon or Lamp in it.
//
// Not touched: a summon a hero casts himself, from a card (the guest who
// played it can use what it summoned right away, so its numbers must stay
// the host's), and the summons that do not go through
// GetAbilityPieceSpawnSettings (RaiseRoots, RootWall, Emerge, slime and rift
// fusion).
//
// A rift opened by a hero is covered: the game plays it, so it counts as an
// enemy here (since 12 Nov 2026).
//
// Driven by the AdvancedBoardSync rule: without it in the ruleset, the prefix
// leaves the numbers alone and the other two do nothing. Taken on 23 Dec 2026
// from the separate plugin AdvancedBoardSync.BIE.dll.
//
// Patch: Prefix + Postfix + Finalizer on
//        Boardgame.GameplayEffects.GameplaySequence.GetAbilityPieceSpawnSettings

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using AscendedRules.Rules;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.GameplayEffects;
    using HarmonyLib;

    public static class BoardSyncHardcoded
    {
        // How far the host's counter jumps before a summon. It only has to be larger than the
        // number of pieces one summon can create, so the host's numbers never meet the guest's.
        private const int Skip = 64;

        // Same wrap as NetworkIDController.GenerateLocalNetworkID.
        private const int CounterSize = 10000000;

        private static FieldInfo? _attacker;
        private static MethodInfo? _scheduleSync;

        public static void Patch(Harmony harmony)
        {
            var method = AccessTools.Method(typeof(GameplaySequence), "GetAbilityPieceSpawnSettings");
            _attacker = AccessTools.Field(typeof(AbilityContext), "attacker");
            _scheduleSync = AccessTools.Method(AccessTools.TypeByName("HouseRules.Core.BoardSyncer"), "ScheduleSync");

            if (method == null || _attacker == null)
            {
                Plugin.Log?.LogWarning("[AdvancedBoardSync] GetAbilityPieceSpawnSettings or its members not found — patch skipped, guests may see other monsters after a summon.");
                return;
            }
            if (_scheduleSync == null)
                Plugin.Log?.LogWarning("[AdvancedBoardSync] HouseRules BoardSyncer.ScheduleSync not found — the board sync after a summon is left to HouseRules alone.");

            harmony.Patch(method,
                prefix: new HarmonyMethod(typeof(BoardSyncHardcoded), nameof(Prefix)),
                postfix: new HarmonyMethod(typeof(BoardSyncHardcoded), nameof(Postfix)),
                finalizer: new HarmonyMethod(typeof(BoardSyncHardcoded), nameof(Finalizer)));

            Plugin.Log?.LogInfo("[AdvancedBoardSync] Patch applied: guests see the host's monsters after a summon.");
        }

        // __state is true when the counter was moved for this call.
        private static void Prefix(AbilityContext abilityContext, out bool __state)
        {
            __state = false;
            if (!AdvancedBoardSyncRule.Active) return;
            try
            {
                var performer = ((Target)_attacker!.GetValue(abilityContext)).piece;
                if (performer == null || performer.IsPlayer()) return;

                var game = Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;
                if (game == null || game.networkController == null || !game.networkController.IsMasterClient) return;

                Move(Skip);
                __state = true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AdvancedBoardSync] Error before a summon (numbers left as they are): {ex.Message}");
            }
        }

        private static void Postfix(GameplaySequence __instance, List<PieceSpawnSettings> __result, bool __state)
        {
            if (!__state) return;
            try
            {
                // Nothing was created: the jump is taken back, so the host and the guests keep counting together.
                if (__result == null || __result.Count == 0)
                {
                    Move(-Skip);
                    return;
                }

                _scheduleSync?.Invoke(null, null);
                Plugin.Log?.LogInfo($"[AdvancedBoardSync] Summon ({__result.Count} piece(s), first number {__result[0].networkID}) — numbers moved by {Skip}, board sync asked.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AdvancedBoardSync] Error after a summon: {(ex.InnerException ?? ex).Message}");
            }
        }

        // The original threw: no piece was created, the jump is taken back.
        private static void Finalizer(Exception __exception, bool __state)
        {
            if (__exception == null || !__state) return;
            try { Move(-Skip); } catch { }
        }

        private static void Move(int by)
        {
            var value = (NetworkIDController.getLocalNetworkIdentifier() + by) % CounterSize;
            if (value < 0) value += CounterSize;
            NetworkIDController.overrideLocalNetworkIdentifier(value);
        }
    }
}
