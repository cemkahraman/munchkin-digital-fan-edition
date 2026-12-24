using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Feature.Combat;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket5AGameplayTests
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

        [Test]
        public void All64Monsters_AreSupportedBySingleMonsterRules()
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var catalog = loader.LoadAndValidate(
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, true);
            var monsters = catalog.CardsById.Values.Where(c => c.Category == CardCategory.Monster).ToArray();
            Assert.That(monsters.Length, Is.EqualTo(64));
            Assert.That(monsters.All(SingleMonsterRules.Supports), Is.True);
            Assert.That(SingleMonsterRules.Supports(null), Is.False);
        }

        [Test]
        public void VictoryWindow_AllNonFightersClickContinue_ResolvesVictoryImmediately()
        {
            var clock = new Clock();
            using var server = Start(32, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            foreach (VisibleCard c in server.CreateClientState(actor).View.Cards.Where(c => c.Zone == CardZone.InHand).ToArray())
                server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, c.Id));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: combat.EncounterId)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

            PlayerId[] others = Seats.Where(s => s != actor).ToArray();
            // First opponent clicks Continue -> still waiting
            Assert.That(server.TryApplyCommand(others[0], new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));
            Assert.That(server.CreateClientState(actor).Combat.VictoryPassedMask, Is.Not.EqualTo(0));

            // Second opponent clicks Intervene -> stays open
            Assert.That(server.TryApplyCommand(others[1], new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

            // Second opponent clicks Continue -> victory resolves immediately without waiting 8s!
            Assert.That(server.TryApplyCommand(others[1], new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(2));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void EscapeWindow_AllNonFightersClickContinue_ResolvesEscapeImmediately()
        {
            var clock = new Clock();
            using var server = Start(455, clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(combat.CanWin, Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: combat.EncounterId)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));

            PlayerId[] others = Seats.Where(s => s != actor).ToArray();
            Assert.That(server.TryApplyCommand(others[0], new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));
            Assert.That(server.TryApplyCommand(others[1], new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0)), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void GoUpLevel_GrantsLevelUpTo9_AndBlocksLevel9To10()
        {
            var clock = new Clock();
            using var server = Start(44, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            CardInstance g1 = deck.Cards.First(c => c.Definition.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            CardInstance g2 = deck.Cards.First(c => c.Id != g1.Id && c.Definition.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            ForceZone(deck, g1, CardZone.InHand, actor);
            ForceZone(deck, g2, CardZone.InHand, actor);

            chars[actor].SetResolvedLevel(8);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, g1.Id)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(9));
            Assert.That(g1.Zone, Is.EqualTo(CardZone.InDiscard));

            // Level 9 -> 10 MUST be blocked!
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, g2.Id)), Is.False);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(9));
            Assert.That(g2.Zone, Is.EqualTo(CardZone.InHand));
        }

        [Test]
        public void GoUpLevel_StealLevel_And_WhineAtGm_RulesWork()
        {
            var clock = new Clock();
            using var server = Start(45, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId victim = Seats.First(s => s != actor);

            chars[actor].SetResolvedLevel(3);
            chars[victim].SetResolvedLevel(5);

            CardInstance steal = deck.Cards.First(c => c.Definition.SpecialHandlerId == "steal_level_from_target");
            ForceZone(deck, steal, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, steal.Id, target: victim)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(4));
            Assert.That(server.GetPlayerLevel(victim).Value, Is.EqualTo(4));

            // Now actor is tied for highest (4 == 4), so whine_at_gm must fail
            CardInstance whine = deck.Cards.First(c => c.Definition.SpecialHandlerId == "gual_only_if_not_highest_level");
            ForceZone(deck, whine, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, whine.Id)), Is.False);

            // Once victim is higher, whine succeeds
            chars[victim].SetResolvedLevel(6);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayGoUpLevel, whine.Id)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(5));
        }

        [Test]
        public void WireCodec_RoundTrips_RespondCombatVictory_PlayGoUpLevel_And_VictoryPassedMask()
        {
            var respond = new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 1);
            byte[] rBytes = MatchWireCodec.WriteCommand(respond, 1, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(rBytes, Seats, out MatchCommand rOut, out uint s1), Is.True);
            Assert.That(s1, Is.EqualTo(1));
            Assert.That(rOut.Kind, Is.EqualTo(MatchCommandKind.RespondCombatVictory));
            Assert.That(rOut.Value, Is.EqualTo(1));

            var gual = new MatchCommand(MatchCommandKind.PlayGoUpLevel, new CardInstanceId(15), target: Guest, value: 2);
            byte[] gBytes = MatchWireCodec.WriteCommand(gual, 2, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(gBytes, Seats, out MatchCommand gOut, out uint s2), Is.True);
            Assert.That(s2, Is.EqualTo(2));
            Assert.That(gOut.Kind, Is.EqualTo(MatchCommandKind.PlayGoUpLevel));
            Assert.That(gOut.Card.Value, Is.EqualTo(15));
            Assert.That(gOut.Target, Is.EqualTo(Guest));
            Assert.That(gOut.Value, Is.EqualTo(2));

            var clock = new Clock();
            using var server = Start(32, clock);
            var st = server.CreateClientState(Host);
            var combat = new CombatState(1, Host, new CardInstanceId(2), CombatStage.VictoryWindow, 5, 1, false, 0, 0, 1, 1, "",
                victoryPassedMask: 0b101);
            var wrapped = new ClientMatchState(st.View, st.Seats, TurnPhase.CombatSubflow, Host, 1, 5000, 0, combat: combat, piles: st.Piles);
            byte[] stBytes = MatchWireCodec.WriteState(wrapped);
            Assert.That(MatchWireCodec.TryReadState(stBytes, out ClientMatchState decoded), Is.True);
            Assert.That(decoded.Combat.VictoryPassedMask, Is.EqualTo(0b101));
            Assert.That(decoded.Combat.HasPassedVictory(0), Is.True);
            Assert.That(decoded.Combat.HasPassedVictory(1), Is.False);
            Assert.That(decoded.Combat.HasPassedVictory(2), Is.True);
        }
    }
}
