using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket17ClericAndGualTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId[] Seats = { Host, Guest, Other };

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 21);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer Start(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStart(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static Dictionary<PlayerId, CharacterState> GetCharacters(MatchServer server) =>
            (Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static void ForceZone(CardDeckEngine deck, CardInstance card, CardZone zone, PlayerId? owner)
        {
            if (card.Zone == CardZone.InDeck)
            {
                var pileField = typeof(CardDeckEngine).GetField(
                    card.DeckType == CardDeckType.Door ? "_doorDeck" : "_treasureDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (pileField != null)
                {
                    var pile = pileField.GetValue(deck);
                    var list = (List<CardInstanceId>)pile.GetType().GetField("_cards", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pile);
                    list?.Remove(card.Id);
                }
            }
            typeof(CardInstance).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(card, new object[] { zone, owner, card.Definition });
        }

        private static CardInstance Place(CardDeckEngine deck, Func<CardDefinition, bool> predicate,
            CardZone zone, PlayerId? owner, HashSet<CardInstanceId> exclude = null)
        {
            CardInstance card = deck.Cards.First(c => (exclude == null || !exclude.Contains(c.Id)) && predicate(c.Definition));
            ForceZone(deck, card, zone, owner);
            return card;
        }

        [Test]
        public void ClericResurrect_InKickDoor_DiscardsHandCardAndRevealsTopDoorDiscard()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance cleric = Place(deck, d => d.SpecialHandlerId == "class_cleric", CardZone.Equipped, actor, used);
            used.Add(cleric.Id);
            CardInstance topDoor = Place(deck, d => d.DeckType == CardDeckType.Door &&
                d.Category != CardCategory.Monster && d.Category != CardCategory.Curse, CardZone.InHand, actor, used);
            used.Add(topDoor.Id);
            Assert.That(deck.TryMove(topDoor.Id, CardZone.InDiscard, null), Is.True);
            CardInstance handCard = Place(deck, d => d.DeckType == CardDeckType.Treasure, CardZone.InHand, actor, used);

            var cmd = new MatchCommand(MatchCommandKind.ClericResurrect, handCard.Id);
            byte[] encoded = MatchWireCodec.WriteCommand(cmd, 1, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(encoded, Seats, out MatchCommand decoded, out _), Is.True);
            Assert.That(decoded.Kind, Is.EqualTo(MatchCommandKind.ClericResurrect));

            Assert.That(server.TryApplyCommand(actor, decoded), Is.True);
            Assert.That(handCard.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(topDoor.Zone, Is.EqualTo(CardZone.RevealedOnTable));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.KickOpenTheDoor));
        }

        [Test]
        public void ClericResurrect_InLootRoom_DiscardsHandCardAndTakesTopDoorDiscard()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var used = new HashSet<CardInstanceId>();

            CardInstance cleric = Place(deck, d => d.SpecialHandlerId == "class_cleric", CardZone.Equipped, actor, used);
            used.Add(cleric.Id);

            // Advance into LookForTroubleOrLootTheRoom cleanly using TurnStateMachine
            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.LookForTroubleOrLootTheRoom });
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));

            CardInstance topDoor = Place(deck, d => d.DeckType == CardDeckType.Door && d.Category != CardCategory.Monster, CardZone.InHand, actor, used);
            used.Add(topDoor.Id);
            Assert.That(deck.TryMove(topDoor.Id, CardZone.InDiscard, null), Is.True);
            CardInstance handCard = Place(deck, d => d.DeckType == CardDeckType.Treasure, CardZone.InHand, actor, used);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClericResurrect, handCard.Id)), Is.True);
            Assert.That(handCard.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(topDoor.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(topDoor.OwnerId, Is.EqualTo(actor));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void ClericResurrect_RejectsNonClericOrEmptyDoorDiscard()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance handCard = deck.Cards.First(c => c.OwnerId == actor && c.Zone == CardZone.InHand);

            // Non-cleric rejected
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClericResurrect, handCard.Id)), Is.False);

            // Cleric with empty door discard rejected
            Place(deck, d => d.SpecialHandlerId == "class_cleric", CardZone.Equipped, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClericResurrect, handCard.Id)), Is.False);
        }

        [Test]
        public void GualOrDiscardHandFor2_Mode2DiscardsHandAndGrantsTwoLevelsCappedAt9()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var ch = GetCharacters(server)[actor];
            ch.SetResolvedLevel(8);

            CardInstance gual = Place(deck, d => d.SpecialHandlerId == "gual_or_discard_hand_for_2", CardZone.InHand, actor);
            int otherHandCount = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand && c.Id != gual.Id);
            Assert.That(otherHandCount, Is.GreaterThanOrEqualTo(3));

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, gual.Id, value: 2)), Is.True);
            Assert.That(gual.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(0));
            Assert.That(ch.Level, Is.EqualTo(9)); // capped at 9
        }
    }
}
