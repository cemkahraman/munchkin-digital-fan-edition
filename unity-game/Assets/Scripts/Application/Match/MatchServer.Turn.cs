using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private readonly WinConditionEvaluator _winEvaluator = new WinConditionEvaluator();
        private Dictionary<PlayerId, CharacterState> _characters;
        private TurnStateMachine _turn;
        private CardResolutionQueue _cardResolution;
        private CardInstanceId? _revealedDoor;
        private bool _advancingTurn;
        private bool _combatStartedFromKickDoor;

        /// <summary>The authoritative turn phase once the match has started.</summary>
        public TurnPhase? CurrentTurnPhase => _turn?.Phase;

        /// <summary>The authoritative active player once the match has started.</summary>
        public PlayerId? ActiveTurnPlayer => _turn?.ActivePlayer;

        /// <summary>Returns the public level of an active match participant.</summary>
        public int? GetPlayerLevel(PlayerId player) =>
            _characters != null && _characters.TryGetValue(player, out CharacterState character)
                ? character.Level
                : (int?)null;

        /// <summary>Starts the active player's Door action.</summary>
        public bool TryKickOpenTheDoor(PlayerId requester)
        {
            if (_turn?.Phase == TurnPhase.StartOfTurnPrep && _turn.ActivePlayer == requester && CanControlSeat(requester))
                ProcessTradeDeliveries(requester);
            if (_turn == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                !_turn.TryKickOpenTheDoor(requester, out CardInstance revealed))
                return false;

            _revealedDoor = _turn.Phase == TurnPhase.KickOpenTheDoor ? revealed?.Id : null;
            if (_turn.Phase == TurnPhase.CombatSubflow)
                _combatStartedFromKickDoor = true;
            else
                ClearStaleCombat();
            _reconnect.RecordAction(requester);
            return true;
        }

        /// <summary>Resolves the revealed Door after the opportunity to cancel its effect.</summary>
        public bool TryResolveRevealedDoor(PlayerId requester, CardInstanceId chosenTarget = default)
        {
            if (_turn?.Phase != TurnPhase.KickOpenTheDoor || !CanControlSeat(requester) || _turn.ActivePlayer != requester ||
                !_revealedDoor.HasValue || !_deck.TryGetCard(_revealedDoor.Value, out CardInstance card))
                return false;

            if (card.Zone == CardZone.ExiledFromMatch)
                return RecordAcceptedAction(requester, _turn.TryFinishDoorResolution());
            if (card.Zone != CardZone.RevealedOnTable)
                return false;

            if (card.Definition.SpecialHandlerId == "divine_intervention")
            {
                if (!_deck.TryMove(card.Id, CardZone.InDiscard, null))
                    return false;
                var seats = _characters.Values.Select(ToVictorySeat).ToArray();
                VictoryResult victory = _winEvaluator.ApplyDivineIntervention(seats);
                foreach (VictorySeat seat in seats)
                    _characters[seat.Player].SetResolvedLevel(seat.Level);
                if (_turn.TryDeclareVictory(victory))
                    return RecordAcceptedAction(requester, true);
            }
            else if (!TryResolveOtherDoor(card, requester, chosenTarget))
            {
                return false;
            }

            _revealedDoor = null;
            return RecordAcceptedAction(requester, _turn.TryFinishDoorResolution());
        }

        private bool TryResolveOtherDoor(CardInstance card, PlayerId requester, CardInstanceId chosenTarget = default)
        {
            if (card.Definition.Category == CardCategory.Curse)
            {
                if (!ValidateChosenCurseTarget(card.Definition, requester, ref chosenTarget))
                    return false;
                if (TryApplyCurseEffect(card, requester, requester, out string curseNotice, chosenTarget) &&
                    _deck.TryMove(card.Id, CardZone.InDiscard, null))
                {
                    ActionNotice = curseNotice;
                    return true;
                }
                ActionNotice = card.Definition.TitleTr + " etkisi bu pakette desteklenmiyor. Kart çözülmedi.";
                return false;
            }
            if (card.Definition.SpecialHandlerId == "hoard_draw_3_closed_announced")
            {
                if (_deck.TryMove(card.Id, CardZone.InDiscard, null))
                {
                    _deck.Draw(CardDeckType.Treasure, requester, 3);
                    ActionNotice = $"{SeatDisplayName(requester)} Zula! açtı ve 3 kapalı Hazine kartı çekti!";
                    return true;
                }
                return false;
            }
            if (card.Definition.TimingWindow is not (CardTimingWindow.ImmediateOnDraw or CardTimingWindow.ImmediateOnDrawOrOwnTurn))
            {
                if (_deck.TryMove(card.Id, CardZone.InHand, requester))
                {
                    ActionNotice = $"{card.Definition.TitleTr} eline alındı.";
                    return true;
                }
                return false;
            }

            ActionNotice = card.Definition.TitleTr + " etkisi bu pakette desteklenmiyor. Kart çözülmedi.";
            return false;
        }

        /// <summary>Starts optional combat using the active player's own monster card.</summary>
        public bool TryLookForTrouble(PlayerId requester, CardInstanceId monster)
        {
            bool ok = _turn != null && CanControlSeat(requester) &&
                !IsAwaitingRespawn(requester) && _turn.TryLookForTrouble(requester, monster);
            if (ok) _combatStartedFromKickDoor = false;
            return RecordAcceptedAction(requester, ok);
        }

        /// <summary>Draws a face-down Door when the optional loot branch is legal.</summary>
        public bool TryLootTheRoom(PlayerId requester)
        {
            bool ok = _turn != null && CanControlSeat(requester) &&
                !IsAwaitingRespawn(requester) && _turn.TryLootTheRoom(requester);
            if (ok) ClearStaleCombat();
            return RecordAcceptedAction(requester, ok);
        }

        /// <summary>Cleric Resurrection: discard 1 hand card to draw/open the top Door discard card.</summary>
        public bool TryClericResurrect(PlayerId requester, CardInstanceId handDiscardId)
        {
            if (_turn == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                _turn.ActivePlayer != requester ||
                _turn.Phase != TurnPhase.StartOfTurnPrep ||
                !_characters.TryGetValue(requester, out CharacterState ch) || !ch.IsCleric)
                return RecordAcceptedAction(requester, false);

            if (!_deck.TryGetCard(handDiscardId, out CardInstance handCard) ||
                handCard.OwnerId != requester || handCard.Zone != CardZone.InHand)
                return RecordAcceptedAction(requester, false);

            var doorDiscard = _deck.ReadDiscard(CardDeckType.Door);
            if (doorDiscard.Count == 0)
                return RecordAcceptedAction(requester, false);

            CardInstance topDoor = doorDiscard[0];
            if (!_deck.TryMove(handCard.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                return RecordAcceptedAction(requester, false);

            if (!_turn.TryKickOpenTheDoorFromDiscard(requester, topDoor))
                return RecordAcceptedAction(requester, false);
            if (topDoor.Definition.Category == CardCategory.Monster)
            {
                _combatStartedFromKickDoor = true;
                _revealedDoor = null;
                BeginSingleCombat();
            }
            else
            {
                ClearStaleCombat();
                _revealedDoor = topDoor.Id;
            }
            ActionNotice = $"{SeatDisplayName(requester)} Keşiş Diriliş ile {handCard.Definition.TitleTr} attı ve ıskartadan {topDoor.Definition.TitleTr} açtı!";
            return RecordAcceptedAction(requester, true);
        }

        /// <summary>Consults live trade obligations before entering Charity.</summary>
        public bool TryEndTurn(PlayerId requester)
        {
            bool ok = _turn?.Phase == TurnPhase.PostActionAndTradeGate && CanControlSeat(requester) && _turn.ActivePlayer == requester &&
                !IsAwaitingRespawn(requester) &&
                _turn.TryBeginCharity(requester, _tradeObligations?.GetPendingDeliveryCount(requester) ?? 0,
                    _characters[requester].IsDwarf);
            if (ok) _pendingTrade = null;
            return RecordAcceptedAction(requester, ok);
        }

        /// <summary>Returns the requesting seat's own reserved cards for the private lock indicator.</summary>
        public IReadOnlyList<CardInstanceId> GetReservedTradeCards(PlayerId requester)
        {
            if (_deck == null || _tradeObligations == null || !IsHuman(requester))
                return Array.Empty<CardInstanceId>();

            return Array.AsReadOnly(_deck.Cards.Where(card => card.OwnerId == requester &&
                _tradeObligations.IsCardSoftLocked(card.Id)).Select(card => card.Id).ToArray());
        }

        /// <summary>Validates and applies the active seat's complete Charity distribution.</summary>
        public bool TryDistributeCharity(PlayerId requester, IReadOnlyList<CharityDistribution> distribution)
        {
            if (_turn == null || _turn.Phase is not (TurnPhase.Charity or TurnPhase.PostActionAndTradeGate) ||
                !CanControlSeat(requester) || _turn.ActivePlayer != requester ||
                distribution == null || (_tradeObligations != null && distribution.Any(entry =>
                    _tradeObligations.IsCardSoftLocked(entry.Card))))
                return false;

            bool isDwarf = _characters[requester].IsDwarf;
            var seats = _characters.Values.Select(character =>
                new CharitySeat(character.Id, character.Level, IsAwaitingRespawn(character.Id))).ToArray();
            if (_turn.Phase == TurnPhase.PostActionAndTradeGate)
            {
                bool distributed = CharityPhaseResolver.TryDistribute(_deck, _turn, requester, isDwarf, seats, distribution);
                if (distributed)
                    ActionNotice = $"{SeatDisplayName(requester)} elindeki fazla kartları bağışladı; artık takas yapabilir veya turunu bitirebilir.";
                return RecordAcceptedAction(requester, distributed);
            }
            return RecordAcceptedAction(requester,
                CharityPhaseResolver.TryDistribute(_deck, _turn, requester, isDwarf, seats, distribution) &&
                _turn.TryFinishCharity(requester, isDwarf));
        }

        /// <summary>Completes the turn after server-side end-of-turn work has run.</summary>
        public bool TryAdvanceTurn()
        {
            if (_advancingTurn || _turn?.Phase != TurnPhase.TurnEndAutosave || IsReconnectPaused ||
                IsTreasureDrawPending || IsOrcCursePending ||
                (_escapeActive && EscapeRemainingMilliseconds != 0) || _reactions != null)
                return false;
            _advancingTurn = true;
            try
            {
                if (_saveCodec != null)
                    _endingSnapshot = CaptureCompletedTurn();
                _turnEnd.TryComplete(false, false, false);
                return _turn.TryAdvanceTurn();
            }
            finally
            {
                _endingSnapshot = null;
                _advancingTurn = false;
            }
        }

        private void ClearStaleCombat()
        {
            _combat = null;
            _combatHelper = null;
            _combatHelperTreasureShare = 0;
        }

        /// <summary>Applies an already resolved combat victory and announces the final result once.</summary>
        public VictoryResult ResolveCombatVictory(int ownerLevels, PlayerId? elfHelper = null,
            int helperLevels = 0, bool forcedElf = false)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || IsCombatChoicePending || _reactions != null ||
                _escapeActive || ownerLevels < 1 || helperLevels < 0 ||
                _combat?.Stage is CombatStage.Won or CombatStage.Escaped or CombatStage.BadStuff)
                return default;

            CharacterState owner = _characters[_turn.ActivePlayer];
            CharacterState helper = null;
            if (elfHelper.HasValue && (!_characters.TryGetValue(elfHelper.Value, out helper) ||
                ReferenceEquals(owner, helper) || !helper.IsElf))
                return default;
            if (forcedElf && helper == null)
                return default;

            LevelChangeSource ownerSource = forcedElf ? LevelChangeSource.Ordinary : LevelChangeSource.MonsterKill;
            LevelChangeSource helperSource = forcedElf ? LevelChangeSource.ForcedElfVictory : LevelChangeSource.MonsterKill;
            owner.SetResolvedLevel(LevelResolver.Resolve(owner.Level, ownerLevels, ownerSource));
            AwardSingleCombatTreasures();
            if (helper != null)
                helper.SetResolvedLevel(LevelResolver.Resolve(helper.Level, helperLevels, helperSource));
            VictoryResult result = _winEvaluator.Evaluate(_characters.Values.Select(ToVictorySeat).ToArray(), helperSource);
            if (!_turn.TryDeclareVictory(result))
            {
                if (IsTreasureDrawPending || _pendingExtraSplit != null) _finishAfterOpenTreasure = true;
                else _turn.TryFinishCombat();
            }
            else
            {
                _finishAfterOpenTreasure = false;
                AdvanceOpenTreasureDraws(forceNormal: true);
            }
            return result;
        }

        private static VictorySeat ToVictorySeat(CharacterState character) =>
            new VictorySeat(character.Id, character.Level, character.IsCleric);
    }
}
