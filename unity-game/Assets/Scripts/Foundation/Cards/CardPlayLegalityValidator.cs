using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>The authoritative resolution window in which a play is evaluated.</summary>
    public enum CardPlayWindow
    {
        Closed,
        NormalTurnFifo,
        ActiveCombatFifo,
        PostCombatWindow8s,
        PostCombatLockedSingle,
        EscapeRollWindow
    }

    /// <summary>Identifies the first failed legality check.</summary>
    public enum CardPlayRejection
    {
        None,
        DeadPlayer,
        UnplayableCard,
        WrongWindow,
        InvalidTargetOrRestrictions,
        WinningCombatSide,
        WinningLevel,
        Locked
    }

    /// <summary>Server-derived context for a single card play. The target and restrictions are evaluated server-side.</summary>
    public readonly struct CardPlayContext
    {
        public CardPlayContext(
            PlayerId actorId, PlayerId activePlayerId, CardPlayWindow window, int actorLevel = 1,
            bool isDead = false, bool isAutomaticDoorDraw = false, bool mayActivateTableCard = false,
            bool targetAndRestrictionsValid = true, bool isCardLocked = false,
            bool isWinningCombatSide = false, bool mayPlayMonsterFromHand = false)
        {
            ActorId = actorId;
            Window = window;
            ActorLevel = actorLevel;
            IsOwnTurn = actorId == activePlayerId;
            IsDead = isDead;
            IsAutomaticDoorDraw = isAutomaticDoorDraw;
            MayActivateTableCard = mayActivateTableCard;
            TargetAndRestrictionsValid = targetAndRestrictionsValid;
            IsCardLocked = isCardLocked;
            IsWinningCombatSide = isWinningCombatSide;
            MayPlayMonsterFromHand = mayPlayMonsterFromHand;
        }

        public PlayerId ActorId { get; }
        public CardPlayWindow Window { get; }
        public int ActorLevel { get; }
        public bool IsOwnTurn { get; }
        public bool IsDead { get; }
        public bool IsAutomaticDoorDraw { get; }
        public bool MayActivateTableCard { get; }
        public bool TargetAndRestrictionsValid { get; }
        public bool IsCardLocked { get; }
        public bool IsWinningCombatSide { get; }
        public bool MayPlayMonsterFromHand { get; }
    }

    /// <summary>Validates live player, card zone, timing, restrictions, and lock in that order.</summary>
    public sealed class CardPlayLegalityValidator
    {
        /// <summary>Checks a card and its current server-side context without mutating the match.</summary>
        public CardPlayRejection Validate(CardInstance card, in CardPlayContext context)
        {
            if (context.IsDead)
                return CardPlayRejection.DeadPlayer;
            if (card == null || !IsPlayableCard(card, in context))
                return CardPlayRejection.UnplayableCard;
            if (!AllowsTiming(card.Definition, in context))
                return CardPlayRejection.WrongWindow;
            if (!context.TargetAndRestrictionsValid)
                return CardPlayRejection.InvalidTargetOrRestrictions;
            if (card.Definition.TimingWindow == CardTimingWindow.PostCombatWindow && context.IsWinningCombatSide)
                return CardPlayRejection.WinningCombatSide;
            if (card.Definition.Category == CardCategory.GoUpLevel && context.ActorLevel >= 9)
                return CardPlayRejection.WinningLevel;
            return context.IsCardLocked ? CardPlayRejection.Locked : CardPlayRejection.None;
        }

        private static bool IsPlayableCard(CardInstance card, in CardPlayContext context)
        {
            if (context.IsAutomaticDoorDraw)
                return context.IsOwnTurn && card.Zone == CardZone.RevealedOnTable &&
                    card.Definition.DeckType == CardDeckType.Door;
            if (card.OwnerId != context.ActorId)
                return false;
            return card.Zone == CardZone.InHand || (context.MayActivateTableCard &&
                (card.Zone == CardZone.Equipped || (card.Zone == CardZone.InBackpack && card.Definition.UsableFromBackpack)));
        }

        private static bool AllowsTiming(CardDefinition card, in CardPlayContext context)
        {
            CardPlayWindow window = context.Window;
            if (window == CardPlayWindow.Closed)
                return false;
            if (context.IsAutomaticDoorDraw)
                return window == CardPlayWindow.NormalTurnFifo &&
                    (card.Category == CardCategory.Curse || card.TimingWindow == CardTimingWindow.ImmediateOnDraw ||
                     card.TimingWindow == CardTimingWindow.ImmediateOnDrawOrOwnTurn);
            if (card.Category == CardCategory.Monster && context.MayPlayMonsterFromHand)
                return window == CardPlayWindow.NormalTurnFifo || window == CardPlayWindow.ActiveCombatFifo;
            return AllowsManualTiming(card.TimingWindow, window, context.IsOwnTurn);
        }

        private static bool AllowsManualTiming(CardTimingWindow timing, CardPlayWindow window, bool ownTurn)
        {
            switch (timing)
            {
                case CardTimingWindow.OwnTurn:
                case CardTimingWindow.ImmediateOnDrawOrOwnTurn:
                    return ownTurn && window == CardPlayWindow.NormalTurnFifo;
                case CardTimingWindow.AnyCombat:
                    return window == CardPlayWindow.ActiveCombatFifo;
                case CardTimingWindow.PostCombatWindow:
                    return window == CardPlayWindow.PostCombatWindow8s;
                case CardTimingWindow.AfterEscapeRoll:
                    return window == CardPlayWindow.EscapeRollWindow;
                case CardTimingWindow.Anytime:
                    return window == CardPlayWindow.NormalTurnFifo || window == CardPlayWindow.ActiveCombatFifo;
                case CardTimingWindow.AnytimeCurseCancel:
                    return window == CardPlayWindow.NormalTurnFifo || window == CardPlayWindow.ActiveCombatFifo ||
                        window == CardPlayWindow.PostCombatLockedSingle || window == CardPlayWindow.EscapeRollWindow;
                case CardTimingWindow.AnytimeExileCancel:
                    return window != CardPlayWindow.Closed;
                default:
                    return false;
            }
        }
    }
}
