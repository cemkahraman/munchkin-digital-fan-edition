using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    public enum CombatStage : byte
    {
        Decision, VictoryWindow, EscapeWindow, Won, Escaped, BadStuff, Unsupported
    }

    public readonly struct CombatHelpOffer
    {
        public CombatHelpOffer(PlayerId bidder, int requestedTreasures)
        {
            Bidder = bidder;
            RequestedTreasures = requestedTreasures;
        }
        public PlayerId Bidder { get; }
        public int RequestedTreasures { get; }
    }

    /// <summary>Public combat facts. Reward card identities remain in the owner's private projection.</summary>
    public sealed class CombatState
    {
        public CombatState(int encounterId, PlayerId owner, CardInstanceId monster, CombatStage stage,
            int playerPower, int monsterPower, bool winsTies, int escapeModifier, int die,
            int levels, int treasures, string notice = "",
            PlayerId? helper = null, int helperTreasureShare = 0,
            PlayerId? pendingHelper = null, int pendingTreasureOffer = 0,
            int victoryPassedMask = 0, bool helpRequested = false,
            IEnumerable<CombatHelpOffer> helpOffers = null)
        {
            EncounterId = encounterId;
            Owner = owner;
            Monster = monster;
            Stage = stage;
            PlayerPower = playerPower;
            MonsterPower = monsterPower;
            WinsTies = winsTies;
            EscapeModifier = escapeModifier;
            Die = die;
            Levels = levels;
            Treasures = treasures;
            Notice = notice ?? string.Empty;
            Helper = helper;
            HelperTreasureShare = helperTreasureShare;
            PendingHelper = pendingHelper;
            PendingTreasureOffer = pendingTreasureOffer;
            VictoryPassedMask = victoryPassedMask;
            HelpRequested = helpRequested;
            HelpOffers = Array.AsReadOnly((helpOffers ?? Array.Empty<CombatHelpOffer>()).ToArray());
        }

        public int EncounterId { get; }
        public PlayerId Owner { get; }
        public CardInstanceId Monster { get; }
        public CombatStage Stage { get; }
        public int PlayerPower { get; }
        public int MonsterPower { get; }
        public bool WinsTies { get; }
        public bool CanWin => PlayerPower > MonsterPower || (WinsTies && PlayerPower == MonsterPower);
        public int EscapeModifier { get; }
        public int Die { get; }
        public int Levels { get; }
        public int Treasures { get; }
        public string Notice { get; }
        public PlayerId? Helper { get; }
        public int HelperTreasureShare { get; }
        public PlayerId? PendingHelper { get; }
        public int PendingTreasureOffer { get; }
        public int VictoryPassedMask { get; }
        public bool HasPassedVictory(int seatIndex) => seatIndex >= 0 && seatIndex < 31 && (VictoryPassedMask & (1 << seatIndex)) != 0;
        public bool HelpRequested { get; }
        public IReadOnlyList<CombatHelpOffer> HelpOffers { get; }
    }

    public sealed class PublicPileState
    {
        public PublicPileState(CardDeckType kind, int remaining, int discarded, VisibleCard? topDiscard, int shuffle)
        {
            Kind = kind;
            Remaining = remaining;
            Discarded = discarded;
            TopDiscard = topDiscard;
            Shuffle = shuffle;
        }

        public CardDeckType Kind { get; }
        public int Remaining { get; }
        public int Discarded { get; }
        public VisibleCard? TopDiscard { get; }
        public int Shuffle { get; }
    }
}
