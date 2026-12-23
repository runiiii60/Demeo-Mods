// ============================================================
//  AscendedRules — StateRules.cs
// ============================================================
//
// Overcharge and other states. The rules drive patches in Internal\Hardcoded
// (RiftCorruptionLookHardcoded for the born states and the counter,
// CryptUnheardHardcoded for the grapple and the charge on cast); immunities are
// written into the pieces' data before the game is created and put back when
// the ruleset ends.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;

    // These pieces are born with these states and keep them for good (PieceSpec keys).
    //   { "Rule": "BornWithState", "Config": { "SummoningRiftSmall": ["Overcharge", "Corruption"], "TheUnheard:Keyholder": ["Overcharge"] } }
    public sealed class BornWithStateRule : AscendedRule<BornWithStateRule, Dictionary<string, List<EffectStateType>>>, IMultiplayerSafe
    {
        public BornWithStateRule(Dictionary<string, List<EffectStateType>> config) : base(config ?? new Dictionary<string, List<EffectStateType>>()) { }

        public override string Description => "Some pieces are born with states and keep them";
    }
}
