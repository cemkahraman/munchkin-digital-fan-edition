using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>A player's class and life state at resolution time.</summary>
    public readonly struct CardResolutionPlayer
    {
        public CardResolutionPlayer(PlayerId id, OrdinalStringSet classes, bool isDead = false)
        {
            Id = id;
            Classes = classes;
            IsDead = isDead;
        }

        public PlayerId Id { get; }
        public OrdinalStringSet Classes { get; }
        public bool IsDead { get; }
    }

    /// <summary>Validates and resolves accepted card plays in authoritative arrival order.</summary>
    public sealed class CardResolutionQueue
    {
        private readonly CardDeckEngine _deck;
        private readonly CardPlayLegalityValidator _validator;
        private readonly IDomainEventBus _events;
        private readonly Queue<PendingPlay> _pending = new Queue<PendingPlay>();
        private readonly Dictionary<CardInstanceId, CardInstanceId> _curseCancellations =
            new Dictionary<CardInstanceId, CardInstanceId>();
        private bool _resolving;

        public CardResolutionQueue(CardDeckEngine deck, CardPlayLegalityValidator validator, IDomainEventBus events)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        /// <summary>The number of card entries waiting to be processed.</summary>
        public int PendingCount => _pending.Count;

        /// <summary>Admits a play once its authoritative context and target have passed validation.</summary>
        public CardPlayRejection TryEnqueue(CardInstanceId cardId, in CardPlayContext context, CardInstanceId? targetId = null)
        {
            _deck.TryGetCard(cardId, out CardInstance card);
            CardPlayRejection rejection = _validator.Validate(card, in context);
            if (rejection != CardPlayRejection.None)
                return rejection;

            CardTimingWindow timing = card.Definition.TimingWindow;
            bool cancelsCurse = timing == CardTimingWindow.AnytimeCurseCancel;
            if (timing == CardTimingWindow.AnytimeExileCancel || card.Definition.Category == CardCategory.ItemEnhancer)
                return CardPlayRejection.InvalidTargetOrRestrictions;
            if (cancelsCurse && !CanCancelCurse(targetId))
                return CardPlayRejection.InvalidTargetOrRestrictions;

            var play = new PendingPlay(cardId, context.ActorId, targetId, card.Zone, context.Window);
            if (!_deck.TryMove(cardId, CardZone.Resolving, context.ActorId))
                return CardPlayRejection.UnplayableCard;
            _pending.Enqueue(play);
            if (cancelsCurse)
                _curseCancellations.Add(targetId.Value, cardId);
            return CardPlayRejection.None;
        }

        /// <summary>Processes waiting plays. An uncancelled effect is dispatched to the rule system that owns it.</summary>
        public void ResolveAll(IReadOnlyList<CardResolutionPlayer> players)
        {
            if (players == null)
                throw new ArgumentNullException(nameof(players));
            if (_resolving)
                return;

            _resolving = true;
            try
            {
                while (_pending.Count != 0)
                    Resolve(_pending.Dequeue(), players);
            }
            finally
            {
                _resolving = false;
            }
        }

        private bool CanCancelCurse(CardInstanceId? targetId)
        {
            return targetId.HasValue && !_curseCancellations.ContainsKey(targetId.Value) &&
                _deck.TryGetCard(targetId.Value, out CardInstance curse) &&
                curse.Zone == CardZone.Resolving && curse.Definition.Category == CardCategory.Curse;
        }

        private void Resolve(PendingPlay play, IReadOnlyList<CardResolutionPlayer> players)
        {
            if (_curseCancellations.TryGetValue(play.CardId, out CardInstanceId cancelId))
            {
                _curseCancellations.Remove(play.CardId);
                if (_deck.TryMove(cancelId, CardZone.InDiscard, null) &&
                    _deck.TryMove(play.CardId, CardZone.InDiscard, null))
                    return;
            }

            if (!_deck.TryGetCard(play.CardId, out CardInstance card) || card.Zone != CardZone.Resolving)
                return;

            CardDefinition definition = card.Definition;
            if (definition.TimingWindow == CardTimingWindow.AnytimeCurseCancel)
            {
                // The curse can belong to the single-card window rather than be queued here.
                if (play.TargetId.HasValue && CanCancelQueuedTarget(play.TargetId.Value))
                    _deck.TryMove(play.TargetId.Value, CardZone.InDiscard, null);
                _deck.TryMove(card.Id, CardZone.InDiscard, null);
                return;
            }

            CardZone destination = Destination(definition.Category, play);
            PlayerId? owner = destination == CardZone.InDiscard ? (PlayerId?)null : play.ActorId;
            if (_deck.TryMove(card.Id, destination, owner))
                DispatchEffect(play, definition, players);
        }

        private bool CanCancelQueuedTarget(CardInstanceId targetId)
        {
            _curseCancellations.Remove(targetId);
            return _deck.TryGetCard(targetId, out CardInstance target) &&
                target.Zone == CardZone.Resolving && target.Definition.Category == CardCategory.Curse;
        }

        private void DispatchEffect(PendingPlay play, CardDefinition definition, IReadOnlyList<CardResolutionPlayer> players)
        {
            _events.Publish(new CardEffectRequestedEvent(play.CardId, play.ActorId, definition, play.TargetId));
            if (definition.Category == CardCategory.GoUpLevel)
            {
                _events.Publish(new CardLevelIncreaseRequestedEvent(play.CardId, play.ActorId, false));
                return;
            }

            if (play.FromZone != CardZone.RevealedOnTable ||
                !string.Equals(definition.SpecialHandlerId, "divine_intervention", StringComparison.Ordinal))
                return;

            foreach (CardResolutionPlayer player in players)
            {
                if (player.Classes?.Contains("cleric") == true)
                    _events.Publish(new CardLevelIncreaseRequestedEvent(play.CardId, player.Id, true));
            }
        }

        private static CardZone Destination(CardCategory category, PendingPlay play)
        {
            if (category == CardCategory.Monster ||
                (category == CardCategory.Enhancer && play.Window == CardPlayWindow.ActiveCombatFifo))
                return CardZone.InCombat;
            if (category == CardCategory.Equipment || category == CardCategory.Class || category == CardCategory.Race)
                return play.FromZone == CardZone.InBackpack ? CardZone.InBackpack : CardZone.Equipped;
            return CardZone.InDiscard;
        }

        private readonly struct PendingPlay
        {
            public PendingPlay(CardInstanceId cardId, PlayerId actorId, CardInstanceId? targetId, CardZone fromZone, CardPlayWindow window)
            {
                CardId = cardId;
                ActorId = actorId;
                TargetId = targetId;
                FromZone = fromZone;
                Window = window;
            }

            public CardInstanceId CardId { get; }
            public PlayerId ActorId { get; }
            public CardInstanceId? TargetId { get; }
            public CardZone FromZone { get; }
            public CardPlayWindow Window { get; }
        }
    }
}
