// ============================================================
//  AscendedRules — KeyRules.cs
// ============================================================
//
// Floor keyholders and bosses. The rules drive patches in Internal\Hardcoded
// (KeyholderHardcoded for the keyholder's stats and the key passed on death,
// MotherCySecondKeyholderHardcoded for the second keyholder,
// LevelSequencePoolHardcoded for the maps).

namespace AscendedRules.Rules
{
    using System.Collections.Generic;
    using DataKeys;
    using HouseRules.Core.Types;
    using Newtonsoft.Json;

    // The keyholder's own copy of its piece data. Any number of the piece data
    // (StartHealth, ActionPoint, BerserkBelowHealth..., the names of HouseRules'
    // PieceConfigAdjusted) goes straight in the object; the lists have their own fields.
    public sealed class KeyholderStats
    {
        // Added to the piece's own immunities.
        public List<EffectStateType> Immunities = new List<EffectStateType>();

        // Replace the piece's lists, for the keyholder only (null = the piece's own).
        public List<AbilityKey>? Abilities;
        public List<Behaviour>? Behaviours;

        // Every other field of the JSON object: piece data name -> value.
        [JsonExtensionData]
        public Dictionary<string, object> Values = new Dictionary<string, object>();
    }

    // A keyholder (a floor key, or a last floor boss) gets its own copy of the
    // piece data, changed as listed; the other pieces of its kind keep theirs.
    // StartHealth is the health with 4 heroes (fewer heroes, less health).
    //   { "Rule": "KeyholderStats", "Config": { "RatKing": { "StartHealth": 90, "ActionPoint": 3,
    //     "BerserkBelowHealth": 0.5, "Immunities": ["Stunned"], "Abilities": ["EnemyMelee", "VerminFrenzy"], "Behaviours": ["Patrol", "AttackPlayer"] } } }
    public sealed class KeyholderStatsRule : AscendedRule<KeyholderStatsRule, Dictionary<BoardPieceId, KeyholderStats>>, IMultiplayerSafe
    {
        public KeyholderStatsRule(Dictionary<BoardPieceId, KeyholderStats> config)
            : base(config ?? new Dictionary<BoardPieceId, KeyholderStats>()) { }

        public override string Description => "Keyholders have their own stats";
    }

    // Last floor: this piece joins the boss as a second keyholder — two keys,
    // both must die. The first boss's key goes into the second lock of the
    // forest end chest, or disappears when there is no such chest.
    //   { "Rule": "SecondKeyholder", "Config": "MotherCy" }
    public sealed class SecondKeyholderRule : AscendedRule<SecondKeyholderRule, BoardPieceId>, IMultiplayerSafe
    {
        public SecondKeyholderRule(BoardPieceId config) : base(config) { }

        public override string Description => "Last floor: two keyholders";
    }

    // Every new game, "Play again" included, plays the maps drawn by HouseRules'
    // MyRandomLevelSequenceOverridden, without a boss arena in third place.
    //   { "Rule": "MapPoolEveryGame", "Config": true }
    public sealed class MapPoolEveryGameRule : AscendedRule<MapPoolEveryGameRule, bool>, IMultiplayerSafe
    {
        public MapPoolEveryGameRule(bool config) : base(config) { }

        public override string Description => "New maps every game";
    }
}
