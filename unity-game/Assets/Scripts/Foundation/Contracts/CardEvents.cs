using System;

namespace Munchkin.Foundation.Contracts
{
    public readonly struct CardCurseStateChangedEvent
    {
        public CardCurseStateChangedEvent(CardInstanceId cardId, bool hasCursedThingy)
        {
            CardId = cardId;
            HasCursedThingy = hasCursedThingy;
        }
        public CardInstanceId CardId { get; }
        public bool HasCursedThingy { get; }
    }

    /// <summary>Identifies a player within the match.</summary>
    public readonly struct PlayerId : IEquatable<PlayerId>
    {
        /// <summary>Creates a player identifier from its match-local value.</summary>
        public PlayerId(int value) => Value = value;

        /// <summary>The match-local identifier.</summary>
        public int Value { get; }

        /// <inheritdoc />
        public bool Equals(PlayerId other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is PlayerId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>Compares two player identifiers.</summary>
        public static bool operator ==(PlayerId left, PlayerId right) => left.Equals(right);

        /// <summary>Compares two player identifiers for inequality.</summary>
        public static bool operator !=(PlayerId left, PlayerId right) => !left.Equals(right);
    }

    /// <summary>Identifies a physical card copy within the match.</summary>
    public readonly struct CardInstanceId : IEquatable<CardInstanceId>
    {
        /// <summary>Creates a card instance identifier from its match-local value.</summary>
        public CardInstanceId(int value) => Value = value;

        /// <summary>The match-local identifier.</summary>
        public int Value { get; }

        /// <inheritdoc />
        public bool Equals(CardInstanceId other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CardInstanceId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>Compares two card instance identifiers.</summary>
        public static bool operator ==(CardInstanceId left, CardInstanceId right) => left.Equals(right);

        /// <summary>Compares two card instance identifiers for inequality.</summary>
        public static bool operator !=(CardInstanceId left, CardInstanceId right) => !left.Equals(right);
    }

    /// <summary>Reports the before and after state of a card move or ownership transfer.</summary>
    public readonly struct CardOwnershipOrZoneChangedEvent
    {
        /// <summary>Creates a change event. A null owner indicates an unowned card.</summary>
        public CardOwnershipOrZoneChangedEvent(
            CardInstanceId cardId,
            PlayerId? previousOwnerId,
            PlayerId? newOwnerId,
            CardZone previousZone,
            CardZone newZone,
            CardZoneChangeReason reason)
        {
            CardId = cardId;
            PreviousOwnerId = previousOwnerId;
            NewOwnerId = newOwnerId;
            PreviousZone = previousZone;
            NewZone = newZone;
            Reason = reason;
        }

        /// <summary>The card that changed.</summary>
        public CardInstanceId CardId { get; }

        /// <summary>The owner before the change, if any.</summary>
        public PlayerId? PreviousOwnerId { get; }

        /// <summary>The owner after the change, if any.</summary>
        public PlayerId? NewOwnerId { get; }

        /// <summary>The zone before the change.</summary>
        public CardZone PreviousZone { get; }

        /// <summary>The zone after the change.</summary>
        public CardZone NewZone { get; }

        /// <summary>The cause of the change.</summary>
        public CardZoneChangeReason Reason { get; }
    }
}
