using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Frozen completed-turn data. Collections and their elements are immutable.</summary>
    public sealed class MatchSnapshot
    {
        public MatchSnapshot(Guid matchId, ulong matchSeed, int completedTurn, int activeSeat,
            string catalogHash, IEnumerable<string> enabledExpansions, bool allowHelperBailoutEscape,
            IEnumerable<SavedSeat> seats, IEnumerable<SavedCard> cards, IEnumerable<SavedDeck> decks,
            IEnumerable<SavedLink> links, ulong reactionRngState, ulong deathRngState,
            IEnumerable<SavedSection> sections)
        {
            if (matchId == Guid.Empty || matchSeed == 0 || completedTurn < 1 || completedTurn == int.MaxValue)
                throw new ArgumentException("Invalid match identity or completed turn.");
            MatchId = matchId;
            MatchSeed = matchSeed;
            CompletedTurn = completedTurn;
            ActiveSeat = activeSeat;
            CatalogHash = catalogHash ?? throw new ArgumentNullException(nameof(catalogHash));
            EnabledExpansions = Array.AsReadOnly(enabledExpansions.ToArray());
            AllowHelperBailoutEscape = allowHelperBailoutEscape;
            Seats = Array.AsReadOnly(seats.ToArray());
            Cards = Array.AsReadOnly(cards.ToArray());
            Decks = Array.AsReadOnly(decks.ToArray());
            Links = Array.AsReadOnly(links.ToArray());
            ReactionRngState = reactionRngState;
            DeathRngState = deathRngState;
            Sections = Array.AsReadOnly(sections.ToArray());
            if (Seats.Any(seat => seat == null) || Cards.Any(card => card == null) ||
                Decks.Any(deck => deck == null) || Links.Any(link => link == null) || Sections.Any(section => section == null))
                throw new ArgumentException("Snapshot collections cannot contain null elements.");
            if (Seats.Count < 3 || Seats.Count > 6 || activeSeat < 0 || activeSeat >= Seats.Count ||
                Seats.Select(seat => seat.Id).Distinct().Count() != Seats.Count ||
                Cards.Select(card => card.Id).Distinct().Count() != Cards.Count ||
                Sections.Select(section => section.Key).Distinct(StringComparer.Ordinal).Count() != Sections.Count)
                throw new ArgumentException("Invalid snapshot collections.");
        }

        public Guid MatchId { get; }
        public ulong MatchSeed { get; }
        public int CompletedTurn { get; }
        public int ActiveSeat { get; }
        public string CatalogHash { get; }
        public IReadOnlyList<string> EnabledExpansions { get; }
        public bool AllowHelperBailoutEscape { get; }
        public IReadOnlyList<SavedSeat> Seats { get; }
        public IReadOnlyList<SavedCard> Cards { get; }
        public IReadOnlyList<SavedDeck> Decks { get; }
        public IReadOnlyList<SavedLink> Links { get; }
        public ulong ReactionRngState { get; }
        public ulong DeathRngState { get; }
        public IReadOnlyList<SavedSection> Sections { get; }
    }

    public sealed class SavedSeat
    {
        public SavedSeat(int id, string name, bool isBot, string gender, int level, int pendingCombatPenalty,
            int deathTurn, int avatar = 0)
        {
            Id = id;
            Name = name;
            IsBot = isBot;
            Gender = gender;
            Level = level;
            PendingCombatPenalty = pendingCombatPenalty;
            DeathTurn = deathTurn;
            Avatar = avatar;
            if (string.IsNullOrWhiteSpace(name) || (gender != "male" && gender != "female") ||
                level < 1 || level > 10 || (pendingCombatPenalty != 0 && pendingCombatPenalty != -5) || deathTurn < 0 ||
                avatar < 0 || avatar >= ClientSeatState.AvatarCount)
                throw new ArgumentException("Invalid saved seat.");
        }
        public int Id { get; }
        public string Name { get; }
        public bool IsBot { get; }
        public string Gender { get; }
        public int Level { get; }
        public int PendingCombatPenalty { get; }
        public int DeathTurn { get; }
        public int Avatar { get; }
    }

    public sealed class SavedCard
    {
        public SavedCard(int id, string definitionId, CardZone zone, int? owner)
        {
            if (id < 1 || string.IsNullOrEmpty(definitionId) || !Enum.IsDefined(typeof(CardZone), zone))
                throw new ArgumentException("Invalid saved card.");
            Id = id;
            DefinitionId = definitionId;
            Zone = zone;
            Owner = owner;
        }
        public int Id { get; }
        public string DefinitionId { get; }
        public CardZone Zone { get; }
        public int? Owner { get; }
    }

    public sealed class SavedDeck
    {
        public SavedDeck(CardDeckType kind, int shuffleCounter, IEnumerable<int> topFirst, IEnumerable<int> discardTopFirst)
        {
            if (!Enum.IsDefined(typeof(CardDeckType), kind) || shuffleCounter < 0)
                throw new ArgumentException("Invalid saved deck.");
            Kind = kind;
            ShuffleCounter = shuffleCounter;
            TopFirst = Array.AsReadOnly(topFirst.ToArray());
            DiscardTopFirst = Array.AsReadOnly(discardTopFirst.ToArray());
        }
        public CardDeckType Kind { get; }
        public int ShuffleCounter { get; }
        public IReadOnlyList<int> TopFirst { get; }
        public IReadOnlyList<int> DiscardTopFirst { get; }
    }

    public sealed class SavedLink
    {
        public SavedLink(string kind, int source, int? target, int owner)
        {
            Kind = kind;
            Source = source;
            Target = target;
            Owner = owner;
        }
        public string Kind { get; }
        public int Source { get; }
        public int? Target { get; }
        public int Owner { get; }
    }

    /// <summary>Opaque immutable state supplied by the subsystem that owns its schema.</summary>
    public sealed class SavedSection
    {
        public SavedSection(string key, string payload)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Payload = payload ?? throw new ArgumentNullException(nameof(payload));
        }
        public string Key { get; }
        public string Payload { get; }
    }

    public interface IMatchSnapshotParticipant
    {
        string Key { get; }
        string Capture();
        void ValidateRestore(string payload);
        void Restore(string payload);
    }
}
