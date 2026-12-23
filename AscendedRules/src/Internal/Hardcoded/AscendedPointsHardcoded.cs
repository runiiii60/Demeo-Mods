// ============================================================
//  AscendedRules — AscendedPointsHardcoded.cs
// ============================================================
//
// Counts the heroes' action points on the StrengthInNumbers icon.
// The game syncs that effect's duration over the network and
// shows it as a numbered buff icon.
//
// Two uses:
//   - LevelUp with "Progression": "Points": the counter is the percentage of the
//     next level; at 100 the hero gains a level (LevelUpRule.GainLevel) and 100 is
//     taken off, so nothing is lost. Values come from LevelUp's "Points".
//   - ActionPointsCounter alone: display only, a running total for the whole run
//     (capped at 998, above which the game treats the duration as "permanent"),
//     with the values below.
//
// Display-only values follow TheGrayAlien's pace
// (x4.25 per raw point). What is counted:
//   - hits and crits (Ability.GenerateAttackDamage), kills
//     (MotherTracker.TrackUnitDefeated), chests, stands, doors, fountains and the
//     level exit (Interactable.OnInteraction), revives (MotherTracker.TrackRevive),
//     gold pickups (BoardgameActionPiecePickup);
//   - summons credit their owner, an exploding lamp credits the hero who set it off;
//   - a negative total cancels the gain but never takes points away.
//
// Scope: ActionPointsCounter, or LevelUp in "Points" mode. Any error leaves the counter as it was.
//
// Patch: Postfix on Piece.CreatePiece, Ability.GenerateAttackDamage and the
//        RearrangePlayerTurnOrder constructor; Prefix on
//        MotherTracker.TrackUnitDefeated / TrackRevive, Interactable.OnInteraction
//        and the BoardgameActionPiecePickup constructor

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using Boardgame.BoardgameActions;
    using Boardgame.Data;
    using Boardgame.TurnOrder;
    using DataKeys;

    using HarmonyLib;

    public static class AscendedPointsHardcoded
    {
        // Display-only values (ActionPointsCounter without LevelUp "Points").
        private static readonly LevelPointsConfig DisplayPoints = new LevelPointsConfig
        {
            KillEnemy = 0.85f, HurtEnemy = 1.33f, HurtBoss = 1.85f, KillBoss = 12.48f,
            HurtSelf = -1f, KillSelf = -2f, BuffPlayer = 1f, HurtPlayer = -1f, KillPlayer = -2f, RevivePlayer = 4f,
            LootGold = 1.5f, LootChest = 2.15f, LootStand = 1.5f, OpenDoor = 1f, UnlockDoor = 1.2f, UseFountain = 4f,
            Keyholder = 0.53f, CritBonus = 1.33f, FloorClearBonus = 4f, KillHealthDivisor = 10, LevelPercentage = 4.25f,
            // Ascended's bosses, by floor (Point Progressive's 12.48 / 15.15 / 17.82).
            BossPieces = new Dictionary<BoardPieceId, float>
            {
                { BoardPieceId.ElvenSummoner, 12.48f },
                { BoardPieceId.RatKing, 15.15f },
                { BoardPieceId.RootLord, 17.82f },
                { BoardPieceId.MotherCy, 17.82f },
            },
        };
        private const int MaxShown = 998;
        private const int PerLevel = 100;

        private static LevelPointsConfig P => LevelUpRule.PointsMode ? LevelUpRule.Config.Points ?? new LevelPointsConfig() : DisplayPoints;

        private static List<Piece> _playerPieces = new List<Piece>();
        private static Piece? _lampSource;

        private static bool Active => ActionPointsCounterRule.Active || LevelUpRule.PointsMode;

        public static void Patch(Harmony harmony)
        {
            var self = typeof(AscendedPointsHardcoded);
            harmony.Patch(AccessTools.Method(typeof(Piece), "CreatePiece"), postfix: new HarmonyMethod(self, nameof(CreatePiece_Postfix)));
            harmony.Patch(AccessTools.Method(typeof(Ability), "GenerateAttackDamage"), postfix: new HarmonyMethod(self, nameof(GenerateAttackDamage_Postfix)));
            harmony.Patch(AccessTools.Method(typeof(MotherTracker), "TrackUnitDefeated"), prefix: new HarmonyMethod(self, nameof(TrackUnitDefeated_Prefix)));
            harmony.Patch(AccessTools.Method(typeof(Interactable), "OnInteraction", new[] { typeof(int), typeof(IntPoint2D), typeof(GameContext), typeof(int) }),
                prefix: new HarmonyMethod(self, nameof(OnInteraction_Prefix)));
            harmony.Patch(AccessTools.Method(typeof(MotherTracker), "TrackRevive"), prefix: new HarmonyMethod(self, nameof(TrackRevive_Prefix)));
            harmony.Patch(AccessTools.Constructor(typeof(BoardgameActionPiecePickup), new[] { typeof(GameContext), typeof(int), typeof(IntPoint2D), typeof(int), typeof(int) }),
                prefix: new HarmonyMethod(self, nameof(PiecePickup_Prefix)));
            harmony.Patch(AccessTools.Constructor(typeof(RearrangePlayerTurnOrder), new[] { typeof(TurnQueue) }),
                postfix: new HarmonyMethod(self, nameof(RearrangeTurnOrder_Postfix)));

            Plugin.Log?.LogInfo("[AscendedPointsHardcoded] Patch applied — Ascended: action points counted on the StrengthInNumbers icon, display only.");
        }

        private static int GetPoints(Piece piece)
        {
            var pts = piece.effectSink.GetEffectStateDurationTurnsLeft(EffectStateType.StrengthInNumbers);
            return pts > MaxShown ? 0 : pts;
        }

        private static void SetPoints(Piece piece, int points)
        {
            piece.effectSink.RemoveStatusEffect(EffectStateType.StrengthInNumbers);
            piece.effectSink.AddStatusEffect(EffectStateType.StrengthInNumbers, points);
        }

        private static void AddPoints(Piece? piece, float rawPoints)
        {
            try
            {
                if (!Active || piece == null || !piece.IsPlayer() || rawPoints <= 0) return;
                var points = GetPoints(piece) + (int)Math.Round(rawPoints * P.LevelPercentage);
                if (LevelUpRule.PointsMode)
                {
                    var game = Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;
                    while (points >= PerLevel && LevelUpRule.Level(piece) < LevelUpRule.Config.MaxLevel)
                    {
                        points -= PerLevel;
                        LevelUpRule.GainLevel(piece, game);
                    }
                    // Max level: the bar stays full.
                    points = Math.Min(points, PerLevel - 1);
                }
                SetPoints(piece, Math.Min(MaxShown, points));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Error while counting points: {ex.Message}");
            }
        }

        // LevelLossOnRevive in Points mode: the lower level starts again from 0.
        internal static void ResetPoints(Piece piece)
        {
            try { SetPoints(piece, 0); }
            catch (Exception ex) { Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Points not reset: {ex.Message}"); }
        }

        private static void CreatePiece_Postfix(Piece __result)
        {
            if (!Active || __result == null || !__result.IsPlayer()) return;
            try { SetPoints(__result, 0); } catch { }
        }

        private static bool IsBoss(Piece piece) => piece.HasPieceType(PieceType.Boss) || P.BossPieces.ContainsKey(piece.boardPieceId);

        private static bool IsLamp(Piece? piece) =>
            piece != null && piece.HasPieceType(PieceType.Prop) && piece.ToString().Contains("Lamp");

        // The hero who gets the points for a unit's action (summons credit their owner).
        private static Piece? ResolveHero(Piece? unit)
        {
            if (unit == null) return null;
            if (unit.IsPlayer()) return unit;

            if (unit.boardPieceId == BoardPieceId.WarlockMinion || unit.boardPieceId == BoardPieceId.SellswordArbalestierActive)
            {
                var pieceAI = unit.pieceAI;
                if (pieceAI == null) return null;
                var gameContext = Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;
                return pieceAI.memory.TryGetAssociatedPiece(gameContext.pieceAndTurnController, out var owner) ? owner : null;
            }

            BoardPieceId heroId;
            switch (unit.boardPieceId)
            {
                case BoardPieceId.Verochka:
                    if (unit.HasEffectState(EffectStateType.ConfusedPermanentVisualOnly)) return null;
                    heroId = BoardPieceId.HeroHunter;
                    break;
                case BoardPieceId.Tornado:        heroId = BoardPieceId.HeroBard; break;
                case BoardPieceId.GrapplingTotem: heroId = BoardPieceId.HeroBarbarian; break;
                case BoardPieceId.SwordOfAvalon:  heroId = BoardPieceId.HeroRogue; break;
                case BoardPieceId.SmiteWard:      heroId = BoardPieceId.HeroGuardian; break;
                case BoardPieceId.IceElemental:
                case BoardPieceId.FireElemental:
                    if (!unit.HasEffectState(EffectStateType.ConfusedPermanentVisualOnly)) return null;
                    heroId = BoardPieceId.HeroSorcerer;
                    break;
                default: return null;
            }

            foreach (var p in _playerPieces)
                if (p.boardPieceId == heroId) return p;
            return null;
        }

        private static void RearrangeTurnOrder_Postfix(TurnQueue turnQueue)
        {
            if (!Active) return;
            _playerPieces = turnQueue.GetPlayerPieces();
        }

        private static void GenerateAttackDamage_Postfix(Piece source, Piece mainTarget, Dice.Outcome diceResult, Piece[] targets)
        {
            try
            {
                if (!Active || source == null) return;
                if (mainTarget != null && mainTarget.HasEffectState(EffectStateType.WizardDoppelganger)) return;

                if (source.IsPlayer())
                {
                    if (IsLamp(mainTarget)) { _lampSource = source; return; }
                    if (targets != null)
                        foreach (var t in targets)
                            if (IsLamp(t)) { _lampSource = source; return; }
                    _lampSource = null;
                }
                else if (_lampSource != null)
                {
                    source = _lampSource;
                }

                var hero = ResolveHero(source);
                if (hero == null || targets == null) return;

                var add = 0f;
                foreach (var t in targets)
                {
                    if (t == null || t.boardPieceId == BoardPieceId.GoldPile) continue;
                    if (t.HasEffectState(EffectStateType.WizardDoppelganger)) continue;

                    if (t == hero)
                    {
                        if (!hero.IsDowned() && diceResult != Dice.Outcome.None) add += P.HurtSelf;
                        continue;
                    }

                    if (t.IsDowned() || t.IsImmuneToDamage()) continue;

                    if (t.IsPlayer())
                    {
                        add += diceResult == Dice.Outcome.None ? P.BuffPlayer : P.HurtPlayer;
                        if (hero.HasEffectState(EffectStateType.Key)) add += P.Keyholder;
                    }
                    else if (IsBoss(t))
                    {
                        add += P.HurtBoss;
                    }
                    else if (!t.IsBot() && !t.IsProp())
                    {
                        add += P.HurtEnemy;
                        if (hero.HasEffectState(EffectStateType.Key)) add += P.Keyholder;
                    }
                }

                if (add > 0 && diceResult == Dice.Outcome.Crit) add += P.CritBonus;
                AddPoints(hero, add);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Error on a hit: {ex.Message}");
            }
        }

        private static void TrackUnitDefeated_Prefix(Piece defeatedUnit, Piece attackerUnit)
        {
            try
            {
                if (!Active || defeatedUnit == null || attackerUnit == null) return;
                if (defeatedUnit.HasEffectState(EffectStateType.WizardDoppelganger)) return;

                if (attackerUnit.IsPlayer())
                {
                    if (IsLamp(defeatedUnit)) { _lampSource = attackerUnit; return; }
                }
                else if (_lampSource != null)
                {
                    attackerUnit = _lampSource;
                }

                var hero = ResolveHero(attackerUnit);
                if (hero == null) return;

                float add;
                if (!defeatedUnit.IsPlayer())
                {
                    add = P.KillEnemy;
                    if (IsBoss(defeatedUnit))
                        add += P.BossPieces.TryGetValue(defeatedUnit.boardPieceId, out var value) ? value : P.KillBoss;
                    else
                        add += P.KillHealthDivisor > 0 ? (int)defeatedUnit.GetMaxHealth() / P.KillHealthDivisor : 0;
                }
                else add = defeatedUnit == hero ? P.KillSelf : P.KillPlayer;

                if (hero.HasEffectState(EffectStateType.Key)) add += P.Keyholder;
                AddPoints(hero, add);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Error on a kill: {ex.Message}");
            }
        }

        private static void OnInteraction_Prefix(int pieceId, GameContext gameContext, IntPoint2D targetTile)
        {
            try
            {
                if (!Active) return;
                var interactable = gameContext.pieceAndTurnController.GetInteractableAtPosition(targetTile);
                if (interactable == null) return;
                if (!gameContext.pieceAndTurnController.TryGetPiece(pieceId, out var piece) || !piece.IsPlayer()) return;

                float add;
                switch (interactable.type)
                {
                    case Interactable.Type.Chest:           add = P.LootChest; break;
                    case Interactable.Type.PotionStand:     add = P.LootStand; break;
                    case Interactable.Type.Door:            add = P.OpenDoor; break;
                    case Interactable.Type.AltarOfBlessing: add = P.UseFountain; break;

                    case Interactable.Type.LevelExit:
                        // Paid to the key holder; the whole party gets the floor bonus.
                        if (!piece.HasEffectState(EffectStateType.Key)) return;
                        add = piece.HasEffectState(EffectStateType.Locked)
                            ? piece.effectSink.GetEffectStateDurationTurnsLeft(EffectStateType.Locked)
                            : P.UnlockDoor;
                        AddPoints(piece, add + P.Keyholder);
                        foreach (var p in _playerPieces)
                            if (p != null && p.IsPlayer()) AddPoints(p, P.FloorClearBonus);
                        return;

                    default: return;
                }

                if (piece.HasEffectState(EffectStateType.Key)) add += P.Keyholder;
                AddPoints(piece, add);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Error on an interaction: {ex.Message}");
            }
        }

        private static void TrackRevive_Prefix(Piece revivedPiece, Piece sourcePiece)
        {
            if (!Active || sourcePiece == null || revivedPiece == sourcePiece) return;
            AddPoints(sourcePiece, P.RevivePlayer);
        }

        private static void PiecePickup_Prefix(GameContext gameContext, int pieceId)
        {
            try
            {
                if (!Active || !gameContext.pieceAndTurnController.TryGetPiece(pieceId, out var piece)) return;
                var hero = ResolveHero(piece);
                if (hero == null) return;
                AddPoints(hero, P.LootGold + (hero.HasEffectState(EffectStateType.Key) ? P.Keyholder : 0f));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[AscendedPointsHardcoded] Error on a pickup: {ex.Message}");
            }
        }
    }
}
