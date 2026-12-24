using System;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private sealed class OpenTreasureBatch
        {
            internal PlayerId Recipient;
            internal int Remaining;
        }
        private readonly Queue<OpenTreasureBatch> _openTreasureDraws = new Queue<OpenTreasureBatch>();
        private readonly Queue<CardInstanceId> _resurrectableTreasures = new Queue<CardInstanceId>();
        private readonly List<string> _openTreasurePublicLog = new List<string>();
        private int _openTreasureRevision;
        private bool _finishAfterOpenTreasure, _treasureOwnsClockPause, _treasureOwnsReactionPause;

        public bool IsTreasureDrawPending => _openTreasureDraws.Count > 0;
        private PlayerId? OpenTreasureActor => IsTreasureDrawPending ? _openTreasureDraws.Peek().Recipient : (PlayerId?)null;

        private CardInstance ResurrectionTreasure()
        {
            while (_resurrectableTreasures.Count > 0)
            {
                var id = _resurrectableTreasures.Peek();
                if (_deck.TryGetCard(id, out var card) && card.Zone == CardZone.InDiscard && card.DeckType == CardDeckType.Treasure)
                    return card;
                _resurrectableTreasures.Dequeue();
            }
            return null;
        }

        private bool CanResurrectTreasure(PlayerId actor) =>
            _characters.TryGetValue(actor, out var character) && character.IsCleric &&
            !IsAwaitingRespawn(actor) && ResurrectionTreasure() != null &&
            _deck.Cards.Any(card => card.OwnerId == actor && card.Zone == CardZone.InHand);

        internal PendingTreasureDrawState CreatePendingTreasureDrawState()
        {
            if (!IsTreasureDrawPending) return null;
            var batch = _openTreasureDraws.Peek();
            var card = ResurrectionTreasure();
            return new PendingTreasureDrawState(batch.Recipient, batch.Remaining, CanResurrectTreasure(batch.Recipient),
                _openTreasureRevision, card == null ? (VisibleCard?)null :
                    new VisibleCard(card.Id, card.Definition.CardId, null, CardZone.InDiscard, CardDeckType.Treasure));
        }

        private bool QueueOpenTreasureRewards(PlayerId owner, int ownerCount, PlayerId? helper, int helperCount,
            bool finishCombat = true)
        {
            if (IsTreasureDrawPending) throw new InvalidOperationException("A public reward draw is already pending.");
            if (ownerCount < 0 || helperCount < 0 || !_characters.ContainsKey(owner) ||
                (helperCount > 0 && (!helper.HasValue || !_characters.ContainsKey(helper.Value))))
                throw new ArgumentException("Invalid public treasure allocation.");
            _finishAfterOpenTreasure = finishCombat;
            _openTreasurePublicLog.Clear();
            _resurrectableTreasures.Clear();
            // Freeze the original discard order: cards paid for this draw cannot be resurrected back in the same reward batch.
            foreach (var card in _deck.ReadDiscard(CardDeckType.Treasure)) _resurrectableTreasures.Enqueue(card.Id);
            if (ownerCount > 0) _openTreasureDraws.Enqueue(new OpenTreasureBatch { Recipient = owner, Remaining = ownerCount });
            if (helperCount > 0) _openTreasureDraws.Enqueue(new OpenTreasureBatch { Recipient = helper.Value, Remaining = helperCount });
            _openTreasureRevision = checked(_openTreasureRevision + 1);
            AdvanceOpenTreasureDraws();
            if (IsTreasureDrawPending)
            {
                if (!_combatClockPaused)
                {
                    _combatElapsedBeforePause += ElapsedTimerMilliseconds(_combatClockStart);
                    _combatClockPaused = _treasureOwnsClockPause = true;
                }
                if (_reactions != null && !_reactions.IsPaused)
                {
                    _reactions.Pause();
                    _treasureOwnsReactionPause = true;
                }
            }
            return IsTreasureDrawPending;
        }

        public bool TryResolveTreasureDraw(PlayerId actor, CardInstanceId handDiscard = default, int revision = 0)
        {
            if (!IsTreasureDrawPending || IsReconnectPaused || !CanControlSeat(actor) ||
                _openTreasureDraws.Peek().Recipient != actor || revision != _openTreasureRevision)
                return false;
            if (handDiscard.Value != 0)
            {
                var resurrected = ResurrectionTreasure();
                if (!CanResurrectTreasure(actor) || resurrected == null ||
                    !_deck.TryGetCard(handDiscard, out var payment) || payment.OwnerId != actor || payment.Zone != CardZone.InHand)
                    return false;
                if (!_deck.TryMoveBatch(new[] {
                    new CardZoneMove(payment.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard),
                    new CardZoneMove(resurrected.Id, CardZone.InHand, actor)
                })) return false;
                _resurrectableTreasures.Dequeue();
                _openTreasurePublicLog.Add(SeatDisplayName(actor) + ": " + resurrected.Definition.TitleTr + " (Diriliş)");
            }
            else DrawNormalOpenTreasure(actor);
            CompleteOneOpenTreasure();
            RecordAcceptedAction(actor, true);
            AdvanceOpenTreasureDraws();
            return true;
        }

        private void DrawNormalOpenTreasure(PlayerId actor)
        {
            var drawn = _deck.Draw(CardDeckType.Treasure, actor, 1);
            _openTreasurePublicLog.Add(SeatDisplayName(actor) + ": " +
                (drawn.Count > 0 ? drawn[0].Definition.TitleTr : "Hazine destesi boş"));
        }

        private void CompleteOneOpenTreasure()
        {
            if (--_openTreasureDraws.Peek().Remaining == 0) _openTreasureDraws.Dequeue();
            _openTreasureRevision = checked(_openTreasureRevision + 1);
            ActionNotice = "Açık Hazine · " + string.Join(" · ", _openTreasurePublicLog.TakeLast(8));
        }

        private bool AdvanceOpenTreasureDraws(bool forceNormal = false)
        {
            if (IsReconnectPaused) return false;
            bool changed = false;
            while (IsTreasureDrawPending)
            {
                var actor = _openTreasureDraws.Peek().Recipient;
                if (!forceNormal && CanResurrectTreasure(actor)) break;
                DrawNormalOpenTreasure(actor);
                CompleteOneOpenTreasure();
                changed = true;
            }
            if (!IsTreasureDrawPending)
            {
                _resurrectableTreasures.Clear();
                if (_treasureOwnsClockPause)
                {
                    _treasureOwnsClockPause = false;
                    _combatClockPaused = false;
                    _combatClockStart = TimerTicks;
                }
                if (_treasureOwnsReactionPause)
                {
                    _treasureOwnsReactionPause = false;
                    if (!IsReconnectPaused) _reactions?.Resume(restartWindow: false);
                }
                if (_finishAfterOpenTreasure)
                {
                    _finishAfterOpenTreasure = false;
                    changed |= _turn.TryFinishCombat();
                }
            }
            return changed;
        }
    }
}
