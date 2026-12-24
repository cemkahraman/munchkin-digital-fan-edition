using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class LiveTradeTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly PlayerId Host = new PlayerId(1);
        private static MatchServer Start(bool bots = false)
        {
            var server = LobbySessionStateTests.CreateServer();
            if (bots)
            {
                LobbySessionStateTests.Ready(server.Lobby, Host);
                server.Lobby.TryAddBot(Host, new PlayerId(2), "Bot 2", LobbyGender.Male);
                server.Lobby.TryAddBot(Host, new PlayerId(3), "Bot 3", LobbyGender.Female);
            }
            else
            {
                server.Lobby.TryJoin(new PlayerId(2)); server.Lobby.TryJoin(new PlayerId(3));
                LobbySessionStateTests.Ready(server.Lobby, Host, new PlayerId(2), new PlayerId(3));
            }
            Assert.That(server.TryStartPrepared(Host, 23), Is.True);
            return server;
        }
        private static CardDeckEngine Deck(MatchServer server) => (CardDeckEngine)
            typeof(MatchServer).GetField("_deck", Private).GetValue(server);
        private static (PlayerId a, PlayerId b, PlayerId c) Seats(MatchServer server)
        {
            var seats = server.Lobby.Seats.Select(s => s.Id).ToArray();
            int index = Array.IndexOf(seats, server.ActiveTurnPlayer.Value);
            return (seats[index], seats[(index + 1) % 3], seats[(index + 2) % 3]);
        }
        private static void Place(CardDeckEngine deck, CardInstance card, PlayerId owner, CardZone zone)
        {
            if (card.Zone == CardZone.InDeck)
            {
                var state = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(deck);
                var pile = (IList)state.GetType().GetField("_deck", Private).GetValue(state);
                pile.Remove(card);
            }
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { zone, (PlayerId?)owner, card.Definition });
        }
        private static CardInstance HandCard(MatchServer server, PlayerId owner, CardCategory category)
        {
            var deck = Deck(server);
            var card = deck.Cards.First(c => c.Definition.Category == category && c.Zone == CardZone.InDeck);
            Place(deck, card, owner, CardZone.InHand); return card;
        }
        private static CardInstance Gear(MatchServer server, PlayerId owner, CardZone zone)
        {
            var deck = Deck(server);
            var card = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment &&
                c.Definition.OverlaySlot == CardOverlaySlot.None && c.Definition.Bonus.BaseBonus > 0 &&
                c.Definition.Restrictions.AllowedClasses.Count == 0 && c.Definition.Restrictions.AllowedRaces.Count == 0 &&
                c.Definition.Restrictions.ForbiddenClasses.Count == 0 && c.Definition.Restrictions.ForbiddenRaces.Count == 0 &&
                c.Definition.Restrictions.RequiredGender == null);
            Place(deck, card, owner, zone); return card;
        }
        private static TradeSessionState Session(MatchServer server, PlayerId actor) => server.CreateClientState(actor).TradeSession;
        private static void SetOffer(MatchServer server, PlayerId actor, params CardInstance[] cards)
        {
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UpdateTradeOffer,
                value: Session(server, actor).Revision, cards: cards.Select(c => new MatchCardSelection(c.Id)))), Is.True);
        }
        private static void Agree(MatchServer server, PlayerId a, PlayerId c, CardInstance[] from, CardInstance[] to)
        {
            Assert.That(server.TryApplyCommand(a, new MatchCommand(MatchCommandKind.BeginTrade, target: c)), Is.True);
            SetOffer(server, a, from); SetOffer(server, c, to);
            int revision = Session(server, a).Revision;
            Assert.That(server.TryApplyCommand(a, new MatchCommand(MatchCommandKind.ConfirmTrade, value: revision)), Is.True);
            Assert.That(server.TryApplyCommand(c, new MatchCommand(MatchCommandKind.ConfirmTrade, value: revision)), Is.True);
        }
        private static void SetPhase(MatchServer server, TurnPhase phase)
        {
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetProperty("Phase").SetValue(turn, phase);
        }

        [Test]
        public void OffersAcceptAllHandKindsButNotEquippedIdentityAndRevealOnlySelectedCardsToTheTwoParties()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var cls = HandCard(server, a, CardCategory.Class);
            var race = HandCard(server, a, CardCategory.Race);
            var curse = HandCard(server, a, CardCategory.Curse);
            var special = HandCard(server, a, CardCategory.Special);
            var hidden = HandCard(server, a, CardCategory.Monster);
            var equippedRace = HandCard(server, a, CardCategory.Race);
            Place(Deck(server), equippedRace, a, CardZone.Equipped);
            Assert.That(server.TryBeginTrade(a, c), Is.True);
            int revision = Session(server, a).Revision;
            Assert.That(server.TryUpdateTradeOffer(a, revision, new[] { equippedRace.Id }), Is.False);
            Assert.That(server.TryUpdateTradeOffer(a, revision, new[] { cls.Id, race.Id, curse.Id, special.Id }), Is.True);
            var fromC = server.CreateClientState(c);
            Assert.That(fromC.TradeSession.FromCards.Select(card => card.Id), Is.EquivalentTo(new[] { cls.Id, race.Id, curse.Id, special.Id }));
            Assert.That(fromC.TradeSession.FromCards.Any(card => card.Id == hidden.Id), Is.False);
            Assert.That(fromC.View.Cards.Any(card => card.Id == hidden.Id), Is.False);
            Assert.That(server.CreateClientState(b).TradeSession, Is.Null);
            Assert.That(server.TryUpdateTradeOffer(b, Session(server, a).Revision, Array.Empty<CardInstanceId>()), Is.False);
        }

        [Test]
        public void LegacyRequestCannotExposeAGuessedOpponentHandButCanRequestPublicEquipment()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var gift = HandCard(server, a, CardCategory.Class);
            var hidden = HandCard(server, c, CardCategory.Curse);
            Assert.That(server.TryApplyCommand(a, new MatchCommand(MatchCommandKind.ProposeTrade,
                gift.Id, hidden.Id, target: c)), Is.False);
            var rejected = server.CreateClientState(a);
            Assert.That(rejected.TradeSession, Is.Null);
            Assert.That(rejected.PendingTrade, Is.Null);
            Assert.That(rejected.View.Cards.Any(card => card.Id == hidden.Id), Is.False);
            var publicGear = Gear(server, c, CardZone.InBackpack);
            Assert.That(server.TryApplyCommand(a, new MatchCommand(MatchCommandKind.ProposeTrade,
                gift.Id, publicGear.Id, target: c)), Is.True);
            Assert.That(Session(server, a).FromCards.Single().Id, Is.EqualTo(gift.Id));
            Assert.That(Session(server, a).ToCards.Single().Id, Is.EqualTo(publicGear.Id));
            Assert.That(server.CreateClientState(b).TradeSession, Is.Null);
        }

        [Test]
        public void OfferChangesRevokeBothApprovalsAndRejectionKeepsTheConversationOpen()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var first = HandCard(server, a, CardCategory.Curse); var second = HandCard(server, a, CardCategory.Monster);
            Assert.That(server.TryBeginTrade(a, c), Is.True);
            SetOffer(server, a, first);
            int old = Session(server, a).Revision;
            Assert.That(server.TryConfirmTrade(c, old), Is.True);
            SetOffer(server, a, first, second);
            var changed = Session(server, a);
            Assert.That(changed.FromConfirmed || changed.ToConfirmed, Is.False);
            Assert.That(server.TryConfirmTrade(c, old), Is.False);
            Assert.That(server.TryRejectTrade(c, changed.Revision), Is.True);
            Assert.That(Session(server, a).Id, Is.EqualTo(changed.Id));
            Assert.That(Session(server, a).FromCards, Is.Empty);
            Assert.That(server.TryCancelTrade(b), Is.False);
            Assert.That(server.TryCancelTrade(c), Is.True);
            Assert.That(Session(server, a), Is.Null);
        }

        [TestCase(CardZoneChangeReason.Stolen)]
        [TestCase(CardZoneChangeReason.Curse)]
        [TestCase(CardZoneChangeReason.Sold)]
        public void ActivePlayerDeliversNowButLostCounterpartyCardNeverArrivesAndEarlierGiftIsNotRolledBack(CardZoneChangeReason loss)
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var gift = HandCard(server, a, CardCategory.Class); var owed = Gear(server, c, CardZone.InBackpack);
            Agree(server, a, c, new[] { gift }, new[] { owed });
            Assert.That(gift.OwnerId, Is.EqualTo(c)); Assert.That(gift.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(owed.OwnerId, Is.EqualTo(c));
            Assert.That(server.CreateClientState(a).TradeDeliveries.Count(d => d.Status == TradeDeliveryStatus.Pending), Is.EqualTo(1));
            bool stolen = loss == CardZoneChangeReason.Stolen;
            Assert.That(Deck(server).TryMove(owed.Id, stolen ? CardZone.InBackpack : CardZone.InDiscard,
                stolen ? b : (PlayerId?)null, loss), Is.True);
            Assert.That(server.CreateClientState(a).TradeDeliveries.Single(d => d.Card.Id == owed.Id).Status, Is.EqualTo(TradeDeliveryStatus.Failed));
            if (stolen) Assert.That(Deck(server).TryMove(owed.Id, CardZone.InBackpack, c, CardZoneChangeReason.TradeDelivery), Is.True);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetProperty("ActiveSeatIndex").SetValue(turn, Array.FindIndex(server.Lobby.Seats.ToArray(), s => s.Id == c));
            Assert.That(server.ProcessTradeDeliveries(c), Is.False);
            Assert.That(gift.OwnerId, Is.EqualTo(c));
            Assert.That(server.CreateClientState(b).TradeDeliveries, Is.Empty);
        }

        [Test]
        public void EquippedItemBecomesPassiveAndSavedDelayedReceiptsDeliverExactlyOnceAtCounterpartysNextTurn()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var equipped = Gear(server, a, CardZone.Equipped); var owed = HandCard(server, c, CardCategory.Race);
            Assert.That(server.GetTotalGearBonus(a), Is.GreaterThan(0));
            Agree(server, a, c, new[] { equipped }, new[] { owed });
            Assert.That(equipped.OwnerId, Is.EqualTo(c)); Assert.That(equipped.Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(server.GetTotalGearBonus(a), Is.Zero); Assert.That(server.GetTotalGearBonus(c), Is.Zero);
            SetPhase(server, TurnPhase.TurnEndAutosave);
            var snapshot = server.CaptureCompletedTurn();
            using var restored = MatchServer.RestoreSnapshot(snapshot, Host,
                new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)),
                new ServerClock(), new MonotonicClock(), new DomainEventBus());
            Assert.That(restored.CreateClientState(a).TradeDeliveries.Single(d => d.Card.Id == owed.Id).Status, Is.EqualTo(TradeDeliveryStatus.Pending));
            Assert.That(restored.ActiveTurnPlayer, Is.EqualTo(b), "Snapshot recovery already advances the completed turn to B.");
            Assert.That(restored.CurrentTurnPhase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
            Assert.That(Deck(restored).Cards.Single(card => card.Id == owed.Id).OwnerId, Is.EqualTo(c));
            SetPhase(restored, TurnPhase.TurnEndAutosave);
            Assert.That(restored.TryAdvanceTurn(), Is.True); // C: delivery precedes any Door.
            Assert.That(restored.ActiveTurnPlayer, Is.EqualTo(c));
            Assert.That(Deck(restored).Cards.Single(card => card.Id == owed.Id).OwnerId, Is.EqualTo(a));
            Assert.That(restored.ProcessTradeDeliveries(c), Is.False);
            Assert.That(restored.CreateClientState(a).TradeDeliveries.All(d => d.Status == TradeDeliveryStatus.Delivered), Is.True);
            Assert.That(restored.TryConfirmTrade(a, 1), Is.False);
        }

        [Test]
        public void PromisedCardsCannotBePromisedTwiceButRemainStealableAndThatLossReleasesThePromise()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            var gift = HandCard(server, a, CardCategory.Special); var owed = Gear(server, c, CardZone.InBackpack);
            Agree(server, a, c, new[] { gift }, new[] { owed });
            Assert.That(server.TryBeginTrade(c, b), Is.True);
            Assert.That(server.TryUpdateTradeOffer(c, Session(server, c).Revision, new[] { owed.Id }), Is.False);
            Assert.That(Deck(server).TryMove(owed.Id, CardZone.InBackpack, b, CardZoneChangeReason.Stolen), Is.True);
            Assert.That(Deck(server).TryMove(owed.Id, CardZone.InBackpack, c, CardZoneChangeReason.TradeDelivery), Is.True);
            Assert.That(server.TryUpdateTradeOffer(c, Session(server, c).Revision, new[] { owed.Id }), Is.True);
            Assert.That(server.CreateClientState(a).TradeDeliveries.Single(d => d.Card.Id == owed.Id).Status, Is.EqualTo(TradeDeliveryStatus.Failed));
        }

        [Test]
        public void LinkedHirelingAndCarriedItemCannotBeOfferedAsTwoIndependentCards()
        {
            using var server = Start(); var (a, b, c) = Seats(server); var deck = Deck(server);
            var hireling = deck.Cards.First(card => card.Definition.SpecialHandlerId == "hireling");
            Place(deck, hireling, a, CardZone.InHand);
            var item = Gear(server, a, CardZone.InHand);
            Assert.That(server.TryPlayHireling(a, hireling.Id), Is.True);
            Assert.That(server.TryAssignHirelingItem(a, item.Id), Is.True);
            Assert.That(server.TryBeginTrade(a, c), Is.True);
            Assert.That(server.TryUpdateTradeOffer(a, Session(server, a).Revision, new[] { hireling.Id, item.Id }), Is.False);
            SetOffer(server, a, item);
            int revision = Session(server, a).Revision;
            Assert.That(server.TryConfirmTrade(a, revision), Is.True); Assert.That(server.TryConfirmTrade(c, revision), Is.True);
            Assert.That(item.OwnerId, Is.EqualTo(c));
            Assert.That(hireling.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CreateClientState(c).View.Cards.Single(card => card.Id == item.Id).HirelingCarried, Is.False);
        }

        [Test]
        public void BotSelectsACounterofferWithoutShowingItsUnofferedHand()
        {
            using var server = Start(bots: true);
            var target = server.Lobby.Seats.First(seat => seat.IsBot).Id;
            var gift = Gear(server, Host, CardZone.InHand);
            Assert.That(server.TryBeginTrade(Host, target), Is.True);
            SetOffer(server, Host, gift);
            Assert.That(server.TryStepTradeBot(), Is.True);
            var session = Session(server, Host);
            Assert.That(session.ToCards.Count, Is.EqualTo(1));
            Assert.That(server.CreateClientState(Host).View.Cards.Any(card =>
                card.OwnerId == target && card.Zone == CardZone.InHand), Is.False);
            Assert.That(server.TryStepTradeBot(), Is.True);
            Assert.That(Session(server, Host).ToConfirmed, Is.True);
            Assert.That(Session(server, Host).FromConfirmed, Is.False);
        }

        [Test]
        public void DisconnectAndCombatCancelOnlyNegotiationAndMalformedReceiptPayloadsAreRejected()
        {
            using var server = Start(); var (a, b, c) = Seats(server);
            Assert.That(server.TryBeginTrade(a, c), Is.True);
            Assert.That(server.NotifySeatDisconnected(c), Is.True);
            Assert.That(Session(server, a), Is.Null);
            var token = server.GetSeatSessionToken(c); Assert.That(server.TryReconnect(c, token), Is.True);
            Assert.That(server.TryBeginTrade(a, c), Is.True);
            Assert.That(server.TryKickOpenTheDoor(a), Is.True);
            // Every actual monster entry must close negotiation; ordinary Door may keep it until the phase closes.
            if (server.CurrentTurnPhase == TurnPhase.CombatSubflow) Assert.That(Session(server, a), Is.Null);
            var validate = typeof(MatchServer).GetMethod("ValidateLiveTrades", Private);
            foreach (string payload in new[] { "bad!", "", Convert.ToBase64String(new byte[] { 2, 0, 0, 0 }) })
            {
                var error = Assert.Throws<TargetInvocationException>(() => validate.Invoke(server, new object[] { payload }));
                Assert.That(error.InnerException, Is.InstanceOf<ArgumentException>());
            }
        }
    }
}
