// ============================================================
//  AscendedRules — SummonRules.cs
// ============================================================
//
// Summons and death abilities. The summons go through
// Internal\Hardcoded\SummonListHardcoded (and HeroRiftAlliesHardcoded for the
// heroes' rifts); the abilities' own data (overkill flags, lamps' death
// abilities) is changed when the ruleset starts and put back when it ends.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using AscendedRules.Internal;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardgameActions;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;

    public sealed class SummonEntry
    {
        // The pieces summoned, exactly (a piece listed twice comes twice; empty = nothing).
        public List<BoardPieceId> Pieces = new List<BoardPieceId>();

        // null: exactly Pieces. "Add": Pieces join the ability's random list.
        // "Replace": the random list becomes Pieces (the number stays the ability's own).
        public string? RandomList;

        // Only the first time in a game; nothing after.
        public bool OncePerGame;

        // A piece with this many alive already is replaced by CapReplacement (or left out).
        public Dictionary<BoardPieceId, int> Caps = new Dictionary<BoardPieceId, int>();
        public BoardPieceId? CapReplacement;

        // Search the closest free tile up to this distance (0 = the ability's own).
        public int MaxDistance;

        // The summons hold no key.
        public bool NoKey;
    }

    public sealed class PieceSummonEntry
    {
        // The pieces summoned, exactly (a piece listed twice comes twice; empty = nothing).
        public List<BoardPieceId> Pieces = new List<BoardPieceId>();

        // Only the first time in a game; nothing after.
        public bool OncePerGame;

        // A piece with this many alive already is left out.
        public Dictionary<BoardPieceId, int> Caps = new Dictionary<BoardPieceId, int>();

        // Search the closest free tile up to this distance (0 = the ability's own).
        public int MaxDistance;
    }

    // Ascended's SummonList (18 Dec 2026): what a summoning ability brings when this piece uses it,
    // alive and dying alike. Keys: a piece, optionally ":Keyholder", ":Heroes" or ":Enemies";
    // ":Alive" and ":Dead" are not read. A piece listed in SummonList too follows SummonList.
    // Not for SpawnTombstone, SpawnExplodingBarrel (they freeze the game) or SummoningRiftFusion.
    //   { "Rule": "PieceAbilitySummonList", "Config": {
    //       "RootLord": { "SpawnBossMinions": { "Pieces": ["RootCreeper", "RootCreeper", "RootBeast", "RootBeast"] } },
    //       "SummoningRiftSmall:Heroes": { "SpawnLesserMonster": { "Pieces": ["Verochka"], "Caps": { "Verochka": 3 } } } } }
    public sealed class PieceAbilitySummonListRule : AscendedRule<PieceAbilitySummonListRule, Dictionary<string, Dictionary<AbilityKey, PieceSummonEntry>>>, IMultiplayerSafe
    {
        public PieceAbilitySummonListRule(Dictionary<string, Dictionary<AbilityKey, PieceSummonEntry>> config)
            : base(config ?? new Dictionary<string, Dictionary<AbilityKey, PieceSummonEntry>>()) { }

        public override string Description => "Summons set per piece and ability";
    }
}
