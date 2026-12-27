using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    public readonly struct CharitySeat
    {
        public CharitySeat(PlayerId player, int level, bool isDead = false)
        {
            Player = player;
            Level = level;
            IsDead = isDead;
        }

        public PlayerId Player { get; }
        public int Level { get; }
        public bool IsDead { get; }
    }

    /// <summary>A proposed transfer. A null recipient requests a voluntary discard.</summary>
    public readonly struct CharityDistribution
    {
        public CharityDistribution(CardInstanceId card, PlayerId? recipient)
        {
            Card = card;
            Recipient = recipient;
        }

        public CardInstanceId Card { get; }
        public PlayerId? Recipient { get; }
    }

    /// <summary>Validates and applies the complete excess-card distribution as one transaction.</summary>
    public static class CharityPhaseResolver
    {
        public const int StandardHandLimit = 5;
        public const int DwarfHandLimit = 6;

        /// <summary>Counts only cards physically in this player's hand.</summary>
        public static int CountExcess(IReadOnlyList<CardInstance> cards, PlayerId player, bool isDwarf)
        {
            int handCount = 0;
            foreach (CardInstance card in cards)
            {
                if (card.Zone == CardZone.InHand && card.OwnerId == player)
                    handCount++;
            }
            return Math.Max(0, handCount - (isDwarf ? DwarfHandLimit : StandardHandLimit));
        }

        /// <summary>Sales and equipment placement are only available in free arrangement phases.</summary>
        public static bool AllowsSaleOrBackpackPlacement(TurnPhase phase) =>
            phase is TurnPhase.StartOfTurnPrep or TurnPhase.PostActionAndTradeGate;

        /// <summary>Verifies every recipient and mutation before committing any card changes.</summary>
        public static bool TryDistribute(ICardDeckEngine deck, ITurnStateMachine turn, PlayerId requester,
            bool isDwarf, IReadOnlyList<CharitySeat> seats, IReadOnlyList<CharityDistribution> distribution)
        {
            if ((turn.Phase is not (TurnPhase.Charity or TurnPhase.PostActionAndTradeGate)) || turn.ActivePlayer != requester || seats == null || distribution == null)
                return false;
            int excess = CountExcess(deck.Cards, requester, isDwarf);
            if (excess == 0 || distribution.Count != excess)
                return false;

            var eligible = FindEligibleRecipients(seats, requester, out bool mayDiscard);
            var moves = new CardZoneMove[excess];
            for (int i = 0; i < moves.Length; i++)
            {
                CharityDistribution entry = distribution[i];
                if (!deck.TryGetCard(entry.Card, out CardInstance card) ||
                    card.Zone != CardZone.InHand || card.OwnerId != requester)
                    return false;
                if (entry.Recipient.HasValue ? !eligible.Contains(entry.Recipient.Value) : !mayDiscard)
                    return false;

                CardZone destination = entry.Recipient.HasValue ? CardZone.InHand : CardZone.InDiscard;
                moves[i] = new CardZoneMove(entry.Card, destination, entry.Recipient, CardZoneChangeReason.Charity);
            }

            return deck.TryMoveBatch(moves);
        }

        private static HashSet<PlayerId> FindEligibleRecipients(IReadOnlyList<CharitySeat> seats, PlayerId donor,
            out bool mayDiscard)
        {
            int minimum = int.MaxValue;
            int donorLevel = int.MaxValue;
            var recipients = new HashSet<PlayerId>();
            foreach (CharitySeat seat in seats)
            {
                if (seat.IsDead)
                    continue;
                if (seat.Player == donor)
                    donorLevel = seat.Level;
                if (seat.Level < minimum)
                {
                    minimum = seat.Level;
                    recipients.Clear();
                }
                if (seat.Level == minimum && seat.Player != donor)
                    recipients.Add(seat.Player);
            }

            bool donorPresent = donorLevel != int.MaxValue;
            mayDiscard = donorPresent && donorLevel == minimum;
            if (!donorPresent)
                recipients.Clear();
            return recipients;
        }
    }
}
