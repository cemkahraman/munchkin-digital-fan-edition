using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>Flow consequences the caller applies after permanently cancelling a card.</summary>
    public readonly struct ExileCancelResult
    {
        public ExileCancelResult(bool removesCombatMonster, int escapeWindowResetMs)
        {
            Applied = true;
            RemovesCombatMonster = removesCombatMonster;
            EscapeWindowResetMs = escapeWindowResetMs;
        }

        public bool Applied { get; }
        public bool RemovesCombatMonster { get; }
        public bool SuppressesLootTheRoom => RemovesCombatMonster;
        public TurnPhase? NextTurnPhase => RemovesCombatMonster ? TurnPhase.PostActionAndTradeGate : (TurnPhase?)null;
        public int EscapeWindowResetMs { get; }
    }

    /// <summary>Consumes a legal Annihilation card and sends its public target permanently to exile.</summary>
    public sealed class ExileCancelResolver
    {
        public const int DefaultEscapeWindowMs = 10000;
        private readonly CardDeckEngine _deck;
        private readonly CardPlayLegalityValidator _validator;
        private readonly int _escapeWindowMs;

        public ExileCancelResolver(CardDeckEngine deck, CardPlayLegalityValidator validator,
            int escapeWindowMs = DefaultEscapeWindowMs)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _validator = validator ?? throw new ArgumentNullException(nameof(validator));
            if (escapeWindowMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(escapeWindowMs));
            _escapeWindowMs = escapeWindowMs;
        }

        /// <summary>Returns the flow and timer changes for a legal exile, otherwise leaves the deck untouched.</summary>
        public ExileCancelResult TryResolve(CardInstanceId cancelId, CardInstanceId targetId, in CardPlayContext context)
        {
            if (cancelId == targetId ||
                !_deck.TryGetCard(cancelId, out CardInstance cancel) ||
                cancel.Definition.TimingWindow != CardTimingWindow.AnytimeExileCancel ||
                _validator.Validate(cancel, in context) != CardPlayRejection.None ||
                !_deck.TryGetCard(targetId, out CardInstance target) ||
                !CardZoneTransitionTable.Allows(target.Zone, CardZone.ExiledFromMatch))
                return default;

            bool combatMonster = target.Zone == CardZone.InCombat && target.Definition.Category == CardCategory.Monster;
            if (!_deck.TryMove(cancelId, CardZone.InDiscard, null) ||
                !_deck.TryMove(targetId, CardZone.ExiledFromMatch, null, CardZoneChangeReason.Exiled))
                return default;
            int resetMs = context.Window == CardPlayWindow.EscapeRollWindow ? _escapeWindowMs : 0;
            return new ExileCancelResult(combatMonster, resetMs);
        }
    }
}
