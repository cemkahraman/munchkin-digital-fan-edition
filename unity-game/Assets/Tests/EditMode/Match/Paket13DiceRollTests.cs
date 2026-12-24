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
    public sealed class Paket13DiceRollTests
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
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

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

        private static CardInstance PlaceInHand(CardDeckEngine deck, PlayerId owner, Func<CardDefinition, bool> predicate)
        {
            CardInstance card = deck.Cards.First(c => predicate(c.Definition));
            if (card.Zone == CardZone.InHand && card.OwnerId == owner) return card;
            ForceZone(deck, card, CardZone.InHand, owner);
            return card;
        }

        private static CardInstance EquipCard(CardDeckEngine deck, PlayerId owner, Func<CardDefinition, bool> predicate)
        {
            CardInstance card = deck.Cards.First(c => predicate(c.Definition));
            ForceZone(deck, card, CardZone.Equipped, owner);
            return card;
        }

        private static int EnterEscapeWindow(MatchServer server, CardDeckEngine deck, out PlayerId actor)
        {
            actor = server.ActiveTurnPlayer.Value;
            CardInstance strongMonster = PlaceInHand(deck, actor, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) >= 12);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            if (server.CurrentTurnPhase == TurnPhase.KickOpenTheDoor)
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ResolveDoor)), Is.True);
            if (server.CurrentTurnPhase == TurnPhase.CombatSubflow)
            {
                foreach (CardInstance existing in deck.Cards.Where(c => c.Zone == CardZone.InCombat).ToArray())
                    deck.TryMove(existing.Id, CardZone.InDiscard, null);
                Assert.That(deck.TryMove(strongMonster.Id, CardZone.InCombat, actor), Is.True);
                typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(server, new object[] { false });
            }
            else
            {
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.LookForTrouble, strongMonster.Id)), Is.True);
            }
            int encounterId = server.CreateClientState(Host).Combat.EncounterId;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: encounterId)), Is.True);
            Assert.That(server.CreateClientState(Host).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));
            return encounterId;
        }

        [Test]
        public void LoadedDieSetsExactEscapeFaceAndTurnsFailureIntoEscape()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            EnterEscapeWindow(server, deck, out PlayerId actor);

            CardInstance loadedDie = PlaceInHand(deck, actor, d => d.SpecialHandlerId == "loaded_die_set_face");
            var cmd = new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 6);
            byte[] encoded = MatchWireCodec.WriteCommand(cmd, 1, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(encoded, Seats, out MatchCommand decoded, out _), Is.True);
            Assert.That(decoded.Kind, Is.EqualTo(MatchCommandKind.ModifyEscapeDie));
            Assert.That(decoded.Value, Is.EqualTo(6));

            Assert.That(server.TryApplyCommand(actor, decoded), Is.True);
            Assert.That(server.CreateClientState(Host).Combat.Die, Is.EqualTo(6));
            Assert.That(loadedDie.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void FlaskOfGlueForcesRerollOnSuccessfulEscape()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            EnterEscapeWindow(server, deck, out PlayerId actor);

            // Guarantee current escape succeeds first
            CardInstance loadedDie = PlaceInHand(deck, actor, d => d.SpecialHandlerId == "loaded_die_set_face");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 6)), Is.True);

            PlayerId opponent = Seats.First(p => p != actor);
            CardInstance glue = PlaceInHand(deck, opponent, d => d.SpecialHandlerId == "flask_of_glue_reroll");
            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.ModifyEscapeDie, glue.Id, value: 0)), Is.True);

            int newDie = server.CreateClientState(Host).Combat.Die;
            Assert.That(newDie, Is.InRange(1, 6));
            Assert.That(glue.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void HalflingCanDiscardHandCardToRerollFailedEscape()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            EnterEscapeWindow(server, deck, out PlayerId actor);

            EquipCard(deck, actor, d => d.SpecialHandlerId == "race_halfling");
            CardInstance loadedDie = PlaceInHand(deck, actor, d => d.SpecialHandlerId == "loaded_die_set_face");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 1)), Is.True);

            CardInstance fodder = PlaceInHand(deck, actor, d => d.Category != CardCategory.Monster && d.SpecialHandlerId != "loaded_die_set_face");
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, fodder.Id, value: 0)), Is.True);

            Assert.That(server.CreateClientState(Host).Combat.Die, Is.InRange(1, 6));
            Assert.That(fodder.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void LoadedDieRejectsInvalidFaceOrNonEscapeStage()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance loadedDie = PlaceInHand(deck, actor, d => d.SpecialHandlerId == "loaded_die_set_face");

            // Not in EscapeWindow
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 6)), Is.False);

            // Enter EscapeWindow and test invalid faces
            EnterEscapeWindow(server, deck, out actor);
            ForceZone(deck, loadedDie, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 0)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ModifyEscapeDie, loadedDie.Id, value: 7)), Is.False);
            Assert.That(loadedDie.Zone, Is.EqualTo(CardZone.InHand));
        }
    }
}
