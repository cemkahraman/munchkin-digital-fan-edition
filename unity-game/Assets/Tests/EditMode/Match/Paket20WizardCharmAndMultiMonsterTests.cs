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
    public sealed class Paket20WizardCharmAndMultiMonsterTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId[] Seats = { Host, Guest, Other };

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 22);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer StartWithDeliBalta(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static CharacterState GetCharacter(MatchServer server, PlayerId id) =>
            ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer)
                .GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server))[id];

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

        private static CardInstance StartCombatWith(MatchServer server, CardDeckEngine deck,
            Func<CardDefinition, bool> monsterPredicate)
        {
            CardInstance monster = deck.Cards.First(c => c.Zone == CardZone.InDeck && monsterPredicate(c.Definition));
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            ForceZone(deck, monster, CardZone.InCombat, null);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
            return monster;
        }

        private static void MakeWizard(MatchServer server, CardDeckEngine deck, PlayerId player)
        {
            CardInstance wiz = deck.Cards.First(c => c.Zone != CardZone.Equipped && c.Definition.SpecialHandlerId == "class_wizard");
            ForceZone(deck, wiz, CardZone.Equipped, player);
        }

        private static void SetHandCount(CardDeckEngine deck, PlayerId player, int count)
        {
            foreach (CardInstance existing in deck.Cards.Where(c => c.OwnerId == player && c.Zone == CardZone.InHand).ToArray())
                ForceZone(deck, existing, CardZone.InDiscard, null);
            CardInstance[] extras = deck.Cards.Where(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment)
                .Take(count).ToArray();
            foreach (CardInstance c in extras)
                ForceZone(deck, c, CardZone.InHand, player);
        }

        [Test]
        public void WizardCharm_SingleMonster_DiscardsAllHandDiscardsMonsterGrantsTreasureOnly()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(101, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            MakeWizard(server, deck, actor);
            SetHandCount(deck, actor, 4);

            CardInstance monster = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
            int expectedTreasures = monster.Definition.MonsterData.TreasuresReward;
            int levelBefore = server.GetPlayerLevel(actor).Value;
            CardInstance[] initialHand = deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray();

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, monster.Id,
                value: (int)ClassAbilityKind.WizardCharm)), Is.True);

            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(levelBefore));
            Assert.That(monster.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(initialHand.All(c => c.Zone == CardZone.InDiscard), Is.True);
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(expectedTreasures));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void WizardCharm_FailsWithFewerThanThreeCards()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(102, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            MakeWizard(server, deck, actor);
            SetHandCount(deck, actor, 2);

            CardInstance monster = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 1);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, monster.Id,
                value: (int)ClassAbilityKind.WizardCharm)), Is.False);
            Assert.That(monster.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(2));
        }

        [Test]
        public void WizardCharm_SupportingWizardUsesItsOwnHandAndSharesTheTreasure()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(103, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId helper = Seats.First(s => s != actor);
            MakeWizard(server, deck, helper);
            SetHandCount(deck, helper, 4);

            CardInstance monster = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
            Assert.That(server.TryOfferCombatHelp(actor, helper, 1), Is.True);
            Assert.That(server.TryRespondCombatHelp(helper, true), Is.True);

            int ownerHand = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            int treasures = server.CreateClientState(actor).Combat.Treasures;
            Assert.That(server.TryApplyCommand(helper, new MatchCommand(MatchCommandKind.UseClassAbility, monster.Id,
                value: (int)ClassAbilityKind.WizardCharm)), Is.True);
            Assert.That(monster.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(deck.Cards.Count(c => c.OwnerId == helper && c.Zone == CardZone.InHand), Is.EqualTo(1));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(ownerHand + treasures - 1));
        }

        [Test]
        public void WanderingMonster_AddsSecondMonsterAndSumsPowerLevelsTreasures()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(104, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);

            CardInstance m1 = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            var before = server.CreateClientState(actor).Combat;

            CardInstance wandering = deck.Cards.First(c => c.Definition.SpecialHandlerId == "wandering_monster_add");
            CardInstance m2 = deck.Cards.First(c => c.Id != m1.Id && c.Zone == CardZone.InDeck &&
                c.Definition.Category == CardCategory.Monster && (c.Definition.MonsterData?.MonsterLevel ?? 0) == 4);
            ForceZone(deck, wandering, CardZone.InHand, opponent);
            ForceZone(deck, m2, CardZone.InHand, opponent);

            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, wandering.Id, m2.Id, value: 1)), Is.True);

            var after = server.CreateClientState(actor).Combat;
            Assert.That(wandering.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(m2.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(after.MonsterPower, Is.EqualTo(before.MonsterPower + 4));
            Assert.That(after.Levels, Is.EqualTo(before.Levels + Math.Max(0, m2.Definition.MonsterData.LevelsReward)));
            Assert.That(after.Treasures, Is.EqualTo(before.Treasures + m2.Definition.MonsterData.TreasuresReward));
        }

        [Test]
        public void WizardCharm_MultipleMonsters_CharmsSelectedMonsterAndContinuesCombat()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(105, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);
            MakeWizard(server, deck, actor);
            SetHandCount(deck, actor, 3);

            CardInstance m1 = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2 && (d.MonsterData?.TreasuresReward ?? 0) >= 1);
            CardInstance wandering = deck.Cards.First(c => c.Definition.SpecialHandlerId == "wandering_monster_add");
            CardInstance m2 = deck.Cards.First(c => c.Id != m1.Id && c.Zone == CardZone.InDeck &&
                c.Definition.Category == CardCategory.Monster && (c.Definition.MonsterData?.MonsterLevel ?? 0) == 4 &&
                (c.Definition.MonsterData?.TreasuresReward ?? 0) >= 2);
            ForceZone(deck, wandering, CardZone.InHand, opponent);
            ForceZone(deck, m2, CardZone.InHand, opponent);
            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, wandering.Id, m2.Id, value: 1)), Is.True);

            int levelBefore = server.GetPlayerLevel(actor).Value;
            int m2Treasures = m2.Definition.MonsterData.TreasuresReward;
            CardInstance[] initialHand = deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray();

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, m2.Id,
                value: (int)ClassAbilityKind.WizardCharm)), Is.True);

            Assert.That(m2.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(m1.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(initialHand.All(c => c.Zone == CardZone.InDiscard), Is.True);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(levelBefore));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(m2Treasures));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(m1.Definition.MonsterData.MonsterLevel));
        }

        [Test]
        public void WizardCharm_WithMateOrMommy_CharmsOneAndContinuesCombat()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(106, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opponent = Seats.First(s => s != actor);
            MakeWizard(server, deck, actor);
            SetHandCount(deck, actor, 3);

            CardInstance m1 = StartCombatWith(server, deck, d =>
                d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            CardInstance mate = deck.Cards.First(c => c.Definition.SpecialHandlerId == "mate_clone_monster");
            ForceZone(deck, mate, CardZone.InHand, opponent);
            Assert.That(server.TryApplyCommand(opponent, new MatchCommand(MatchCommandKind.PlayCombatCard, mate.Id, value: 1)), Is.True);

            int levelBefore = server.GetPlayerLevel(actor).Value;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, mate.Id,
                value: (int)ClassAbilityKind.WizardCharm)), Is.True);

            Assert.That(mate.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(m1.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(levelBefore));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(2));
        }

        [Test]
        public void WizardFlight_CapsAtThreeDiscardsPerCombat()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(107, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            MakeWizard(server, deck, actor);
            SetHandCount(deck, actor, 4);

            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            var encounter = server.CreateClientState(actor).Combat;
            Assert.That(server.TryChooseCombatEscape(actor, encounter.EncounterId), Is.True);
            CardInstance[] hand = deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray();
            int baseEscape = server.CreateClientState(actor).Combat.EscapeModifier;

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, hand[0].Id, value: (int)ClassAbilityKind.WizardFlight)), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, hand[1].Id, value: (int)ClassAbilityKind.WizardFlight)), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, hand[2].Id, value: (int)ClassAbilityKind.WizardFlight)), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, hand[3].Id, value: (int)ClassAbilityKind.WizardFlight)), Is.False);

            Assert.That(server.CreateClientState(actor).Combat.EscapeModifier, Is.EqualTo(baseEscape + 3));
            Assert.That(hand[3].Zone, Is.EqualTo(CardZone.InHand));
        }
    }
}
