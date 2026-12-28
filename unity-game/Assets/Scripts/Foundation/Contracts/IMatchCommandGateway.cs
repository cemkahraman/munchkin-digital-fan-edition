using System;
using System.Collections.Generic;
using System.Linq;

namespace Munchkin.Foundation.Contracts
{
    public enum MatchCommandKind : byte
    {
        SetProfile, SetReady, SetRules, StartMatch, KickDoor, ResolveDoor, LookForTrouble, LootRoom,
        EndTurn, Charity, PlayIdentity, RemoveIdentity, Equip, SwapEquipment, Stow, Pickup,
        SelectIdentity, SelectBigItem, SelectHandItems, PlayHireling, AssignHirelingItem, ReleaseHireling,
        AttachCheat, AttachEnhancer, CleanseItem, TakeDeathLoot, PostCombatReaction, Exile,
        VoteForBot, Chat, Emote, SetAvatar, ClaimCombatVictory, RunAway, PlayCombatCard,
        OfferCombatHelp, RespondCombatHelp, SellItems, PlayCurse, UseClassAbility,
        RespondCombatVictory, PlayGoUpLevel, ModifyEscapeDie, PlayGarageSale, ClericResurrect, PlaySpecialCard,
        ProposeTrade, RespondTrade, BeginTrade, UpdateTradeOffer, ConfirmTrade, RejectTrade, CancelTrade, ResolveTreasureDraw, ResolveOrcCurse,
        OpenMapPreview, ApplyMapOrder, CancelMapOrder,
        ProposeExtraTreasureSplit, RespondExtraTreasureSplit, ResolveThiefRoll,
        ResolveGenerosity
    }

    public enum ClassAbilityKind : byte
    {
        WarriorBerserk = 1,
        ClericTurning = 2,
        WizardCharm = 3,
        WizardFlight = 4,
        ThiefBackstab = 5,
        OrcSacrificeLevel = 6,
        MonsterSpecialAction = 7,
        ThiefSteal = 8
    }

    public sealed class PendingTradeOffer
    {
        public PendingTradeOffer(PlayerId from, PlayerId to, CardInstanceId offeredCard, CardInstanceId requestedCard)
        {
            From = from;
            To = to;
            OfferedCard = offeredCard;
            RequestedCard = requestedCard;
        }
        public PlayerId From { get; }
        public PlayerId To { get; }
        public CardInstanceId OfferedCard { get; }
        public CardInstanceId RequestedCard { get; }
    }

    public enum BotDifficulty : byte
    {
        Easy = 0,
        Medium = 1,
        Hard = 2
    }

    public readonly struct MatchCardSelection
    {
        public MatchCardSelection(CardInstanceId card, PlayerId? recipient = null)
        {
            Card = card;
            Recipient = recipient;
        }
        public CardInstanceId Card { get; }
        public PlayerId? Recipient { get; }
    }

    /// <summary>Contains intent only. The authenticated transport supplies the acting seat.</summary>
    public sealed class MatchCommand
    {
        public MatchCommand(MatchCommandKind kind, CardInstanceId card = default, CardInstanceId otherCard = default,
            PlayerId? target = null, int value = 0, ulong seed = 0, string text = "",
            IEnumerable<MatchCardSelection> cards = null)
        {
            Kind = kind;
            Card = card;
            OtherCard = otherCard;
            Target = target;
            Value = value;
            Seed = seed;
            Text = text ?? string.Empty;
            Cards = Array.AsReadOnly((cards ?? Array.Empty<MatchCardSelection>()).ToArray());
        }
        public MatchCommandKind Kind { get; }
        public CardInstanceId Card { get; }
        public CardInstanceId OtherCard { get; }
        public PlayerId? Target { get; }
        public int Value { get; }
        public ulong Seed { get; }
        public string Text { get; }
        public IReadOnlyList<MatchCardSelection> Cards { get; }
    }

    public interface IMatchCommandGateway
    {
        bool TrySend(MatchCommand command);
    }

    [Flags]
    public enum ActiveCurseFlags : ushort
    {
        None = 0,
        ChickenOnHead = 1 << 0,
        MalignMirror = 1 << 1,
        NoHelper = 1 << 2,
        NoFootwear = 1 << 3,
        NoTreasure = 1 << 4,
        Necrophobia = 1 << 5,
        TinyHands = 1 << 6,
        GenderPenalty = 1 << 7,
        NoHandItemsNextCombat = 1 << 8
    }

    public sealed class ClientSeatState
    {
        public ClientSeatState(PlayerId id, string name, bool isBot, int gender, bool ready, int level,
            int gearBonus, bool dead, int control, int avatar = 0,
            ActiveCurseFlags activeCurses = ActiveCurseFlags.None, bool halflingSaleAvailable = false, bool hasTakeoverVote = false)
        {
            Id = id;
            Name = name;
            IsBot = isBot;
            Gender = gender;
            Ready = ready;
            Level = level;
            GearBonus = gearBonus;
            Dead = dead;
            Control = control;
            Avatar = avatar;
            ActiveCurses = activeCurses;
            HalflingSaleAvailable = halflingSaleAvailable;
            HasTakeoverVote = hasTakeoverVote;
        }
        public PlayerId Id { get; }
        public string Name { get; }
        public bool IsBot { get; }
        public int Gender { get; }
        public bool Ready { get; }
        public int Level { get; }
        public int GearBonus { get; }
        public bool Dead { get; }
        public int Control { get; }
        public int Avatar { get; }
        public ActiveCurseFlags ActiveCurses { get; }
        public bool HalflingSaleAvailable { get; }
        public bool HasTakeoverVote { get; }
        public const int AvatarCount = 20;
    }

    public sealed class PendingExtraTreasureSplitState
    {
        public PendingExtraTreasureSplitState(PlayerId owner, PlayerId helper, int baseOwnerShare, int baseHelperShare,
            int extraTreasures, int proposedHelperExtra, bool ownerAccepted, bool helperAccepted, int revision)
        {
            Owner = owner;
            Helper = helper;
            BaseOwnerShare = baseOwnerShare;
            BaseHelperShare = baseHelperShare;
            ExtraTreasures = extraTreasures;
            ProposedHelperExtra = proposedHelperExtra;
            OwnerAccepted = ownerAccepted;
            HelperAccepted = helperAccepted;
            Revision = revision;
        }
        public PlayerId Owner { get; }
        public PlayerId Helper { get; }
        public int BaseOwnerShare { get; }
        public int BaseHelperShare { get; }
        public int ExtraTreasures { get; }
        public int ProposedHelperExtra { get; }
        public bool OwnerAccepted { get; }
        public bool HelperAccepted { get; }
        public int Revision { get; }
    }

    public sealed class PendingThiefRollState
    {
        public PendingThiefRollState(PlayerId thief, PlayerId victim, CardInstanceId targetItem,
            string targetItemCardId, int die, int revision)
        {
            Thief = thief;
            Victim = victim;
            TargetItem = targetItem;
            TargetItemCardId = targetItemCardId ?? string.Empty;
            Die = die;
            Revision = revision;
        }
        public PlayerId Thief { get; }
        public PlayerId Victim { get; }
        public CardInstanceId TargetItem { get; }
        public string TargetItemCardId { get; }
        public int Die { get; }
        public int Revision { get; }
    }

    public sealed class ClientMatchState
    {
        public ClientMatchState(ClientViewState view, IEnumerable<ClientSeatState> seats, TurnPhase phase,
            PlayerId? activePlayer, int turnNumber, long reactionRemaining, long escapeRemaining, int charityExcess = 0,
            CombatState combat = null, IEnumerable<PublicPileState> piles = null, string notice = "",
            IEnumerable<CardMovementState> movements = null, PendingTradeOffer pendingTrade = null,
            TradeSessionState tradeSession = null, IEnumerable<TradeDeliveryState> tradeDeliveries = null,
            PendingTreasureDrawState pendingTreasureDraw = null, PendingOrcCurseState pendingOrcCurse = null,
            PlayerId? deathLootPicker = null, PlayerId? deathLootVictim = null,
            PendingExtraTreasureSplitState pendingExtraSplit = null, PendingThiefRollState pendingThiefRoll = null,
            PendingGenerosityState pendingGenerosity = null)
        {
            View = view ?? throw new ArgumentNullException(nameof(view));
            Seats = Array.AsReadOnly(seats.ToArray());
            Phase = phase;
            ActivePlayer = activePlayer;
            TurnNumber = turnNumber;
            ReactionRemaining = reactionRemaining;
            EscapeRemaining = escapeRemaining;
            CharityExcess = charityExcess;
            Combat = combat;
            Piles = Array.AsReadOnly((piles ?? Array.Empty<PublicPileState>()).ToArray());
            Notice = notice ?? string.Empty;
            Movements = Array.AsReadOnly((movements ?? Array.Empty<CardMovementState>()).ToArray());
            PendingTrade = pendingTrade;
            PendingTreasureDraw = pendingTreasureDraw;
            PendingOrcCurse = pendingOrcCurse;
            TradeSession = tradeSession;
            TradeDeliveries = Array.AsReadOnly((tradeDeliveries ?? Array.Empty<TradeDeliveryState>()).ToArray());
            DeathLootPicker = deathLootPicker;
            DeathLootVictim = deathLootVictim;
            PendingExtraSplit = pendingExtraSplit;
            PendingThiefRoll = pendingThiefRoll;
            PendingGenerosity = pendingGenerosity;
        }
        public ClientViewState View { get; }
        public IReadOnlyList<ClientSeatState> Seats { get; }
        public TurnPhase Phase { get; }
        public PlayerId? ActivePlayer { get; }
        public int TurnNumber { get; }
        public long ReactionRemaining { get; }
        public long EscapeRemaining { get; }
        public int CharityExcess { get; }
        public CombatState Combat { get; }
        public IReadOnlyList<PublicPileState> Piles { get; }
        public string Notice { get; }
        public IReadOnlyList<CardMovementState> Movements { get; }
        public PendingTradeOffer PendingTrade { get; }
        /// <summary>Rounds wire countdowns without discarding recipient-scoped match features.</summary>
        public ClientMatchState WithClocks(long reactionRemaining, long escapeRemaining) =>
            new ClientMatchState(View, Seats, Phase, ActivePlayer, TurnNumber, reactionRemaining, escapeRemaining,
                CharityExcess, Combat, Piles, Notice, Movements, PendingTrade, TradeSession, TradeDeliveries,
                PendingTreasureDraw, PendingOrcCurse, DeathLootPicker, DeathLootVictim, PendingExtraSplit, PendingThiefRoll, PendingGenerosity);

        public PendingTreasureDrawState PendingTreasureDraw { get; }
        public PendingOrcCurseState PendingOrcCurse { get; }
        public TradeSessionState TradeSession { get; }
        public IReadOnlyList<TradeDeliveryState> TradeDeliveries { get; }
        public PlayerId? DeathLootPicker { get; }
        public PlayerId? DeathLootVictim { get; }
        public PendingExtraTreasureSplitState PendingExtraSplit { get; }
        public PendingThiefRollState PendingThiefRoll { get; }
        public PendingGenerosityState PendingGenerosity { get; }
    }

    public readonly struct ClientMatchStateChangedEvent
    {
        public ClientMatchStateChangedEvent(ClientMatchState state) => State = state;
        public ClientMatchState State { get; }
    }

    public readonly struct MatchMessageReceivedEvent
    {
        public MatchMessageReceivedEvent(PlayerId sender, MatchCommandKind kind, string text, int value,
            PlayerId? recipient = null)
        {
            Sender = sender;
            Kind = kind;
            Text = text;
            Value = value;
            Recipient = recipient;
        }
        public PlayerId Sender { get; }
        public MatchCommandKind Kind { get; }
        public string Text { get; }
        public int Value { get; }
        public PlayerId? Recipient { get; }
    }

    public readonly struct MatchCommandRejectedEvent
    {
        public MatchCommandRejectedEvent(string errorCode) => ErrorCode = errorCode;
        public string ErrorCode { get; }
    }
}
