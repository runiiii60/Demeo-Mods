// ============================================================
//  AscendedRules — PieceSpec.cs
// ============================================================
//
// The piece names used as keys in the rules' Config. A key is a BoardPieceId,
// optionally followed by qualifiers separated by ":":
//
//   Keyholder   only a piece created holding a key (the floor key, or a last floor boss's)
//   Heroes      only a piece on the heroes' team (a hero's rift, a summon)
//   Enemies     only a piece that is not on the heroes' team
//   Dead        only while it dies (death abilities)
//   Alive       only while it lives
//
//   "TheUnheard:Keyholder", "SummoningRiftSmall:Enemies", "ElvenSummoner:Dead"
//
// When several keys fit a piece, the one with the most qualifiers wins, so
// "RatKing:Dead" overrides "RatKing" for a dying Rat King.
//
// The JSON alone cannot tell the keyholder from the other pieces of its kind:
// every piece created with the Key or KeyEndChest state is recorded here (patch on
// PieceSpawner.CreatePieceInternal, applied with the other patches).

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;

    internal static class PieceSpec
    {
        private static readonly Dictionary<int, Piece> _keyholders = new Dictionary<int, Piece>();
        private static readonly Dictionary<int, Piece> _floorKeyholders = new Dictionary<int, Piece>();

        public static void Patch(Harmony harmony)
        {
            _keyholders.Clear();
            _floorKeyholders.Clear();
            harmony.Patch(AccessTools.Method(typeof(PieceSpawner), "CreatePieceInternal"),
                postfix: new HarmonyMethod(typeof(PieceSpec), nameof(Create_Postfix)));
        }

        private static void Create_Postfix(PieceSpawnSettings spawnSettings, Piece __result)
        {
            if (__result != null && KeyholderHardcoded.HoldsKey(spawnSettings))
                _keyholders[__result.networkID] = __result;
            if (__result != null && spawnSettings?.statusEffects != null && spawnSettings.statusEffects.Contains(EffectStateType.Key))
                _floorKeyholders[__result.networkID] = __result;
        }

        // Created with the floor key (not the end chest key): it may have lost the Key state by the time it dies.
        internal static bool CreatedWithFloorKey(Piece? piece) =>
            piece != null && _floorKeyholders.TryGetValue(piece.networkID, out var known) && ReferenceEquals(known, piece);

        internal static bool IsKeyholder(Piece? piece) =>
            piece != null && _keyholders.TryGetValue(piece.networkID, out var known) && ReferenceEquals(known, piece);

        internal static bool Matches(string spec, BoardPieceId id, bool keyholder, bool heroTeam, bool dead)
        {
            var parts = spec.Split(':');
            if (!Enum.TryParse<BoardPieceId>(parts[0].Trim(), out var wanted) || wanted != id) return false;
            foreach (var raw in parts.Skip(1))
            {
                switch (raw.Trim().ToLowerInvariant())
                {
                    case "keyholder": if (!keyholder) return false; break;
                    case "heroes": if (!heroTeam) return false; break;
                    case "enemies": if (heroTeam) return false; break;
                    case "dead": if (!dead) return false; break;
                    case "alive": if (dead) return false; break;
                    default:
                        Plugin.Log?.LogWarning($"[PieceSpec] Unknown qualifier \"{raw}\" in \"{spec}\".");
                        return false;
                }
            }

            return true;
        }

        internal static bool Matches(string spec, Piece piece) =>
            Matches(spec, piece.boardPieceId, IsKeyholder(piece), piece.Team == TeamData.PVE_PLAYER_TEAM, piece.IsDead() || piece.GetHealth() <= 0);

        internal static bool Matches(string spec, PieceSpawnSettings settings) =>
            Matches(spec, settings.boardPieceId, KeyholderHardcoded.HoldsKey(settings),
                settings.Team == TeamData.PVE_PLAYER_TEAM, false);

        internal static bool TryFind<T>(IDictionary<string, T>? map, Func<string, bool> matches, out T value)
        {
            value = default!;
            if (map == null) return false;
            var best = map.Keys.Where(matches).OrderByDescending(k => k.Count(c => c == ':')).FirstOrDefault();
            if (best == null) return false;
            value = map[best];
            return true;
        }

        internal static bool TryFind<T>(IDictionary<string, T>? map, Piece piece, out T value) =>
            TryFind(map, k => Matches(k, piece), out value);

        internal static bool TryFind<T>(IDictionary<string, T>? map, PieceSpawnSettings settings, out T value) =>
            TryFind(map, k => Matches(k, settings), out value);

        internal static bool Any(IEnumerable<string>? list, Piece? piece) =>
            piece != null && list != null && list.Any(k => Matches(k, piece));
    }
}
