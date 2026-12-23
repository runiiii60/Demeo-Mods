// ============================================================
//  AscendedRules — LevelSequencePoolHardcoded.cs
// ============================================================
//
// Every new game plays three maps of the ruleset's map pool,
// whatever adventure it is started from.
//
// HouseRules' MyRandomLevelSequenceOverridden rolls the three maps from the
// pool and writes them into GameStateMachine.levelSequence. Two cases escaped it:
//   - "Play again" (PlayAgainEventHandler.AfterResponse) builds a brand-new
//     native sequence for the adventure, so the run played the adventure's own
//     maps (seen: ElvenFloor11 / 10 / 15 instead of the rolled Towns 01 / 02 /
//     Forest 06), and the third one crashed on load (enemies planned for the
//     rolled map, scene of another one: IndexOutOfRange in GetLocalPosForTile).
//   - Desert and Towns adventures: HouseRules swaps the third map for the
//     adventure's boss arena (DesertBossFloor01, TownsBossFloor01).
// Both new-game paths go through the SerializableEventStartNewGame constructor
// before the first level is planned, so the prefix there rewrites the
// sequence's levels to [entrance] + HouseRules' rolled maps, and a boss arena
// in third position is replaced by a random pool map not already used.
// Continuing a saved game does not go through this constructor and keeps its
// saved maps.
//
// Scope: MapPoolEveryGame. Any error keeps the sequence as it was.
//
// Patch: Prefix on Boardgame.SerializableEvents.SerializableEventStartNewGame..ctor(LevelSequence, GameStates)

namespace AscendedRules.Internal
{

    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Boardgame;
    using Boardgame.SerializableEvents;
    using HarmonyLib;

    public static class LevelSequencePoolHardcoded
    {
        private static FieldInfo? _randomMaps, _pool, _levels;
        private static readonly Random _rng = new Random();

        public static void Patch(Harmony harmony)
        {
            // The HouseRules rule is looked up on first use (FindRule), not here: this DLL
            // can load before HouseRules.Essentials, and the type is not there yet.
            _levels = AccessTools.Field(typeof(LevelSequence), "levels");
            var ctor = typeof(SerializableEventStartNewGame).GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(c => c.GetParameters().FirstOrDefault()?.ParameterType == typeof(LevelSequence));

            if (_levels == null || ctor == null)
            {
                Plugin.Log?.LogWarning("[LevelSequencePoolHardcoded] A game member was not found — patch skipped, new games keep HouseRules' own sequence.");
                return;
            }

            harmony.Patch(ctor, prefix: new HarmonyMethod(typeof(LevelSequencePoolHardcoded), nameof(Prefix)));
            Plugin.Log?.LogInfo("[LevelSequencePoolHardcoded] Patch applied (outside HouseRules and the JSON, invisible in the panel) — every new game plays three maps of the pool, from any adventure.");
        }

        private static bool FindRule()
        {
            if (_randomMaps != null && _pool != null) return true;
            var rule = AccessTools.TypeByName("HouseRules.Essentials.Rules.MyRandomLevelSequenceOverriddenRule");
            _randomMaps = rule == null ? null : AccessTools.Field(rule, "_randomMaps");
            _pool = rule == null ? null : AccessTools.Field(rule, "_globalAdjustments");
            if (_randomMaps == null || _pool == null)
                Plugin.Log?.LogWarning("[LevelSequencePoolHardcoded] HouseRules' MyRandomLevelSequenceOverridden not found — sequence kept.");
            return _randomMaps != null && _pool != null;
        }

        private static void Prefix(LevelSequence levelSequence)
        {
            try
            {
                if (levelSequence == null || !MapPoolEveryGameRule.Active || !FindRule()) return;
                var rolled = _randomMaps!.GetValue(null) as List<string>;
                var pool = _pool!.GetValue(null) as List<string>;
                var levels = _levels!.GetValue(levelSequence) as string[];
                if (rolled == null || rolled.Count != 5 || levels == null || levels.Length != 6 || pool == null || pool.Count == 0) return;

                // [map1, shop1, map2, shop2, map3]: a boss arena put in third position by HouseRules goes back to the pool.
                if (!pool.Contains(rolled[4]))
                {
                    var free = pool.Where(m => m != rolled[0] && m != rolled[2]).ToList();
                    if (free.Count > 0)
                    {
                        Plugin.Log?.LogInfo($"[LevelSequencePoolHardcoded] Third map {rolled[4]} is not in the pool — replaced.");
                        rolled[4] = free[_rng.Next(free.Count)];
                    }
                }

                var wanted = new[] { levels[0] }.Concat(rolled).ToArray();
                if (wanted.SequenceEqual(levels)) return;

                _levels.SetValue(levelSequence, wanted);
                Plugin.Log?.LogInfo($"[LevelSequencePoolHardcoded] Sequence set to the pool: {string.Join(", ", wanted)} (was {string.Join(", ", levels)}).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelSequencePoolHardcoded] Error (sequence kept): {ex.Message}");
            }
        }
    }
}
