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

        private void OnCardMovement(in CardOwnershipOrZoneChangedEvent change)
        {
            OnTradeCardMovement(change);
            _cardMovements.Enqueue((++_movementSequence, TimerTicks, change));
            if (_cardMovements.Count > 64) _cardMovements.Dequeue();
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
