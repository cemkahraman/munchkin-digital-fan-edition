using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Only the two negotiating seats receive this snapshot. Unoffered private cards are absent.</summary>
    public sealed class TradeSessionState
    {
        public TradeSessionState(int id, int revision, PlayerId from, PlayerId to,
            IEnumerable<VisibleCard> fromCards, IEnumerable<VisibleCard> toCards,
            bool fromConfirmed, bool toConfirmed, string notice = "")
        {
            Id = id; Revision = revision; From = from; To = to;
            FromCards = Array.AsReadOnly((fromCards ?? Array.Empty<VisibleCard>()).ToArray());
            ToCards = Array.AsReadOnly((toCards ?? Array.Empty<VisibleCard>()).ToArray());
            FromConfirmed = fromConfirmed; ToConfirmed = toConfirmed; Notice = notice ?? "";
        }
        public int Id { get; }
        public int Revision { get; }
        public PlayerId From { get; }
        public PlayerId To { get; }
        public IReadOnlyList<VisibleCard> FromCards { get; }
        public IReadOnlyList<VisibleCard> ToCards { get; }
        public bool FromConfirmed { get; }
        public bool ToConfirmed { get; }
        public string Notice { get; }
    }

    public enum TradeDeliveryStatus : byte { Pending, Delivered, Failed }

    /// <summary>An agreed card is promised, never protected from subsequent theft or curses.</summary>
    public sealed class TradeDeliveryState
    {
        public TradeDeliveryState(long id, long agreementId, PlayerId from, PlayerId to, VisibleCard card,
            TradeDeliveryStatus status, int createdTurn, string notice = "")
        {
            Id = id; AgreementId = agreementId; From = from; To = to; Card = card;
            Status = status; CreatedTurn = createdTurn; Notice = notice ?? "";
        }
        public long Id { get; }
        public long AgreementId { get; }
        public PlayerId From { get; }
        public PlayerId To { get; }
        public VisibleCard Card { get; }
        public TradeDeliveryStatus Status { get; }
        public int CreatedTurn { get; }
        public string Notice { get; }
    }
}
