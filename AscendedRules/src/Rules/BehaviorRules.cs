// ============================================================
//  AscendedRules — BehaviorRules.cs
// ============================================================
//
// Monster behaviours: one rule per boss (<GameBehaviour>2, named after the
// game's own behaviour) with its options, then the AI mechanics shared by several monsters, each with the
// list of the pieces it applies to. The AI plans themselves are patches in
// Internal\Hardcoded; what is in the abilities' data (spawn counts, areas,
// self stun) is changed when the ruleset starts and put back when it ends.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;

    

    public sealed class ShockwaveConfig
    {
        public List<BoardPieceId> Pieces = new List<BoardPieceId>();

        // A petrified, stunned or frozen piece neither fires nor charges.
        public bool NotWhenDisabled;

        // These pieces may also charge when their plan ends the turn (otherwise only on their last AP).
        public List<BoardPieceId> ChargeWhenTurnEnds = new List<BoardPieceId>();
    }

    // Charged shockwave: the piece charges one turn, the area lights up, the wave goes the next turn.
    //   { "Rule": "ChargedShockwave", "Config": { "Pieces": ["ElvenSummoner", "RatKing"], "NotWhenDisabled": true } }
    public sealed class ChargedShockwaveRule : AscendedRule<ChargedShockwaveRule, ShockwaveConfig>, IMultiplayerSafe
    {
        public ChargedShockwaveRule(ShockwaveConfig config) : base(config ?? new ShockwaveConfig()) { }

        public override string Description => "Charged shockwave";

        protected override void Start(Context context)
        {
            context.AbilityFactory.LoadAbility(AbilityKey.BossShockwave);
            context.AbilityFactory.LoadAbility(AbilityKey.ElvenKingShockwaveChargeup);
        }
    }

    // These pieces keep playing while they have AP left instead of ending their turn after an attack.
    //   { "Rule": "SpendAllActionPoints", "Config": ["RatKing", "SnakeBoss", "TheUnheard:Keyholder"] }
    public sealed class SpendAllActionPointsRule : AscendedRule<SpendAllActionPointsRule, List<string>>, IMultiplayerSafe
    {
        public SpendAllActionPointsRule(List<string> config) : base(config ?? new List<string>()) { }

        public override string Description => "Bosses spend all their AP";
    }
}
