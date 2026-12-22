using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Retains cause-aware returns until the previous owner's next turn begins.</summary>
    public sealed class BoomerangReturnTracker : IDisposable
    {
        private readonly CardDeckEngine _deck;
        private readonly ITurnStateMachine _turn;
        private readonly Dictionary<CardInstanceId, SavedLink> _pending = new Dictionary<CardInstanceId, SavedLink>();
        private readonly EventSubscription _moves;
        private readonly EventSubscription _phases;
        private readonly IDisposable _moveGuard;
        private bool _returning;

        public BoomerangReturnTracker(CardDeckEngine deck, IDomainEventBus events, ITurnStateMachine turn)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            if (events == null)
                throw new ArgumentNullException(nameof(events));
            _moves = events.Subscribe<CardOwnershipOrZoneChangedEvent>(OnCardChanged);
            _phases = events.Subscribe<TurnPhaseChangedEvent>(OnPhaseChanged);
            _moveGuard = deck.RegisterMoveGuard((id, zone, owner, reason) =>
                zone != CardZone.InDeck || !_pending.ContainsKey(id));
        }

        public IReadOnlyList<SavedLink> Capture() => Array.AsReadOnly(_pending.Values.OrderBy(link => link.Source).ToArray());

        public void CancelForDeath(PlayerId player)
        {
            foreach (var pair in _pending.Where(pair => pair.Value.Owner == player.Value).ToArray())
                _pending.Remove(pair.Key);
        }

        public void ValidateRestore(IEnumerable<SavedLink> pending)
        {
            var links = pending.ToArray();
            if (links.Select(link => link.Source).Distinct().Count() != links.Length || links.Any(link =>
                link.Kind != "boomerang_return" || !link.Target.HasValue || link.Target.Value < 1 ||
                link.Target.Value > _turn.TurnNumber ||
                !_deck.TryGetCard(new CardInstanceId(link.Source), out CardInstance card) ||
                card.Definition.SpecialHandlerId != "boomdagger_cause_aware_return" ||
                card.Zone is CardZone.InDeck or CardZone.ExiledFromMatch))
                throw new ArgumentException("Invalid pending Boomerang return.");
        }

        public void Restore(IEnumerable<SavedLink> pending)
        {
            var links = pending.ToArray();
            ValidateRestore(links);
            _pending.Clear();
            foreach (SavedLink link in links)
                _pending.Add(new CardInstanceId(link.Source), link);
        }

        private void OnCardChanged(in CardOwnershipOrZoneChangedEvent change)
        {
            if (_returning || !_deck.TryGetCard(change.CardId, out CardInstance card) ||
                card.Definition.SpecialHandlerId != "boomdagger_cause_aware_return")
                return;
            if (change.NewZone == CardZone.ExiledFromMatch || change.Reason is CardZoneChangeReason.TradeDelivery or
                CardZoneChangeReason.Charity or CardZoneChangeReason.DeathLooting or CardZoneChangeReason.NoCorpseLootingDeath or
                CardZoneChangeReason.BadStuff)
            {
                _pending.Remove(change.CardId);
                return;
            }
            bool lost = change.PreviousOwnerId.HasValue &&
                (change.PreviousOwnerId != change.NewOwnerId || change.NewZone == CardZone.InDiscard);
            if (lost && change.Reason is CardZoneChangeReason.Stolen or CardZoneChangeReason.Curse or CardZoneChangeReason.Sold &&
                !_pending.ContainsKey(change.CardId))
                _pending.Add(change.CardId, new SavedLink("boomerang_return", change.CardId.Value,
                    _turn.TurnNumber, change.PreviousOwnerId.Value.Value));
        }

        private void OnPhaseChanged(in TurnPhaseChangedEvent phase)
        {
            if (phase.Phase != TurnPhase.StartOfTurnPrep)
                return;
            PlayerId activePlayer = phase.ActivePlayer;
            int turnNumber = phase.TurnNumber;
            foreach (var pair in _pending.Where(pair => pair.Value.Owner == activePlayer.Value &&
                pair.Value.Target.Value < turnNumber).ToArray())
            {
                if (!_deck.TryGetCard(pair.Key, out CardInstance card))
                    continue;
                _returning = true;
                try
                {
                    if ((card.OwnerId == phase.ActivePlayer && card.Zone == CardZone.InHand) ||
                        _deck.TryMove(pair.Key, CardZone.InHand, phase.ActivePlayer, CardZoneChangeReason.Stolen))
                        _pending.Remove(pair.Key);
                }
                finally
                {
                    _returning = false;
                }
            }
        }

        public void Dispose()
        {
            _moves.Dispose();
            _phases.Dispose();
            _moveGuard.Dispose();
        }
    }
}
