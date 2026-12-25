using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private readonly Queue<(long Sequence, long Tick, CardOwnershipOrZoneChangedEvent Change)> _cardMovements =
            new Queue<(long, long, CardOwnershipOrZoneChangedEvent)>();
        private long _movementSequence;
        private EventSubscription _movementSubscription;

        private readonly Queue<(CardInstanceId CardId, PlayerId OwnerId)> _pendingAutoHoards =
            new Queue<(CardInstanceId, PlayerId)>();
        private bool _processingAutoHoards;

        private void OnCardMovement(in CardOwnershipOrZoneChangedEvent change)
        {
            OnTradeCardMovement(change);
            _cardMovements.Enqueue((++_movementSequence, TimerTicks, change));
            if (_cardMovements.Count > 64) _cardMovements.Dequeue();
            if (change.NewZone == CardZone.InHand && change.NewOwnerId.HasValue && _deck != null &&
                _deck.TryGetCard(change.CardId, out var moved) &&
                moved.Definition.SpecialHandlerId == "hoard_draw_3_closed_announced")
            {
                _pendingAutoHoards.Enqueue((change.CardId, change.NewOwnerId.Value));
            }
        }

        private void ProcessAutoHoards()
        {
            if (_processingAutoHoards || _deck == null || _characters == null || _pendingAutoHoards.Count == 0)
                return;
            _processingAutoHoards = true;
            try
            {
                while (_pendingAutoHoards.Count > 0)
                {
                    var (cardId, ownerId) = _pendingAutoHoards.Dequeue();
                    if (!_deck.TryGetCard(cardId, out var card) || card.Zone != CardZone.InHand || card.OwnerId != ownerId)
                        continue;
                    if (_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    {
                        _deck.Draw(CardDeckType.Treasure, ownerId, 3);
                        ActionNotice = $"{SeatDisplayName(ownerId)} Zula! çekti — otomatik oynandı ve 3 kapalı Hazine kartı aldı!";
                    }
                }
            }
            finally
            {
                _processingAutoHoards = false;
            }
        }

        private IReadOnlyList<CardMovementState> CreateMovements(ClientViewState view)
        {
            var visible = view.Cards.ToDictionary(card => card.Id);
            var projected = new List<CardMovementState>();
            foreach (var movement in _cardMovements)
            {
                if (ElapsedTimerMilliseconds(movement.Tick) > 1000 ||
                    !_deck.TryGetCard(movement.Change.CardId, out var card)) continue;
                var change = movement.Change;
                bool hidden = change.NewZone == CardZone.InDeck ||
                    (change.NewZone == CardZone.InHand && change.NewOwnerId != view.Viewer);
                VisibleCard? face = !hidden && visible.TryGetValue(card.Id, out VisibleCard value) ? value : (VisibleCard?)null;
                projected.Add(new CardMovementState(movement.Sequence, card.DeckType, change.PreviousZone, change.NewZone,
                    change.PreviousOwnerId, change.NewOwnerId, face));
            }
            return projected;
        }
    }
}
