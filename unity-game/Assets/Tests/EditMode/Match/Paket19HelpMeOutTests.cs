using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket19HelpMeOutTests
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

        private static bool Unrestricted(CardDefinition d) =>
            d.Category == CardCategory.Equipment &&
            d.OverlaySlot == CardOverlaySlot.None &&
            d.Restrictions.AllowedRaces.Count == 0 &&
            d.Restrictions.ForbiddenRaces.Count == 0 &&
            d.Restrictions.AllowedClasses.Count == 0 &&
            d.Restrictions.ForbiddenClasses.Count == 0 &&
            string.IsNullOrEmpty(d.Restrictions.RequiredGender);

        private static void StartCombatWith(MatchServer server, CardDeckEngine deck, int monsterLevel)
        {
            CardInstance monster = deck.Cards.First(c => c.Definition.Category == CardCategory.Monster &&
                (c.Definition.MonsterData?.MonsterLevel ?? 0) == monsterLevel);
            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(Munchkin.Core.Turn.TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, monster, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
        }

        [Test]
        public void HelpMeOutHere_StealsWinningItemFromOpponentAndTurnsCombatIntoWin()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, 2);
            Assert.That(server.CreateClientState(actor).Combat.CanWin, Is.False);

            CardInstance helpCard = deck.Cards.First(c => c.Definition.SpecialHandlerId == "help_me_out_here");
            ForceZone(deck, helpCard, CardZone.InHand, actor);
            CardInstance strongItem = deck.Cards.First(c => Unrestricted(c.Definition) && (c.Definition.Bonus?.BaseBonus ?? 0) >= 2);
            ForceZone(deck, strongItem, CardZone.Equipped, opponent);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, helpCard.Id, strongItem.Id, value: 0)), Is.True);
            Assert.That(helpCard.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(strongItem.OwnerId, Is.EqualTo(actor));
            Assert.That(server.CreateClientState(actor).Combat.CanWin, Is.True);
        }

        [Test]
        public void HelpMeOutHere_RejectsWhenAlreadyWinningOrItemInsufficientToWin()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, 10);
            CardInstance helpCard = deck.Cards.First(c => c.Definition.SpecialHandlerId == "help_me_out_here");
            ForceZone(deck, helpCard, CardZone.InHand, actor);
            CardInstance weakItem = deck.Cards.First(c => Unrestricted(c.Definition) && (c.Definition.Bonus?.BaseBonus ?? 0) == 1);
            ForceZone(deck, weakItem, CardZone.Equipped, opponent);

            // Weak item not enough to beat Lv 10
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, helpCard.Id, weakItem.Id, value: 0)), Is.False);
            Assert.That(helpCard.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(weakItem.OwnerId, Is.EqualTo(opponent));
        }

        [Test]
        public void HelpMeOutHere_RejectsCursedOrOwnItem()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            StartCombatWith(server, deck, 2);
            CardInstance helpCard = deck.Cards.First(c => c.Definition.SpecialHandlerId == "help_me_out_here");
            ForceZone(deck, helpCard, CardZone.InHand, actor);
            CardInstance strongItem = deck.Cards.First(c => Unrestricted(c.Definition) && (c.Definition.Bonus?.BaseBonus ?? 0) >= 2);

            // Own item rejected
            ForceZone(deck, strongItem, CardZone.InBackpack, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, helpCard.Id, strongItem.Id, value: 0)), Is.False);

            // Cursed opponent item rejected
            ForceZone(deck, strongItem, CardZone.Equipped, opponent);
            Assert.That(server.TryApplyCursedThingy(strongItem.Id), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, helpCard.Id, strongItem.Id, value: 0)), Is.False);
        }
    }
}
