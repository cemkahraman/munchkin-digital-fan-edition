using System;
using System.Collections.Generic;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Separately addressed private payload for a validated trade preview.</summary>
    public sealed class PrivateTradePreviewDto
    {
        internal PrivateTradePreviewDto(PrivacyGate issuer, PlayerId owner, PlayerId counterparty,
            CardInstanceId cardInstanceId, string cardId)
        {
            Issuer = issuer;
            Owner = owner;
            Counterparty = counterparty;
            CardInstanceId = cardInstanceId;
            CardId = cardId;
        }

        internal PrivacyGate Issuer { get; }
        public PlayerId Owner { get; }
        public PlayerId Counterparty { get; }
        public CardInstanceId CardInstanceId { get; }
        public string CardId { get; }
    }

    /// <summary>Authorized recipient's view and separately targeted payload.</summary>
    public sealed class MatchClientUpdate
    {
        internal MatchClientUpdate(ClientViewState view, PrivateTradePreviewDto tradePreview)
        {
            View = view;
            TradePreview = tradePreview;
        }

        public ClientViewState View { get; }
        public PrivateTradePreviewDto TradePreview { get; }
    }

    /// <summary>Builds updates per authenticated seat, including the local host.</summary>
    public sealed class PrivacyGate
    {
        private readonly ClientViewProjector _projector = new ClientViewProjector();

        public MatchClientUpdate Project(
            IReadOnlyList<CardInstance> cards, PlayerId recipient, PrivateTradePreviewDto preview = null,
            PrivateDeckPeekService peek = null)
        {
            var view = _projector.Project(cards, recipient, peek);
            if (preview == null || preview.Issuer != this ||
                (recipient != preview.Owner && recipient != preview.Counterparty))
                return new MatchClientUpdate(view, null);

            foreach (CardInstance card in cards)
            {
                if (card.Id == preview.CardInstanceId && card.OwnerId == preview.Owner &&
                    card.Zone == CardZone.InHand && card.Definition.CardId == preview.CardId)
                    return new MatchClientUpdate(view, preview);
            }

            return new MatchClientUpdate(view, null);
        }

        public PublicTableDeltaDto ProjectPublic(IReadOnlyList<CardInstance> cards) => _projector.ProjectPublic(cards);

        internal PrivateTradePreviewDto CreateTradePreview(
            CardDeckEngine deck, PlayerId owner, PlayerId counterparty, CardInstanceId selectedCard)
        {
            if (owner == counterparty || !deck.TryGetCard(selectedCard, out CardInstance card) ||
                card.Zone != CardZone.InHand || card.OwnerId != owner)
                return null;

            return new PrivateTradePreviewDto(this, owner, counterparty, card.Id, card.Definition.CardId);
        }
    }
}
