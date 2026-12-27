using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class PlaytestAuditRegressionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);
        private static readonly PlayerId P3 = new PlayerId(3);
        private static readonly PlayerId P4 = new PlayerId(4);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; } = 10000;
            public DateTime UtcNow => new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
            public double ElapsedMillisecondsSince(long since) => CurrentTicks - since;
        }

        private static MatchServer Start(int playerCount = 3, ulong seed = 99)
        {
            var server = new MatchServer(P1,
                new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)),
                new Clock(), new Clock(), new DomainEventBus());
            Assert.That(server.Lobby.TryJoin(P2), Is.True);
            Assert.That(server.Lobby.TryJoin(P3), Is.True);
            var ready = new List<PlayerId> { P1, P2, P3 };
            if (playerCount >= 4)
            {
                Assert.That(server.Lobby.TryJoin(P4), Is.True);
                ready.Add(P4);
            }
            Assert.That(server.Lobby.TrySetRules(P1, new[] { "base_game", "unnatural_axe" }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, ready.ToArray());
            Assert.That(server.TryStartPrepared(P1, seed), Is.True);
            return server;
        }

        private static CardDeckEngine Deck(MatchServer s) => (CardDeckEngine)typeof(MatchServer).GetField("_deck", Private).GetValue(s);
        private static TurnStateMachine Turn(MatchServer s) => (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(s);
        private static CharacterState Char(MatchServer s, PlayerId id) =>
            ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", Private).GetValue(s))[id];
        private static CardInstance Card(MatchServer s, string id) =>
            Deck(s).Cards.First(c => c.Definition.CardId == id);

        private static void Put(MatchServer s, CardInstance card, CardZone zone, PlayerId? owner)
        {
            var pile = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(Deck(s));
            ((List<CardInstance>)pile.GetType().GetField("_deck", Private).GetValue(pile)).Remove(card);
            ((List<CardInstance>)pile.GetType().GetField("_discard", Private).GetValue(pile)).Remove(card);
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { zone, owner, card.Definition });
        }

        private static void EnterCombatWithMonster(MatchServer s, string monsterId)
        {
            var monster = Card(s, monsterId);
            Put(s, monster, CardZone.InCombat, null);
            var turn = Turn(s);
            var transition = typeof(TurnStateMachine).GetMethod("Transition", Private);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor }), Is.True);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.CombatSubflow }), Is.True);
        }

        private static void EnterPostAction(MatchServer s)
        {
            var turn = Turn(s);
            var transition = typeof(TurnStateMachine).GetMethod("Transition", Private);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor }), Is.True);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.LookForTroubleOrLootTheRoom }), Is.True);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.PostActionAndTradeGate }), Is.True);
        }

        [Test]
        public void LawyersBadStuffDistributesHandLeftToRightWithoutKilling()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            var deck = Deck(server);
            var order = (PlayerId[])typeof(MatchServer).GetField("_seatOrder", Private).GetValue(server);
            int activeIdx = Array.IndexOf(order, active);
            PlayerId left = order[(activeIdx + 1) % order.Length];
            PlayerId nextLeft = order[(activeIdx + 2) % order.Length];

            // Clear active's hand and give exactly 4 known cards.
            foreach (var c in deck.Cards.Where(c => c.OwnerId == active && c.Zone == CardZone.InHand).ToArray())
                Put(server, c, CardZone.InDiscard, null);
            var known = deck.Cards.Where(c => c.Zone == CardZone.InDeck).Take(4).ToArray();
            foreach (var c in known) Put(server, c, CardZone.InHand, active);
            int leftBefore = deck.Cards.Count(c => c.OwnerId == left && c.Zone == CardZone.InHand);
            int nextBefore = deck.Cards.Count(c => c.OwnerId == nextLeft && c.Zone == CardZone.InHand);

            EnterCombatWithMonster(server, "base_lawyers");
            var method = typeof(MatchServer).GetMethod("ApplyMonsterBadStuff", Private);
            var args = new object[] { Card(server, "base_lawyers"), null, active };
            Assert.That((bool)method.Invoke(server, args), Is.True);

            Assert.That(server.IsAwaitingRespawn(active), Is.False);
            Assert.That(deck.Cards.Count(c => c.OwnerId == active && c.Zone == CardZone.InHand), Is.EqualTo(0));
            Assert.That(deck.Cards.Count(c => c.OwnerId == left && c.Zone == CardZone.InHand), Is.EqualTo(leftBefore + 1));
            Assert.That(deck.Cards.Count(c => c.OwnerId == nextLeft && c.Zone == CardZone.InHand), Is.EqualTo(nextBefore + 1));
            Assert.That(known.Count(c => c.Zone == CardZone.InDiscard), Is.EqualTo(2));
        }

        [Test]
        public void JudgeFreddKillsWithNoCorpseLootingAndSkipsLootPhase()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            var gear = Deck(server).Cards.First(c => c.Definition.Category == CardCategory.Equipment);
            Put(server, gear, CardZone.Equipped, active);

            EnterCombatWithMonster(server, "db_judge_fredd");
            var method = typeof(MatchServer).GetMethod("ApplyMonsterBadStuff", Private);
            var args = new object[] { Card(server, "db_judge_fredd"), null, active };
            Assert.That((bool)method.Invoke(server, args), Is.True);

            Assert.That(server.IsAwaitingRespawn(active), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.Not.EqualTo(TurnPhase.DeathLooting));
            Assert.That(gear.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.GetDeathLootChoices(P1).Count, Is.EqualTo(0));
            Assert.That(server.GetDeathLootChoices(P2).Count, Is.EqualTo(0));
            Assert.That(server.GetDeathLootChoices(P3).Count, Is.EqualTo(0));
        }

        [Test]
        public void FinalHaftasiCurseReducesAllUnprotectedAlivePlayers()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            Char(server, P1).SetResolvedLevel(4);
            Char(server, P2).SetResolvedLevel(4);
            Char(server, P3).SetResolvedLevel(4);

            // Give P2 a Tin Foil Hat (blocks player-played curses on P2 only).
            var hat = Deck(server).Cards.FirstOrDefault(c => c.Definition.SpecialHandlerId == "block_player_curses" ||
                c.Definition.CardId == "base_tinfoil_hat");
            if (hat != null) Put(server, hat, CardZone.Equipped, P2);

            var curse = Card(server, "db_new_edition_rules");
            Put(server, curse, CardZone.InHand, active);
            Assert.That(server.TryPlayCurse(active, curse.Id, P2), Is.True);

            Assert.That(Char(server, P1).Level, Is.EqualTo(3));
            Assert.That(Char(server, P3).Level, Is.EqualTo(3));
            Assert.That(Char(server, P2).Level, Is.EqualTo(hat != null ? 4 : 3));
        }

        [Test]
        public void SquidzillaKeepsLevel18AndReducesElfPowerBy4()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            var elf = Card(server, "base_elf");
            Put(server, elf, CardZone.Equipped, active);
            Char(server, active).SetResolvedLevel(5);
            EnterCombatWithMonster(server, "base_squidzilla");
            typeof(MatchServer).GetMethod("BeginSingleCombat", Private).Invoke(server, new object[] { false });
            var combat = server.CreateClientState(active).Combat;
            Assert.That(combat.MonsterPower, Is.EqualTo(18));
            Assert.That(combat.PlayerPower, Is.EqualTo(1)); // Level 5 - 4 Elf penalty vs Squidzilla

            // Also verify Gelmiş Gelmiş still loses 2 levels.
            Put(server, Card(server, "db_crawling_hand"), CardZone.InCombat, null);
            var method = typeof(MatchServer).GetMethod("ApplyMonsterBadStuff", Private);
            var args = new object[] { Card(server, "db_crawling_hand"), null, active };
            Assert.That((bool)method.Invoke(server, args), Is.True);
            Assert.That(Char(server, active).Level, Is.EqualTo(3));
        }

        [Test]
        public void FinalHaftasiAllowsOrcSacrificeAndWishingRing()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            var orcSeat = new[] { P1, P2, P3 }.First(p => p != active);
            Char(server, P1).SetResolvedLevel(4);
            Char(server, P2).SetResolvedLevel(4);
            Char(server, P3).SetResolvedLevel(4);

            var orcCard = Card(server, "db_orc");
            Put(server, orcCard, CardZone.Equipped, orcSeat);

            var curse = Card(server, "db_new_edition_rules");
            Put(server, curse, CardZone.InHand, active);
            Assert.That(server.TryPlayCurse(active, curse.Id, active), Is.True);
            Assert.That(server.IsOrcCursePending, Is.True);

            var pending = server.CreateClientState(orcSeat).PendingOrcCurse;
            Assert.That(pending, Is.Not.Null);
            Assert.That(pending.Target, Is.EqualTo(orcSeat));
            Assert.That(pending.CanPay, Is.True);
            Assert.That(server.TryResolveOrcCurse(orcSeat, payLevel: true, pending.Revision), Is.True);
            // Orc sacrificed 1 level to cancel the curse for everyone else.
            Assert.That(Char(server, orcSeat).Level, Is.EqualTo(3));
            foreach (var other in new[] { P1, P2, P3 }.Where(p => p != orcSeat))
                Assert.That(Char(server, other).Level, Is.EqualTo(4));
        }

        [Test]
        public void CombatBonusCardTracksPlayerSideVsMonsterSideOwnership()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            EnterCombatWithMonster(server, "base_lame_goblin");
            typeof(MatchServer).GetMethod("BeginSingleCombat", Private).Invoke(server, new object[] { false });

            var potions = Deck(server).Cards
                .Where(c => c.Definition.Category == CardCategory.OneShot &&
                            c.Definition.TimingWindow == CardTimingWindow.AnyCombat &&
                            string.IsNullOrEmpty(c.Definition.SpecialHandlerId) &&
                            c.Definition.Bonus != null && c.Definition.Bonus.BaseBonus > 0)
                .Take(2).ToArray();
            Assert.That(potions.Length, Is.EqualTo(2));
            Put(server, potions[0], CardZone.InHand, active);
            Put(server, potions[1], CardZone.InHand, active);

            Assert.That(server.TryPlayCombatCard(active, potions[0].Id, targetSide: 0), Is.True);
            Assert.That(server.TryPlayCombatCard(active, potions[1].Id, targetSide: 1), Is.True);

            Assert.That(potions[0].Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(potions[0].OwnerId, Is.EqualTo(active));
            Assert.That(potions[1].Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(potions[1].OwnerId, Is.Null);
        }

        [Test]
        public void PostCombatCharityUnlocksTradeWhileStayingInPostActionPhase()
        {
            using var server = Start(3);
            var active = server.ActiveTurnPlayer.Value;
            var other = new[] { P1, P2, P3 }.First(p => p != active);
            var deck = Deck(server);
            EnterPostAction(server);

            // Ensure active has 7 hand cards (2 excess for non-Dwarf).
            foreach (var c in deck.Cards.Where(c => c.OwnerId == active && c.Zone == CardZone.InHand).ToArray())
                Put(server, c, CardZone.InDiscard, null);
            var handCards = deck.Cards.Where(c => c.Zone == CardZone.InDeck).Take(7).ToArray();
            foreach (var c in handCards) Put(server, c, CardZone.InHand, active);

            Assert.That(server.TryBeginTrade(active, other), Is.False);

            // Distribute 2 excess cards to lowest-level living seat (or discard if active is tied lowest).
            var lowest = new[] { P1, P2, P3 }.OrderBy(p => Char(server, p).Level).First();
            PlayerId? recipient = lowest == active ? (PlayerId?)null : lowest;
            var dist = new[]
            {
                new CharityDistribution(handCards[0].Id, recipient),
                new CharityDistribution(handCards[1].Id, recipient)
            };
            Assert.That(server.TryDistributeCharity(active, dist), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(server.TryBeginTrade(active, other), Is.True);
        }

        [Test]
        public void ConcurrentTradesRunIndependentlyAndSurviveActivePlayersTurnEnd()
        {
            using var server = Start(4);
            var active = server.ActiveTurnPlayer.Value;
            var others = new[] { P1, P2, P3, P4 }.Where(p => p != active).ToArray();
            var partner = others[0];
            var c = others[1];
            var d = others[2];

            EnterPostAction(server);
            // Ensure active has <= 5 cards so post-combat hand limit allows trading and EndTurn passes cleanly.
            var deck = Deck(server);
            foreach (var hc in deck.Cards.Where(x => x.OwnerId == active && x.Zone == CardZone.InHand).Skip(5).ToArray())
                Put(server, hc, CardZone.InDiscard, null);
            Assert.That(server.TryBeginTrade(active, partner), Is.True);
            Assert.That(server.TryBeginTrade(c, d), Is.True);

            var sessionAB = server.CreateClientState(active).TradeSession;
            var sessionCD = server.CreateClientState(c).TradeSession;
            Assert.That(sessionAB, Is.Not.Null);
            Assert.That(sessionCD, Is.Not.Null);
            Assert.That(sessionAB.Id, Is.Not.EqualTo(sessionCD.Id));

            Assert.That(server.TryEndTurn(active), Is.True);

            // C & D's trade must still be open after A ends turn.
            var stillOpenCD = server.CreateClientState(c).TradeSession;
            Assert.That(stillOpenCD, Is.Not.Null);
            Assert.That(stillOpenCD.Id, Is.EqualTo(sessionCD.Id));
            // A & B's trade was closed because A entered Charity.
            Assert.That(server.CreateClientState(active).TradeSession, Is.Null);
        }
    }
}
