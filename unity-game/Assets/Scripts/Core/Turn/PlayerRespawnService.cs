using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    /// <summary>Tracks death independently of durable character level, race and class.</summary>
    public sealed class PlayerRespawnService
    {
        private const int CardsPerDeckOnRespawn = 4;
        private readonly CardDeckEngine _deck;
        private readonly Dictionary<PlayerId, int> _deathTurns = new Dictionary<PlayerId, int>();

        public PlayerRespawnService(CardDeckEngine deck) =>
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));

        public bool IsDead(PlayerId player) => _deathTurns.ContainsKey(player);

        public int GetDeathTurn(PlayerId player) => _deathTurns.TryGetValue(player, out int turn) ? turn : 0;

        public void RestoreDeath(PlayerId player, int deathTurn)
        {
            if (deathTurn < 1)
                throw new ArgumentOutOfRangeException(nameof(deathTurn));
            _deathTurns.Add(player, deathTurn);
        }

        internal bool TryRecordDeath(PlayerId player, int turnNumber) => _deathTurns.TryAdd(player, turnNumber);

        /// <summary>Revives a dead seat once at the start of one of its later turns.</summary>
        public bool TryRespawn(PlayerId activePlayer, TurnPhase phase, int turnNumber)
        {
            if (phase != TurnPhase.StartOfTurnPrep ||
                !_deathTurns.TryGetValue(activePlayer, out int deathTurn) || turnNumber <= deathTurn)
                return false;

            _deathTurns.Remove(activePlayer);
            _deck.Draw(CardDeckType.Door, activePlayer, CardsPerDeckOnRespawn);
            _deck.Draw(CardDeckType.Treasure, activePlayer, CardsPerDeckOnRespawn);
            return true;
        }
    }
}
