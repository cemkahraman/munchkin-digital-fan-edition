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
    public sealed class P4ClassRaceCurseTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly PlayerId Host = new PlayerId(1);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 24);
            public double ElapsedMillisecondsSince(long since) => CurrentTicks - since;
        }

        private static MatchServer Start(bool bots = false, Clock clock = null)
        {
            var server = clock == null ? LobbySessionStateTests.CreateServer() :
                new MatchServer(Host, new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)),
                    clock, clock, new DomainEventBus());
            for (int i = 2; i <= 4; i++)
            {
                if (bots) Assert.That(server.Lobby.TryAddBot(Host, new PlayerId(i), "Bot " + i, LobbyGender.Female), Is.True);
                else Assert.That(server.Lobby.TryJoin(new PlayerId(i)), Is.True);
            }
            Assert.That(server.Lobby.TrySetRules(Host, new[] { "base_game", "unnatural_axe" }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, bots ? new[] { Host } : Enumerable.Range(1, 4).Select(i => new PlayerId(i)).ToArray());
            Assert.That(server.TryStartPrepared(Host, 23), Is.True);
            return server;
        }

        private static CardDeckEngine Deck(MatchServer server) => (CardDeckEngine)typeof(MatchServer).GetField("_deck", Private).GetValue(server);
        private static CharacterState Character(MatchServer server, PlayerId id) =>
            ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", Private).GetValue(server))[id];
        private static CardInstance Card(MatchServer server, string id, bool unused = false) =>
            Deck(server).Cards.First(card => card.Definition.CardId == id && (!unused || card.Zone != CardZone.Equipped));

        private static void Put(MatchServer server, CardInstance card, CardZone zone, PlayerId? owner, CardDefinition definition = null)
        {
            var pile = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(Deck(server));
            ((List<CardInstance>)pile.GetType().GetField("_deck", Private).GetValue(pile)).Remove(card);
            ((List<CardInstance>)pile.GetType().GetField("_discard", Private).GetValue(pile)).Remove(card);
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { zone, owner, definition ?? card.Definition });
        }

        private static CardInstance Give(MatchServer server, string id, CardZone zone, PlayerId owner, bool unused = false)
        {
            var card = Card(server, id, unused);
            Put(server, card, zone, owner);
            return card;
        }

        private static void Fight(MatchServer server, string monsterId = "base_plutonium_dragon")
        {
            var monster = Card(server, monsterId);
            Put(server, monster, CardZone.InCombat, null);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            var transition = typeof(TurnStateMachine).GetMethod("Transition", Private);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor }), Is.True);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.CombatSubflow }), Is.True);
        }

        [Test]
        public void CasterChoosesTheSmallTableItemAndInvalidOrAmbiguousChoicesSpendNothing()
        {
            using var server = Start();
            var victim = new PlayerId(2);
            var first = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            var second = Give(server, "base_helm_of_courage", CardZone.InBackpack, victim);
            var curse = Give(server, "base_lose_a_small_item", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim), Is.False, "Multiple legal targets require the caster's choice.");
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim, curse.Id), Is.False);
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(first.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim, second.Id), Is.True);
            Assert.That(first.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(second.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [TestCase(CardZone.Equipped, false, 5)]
        [TestCase(CardZone.InBackpack, false, 4)]
        [TestCase(CardZone.Equipped, true, 4)]
        public void OnlyActiveUncursedTinfoilBlocksPlayerOriginCurse(CardZone zone, bool cursed, int expectedLevel)
        {
            using var server = Start();
            var victim = new PlayerId(2);
            Character(server, victim).SetResolvedLevel(5);
            var hat = Give(server, "db_tinfoil_hat", zone, victim);
            if (cursed) Assert.That(server.TryApplyCursedThingy(hat.Id), Is.True);
            var curse = Give(server, "base_lose_a_level", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim), Is.True);
            Assert.That(Character(server, victim).Level, Is.EqualTo(expectedLevel));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void DoorOriginPassesTinfoilProtection()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            Character(server, actor).SetResolvedLevel(5);
            Give(server, "db_tinfoil_hat", CardZone.Equipped, actor);
            var curse = Card(server, "base_lose_a_level");
            Put(server, curse, CardZone.RevealedOnTable, null);
            typeof(MatchServer).GetField("_revealedDoor", Private).SetValue(server, (CardInstanceId?)curse.Id);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            Assert.That(server.TryResolveRevealedDoor(actor), Is.True);
            Assert.That(Character(server, actor).Level, Is.EqualTo(4));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OrcDecidesBeforeTheChosenItemIsDestroyed(bool pay)
        {
            using var server = Start();
            var victim = new PlayerId(2);
            Give(server, "db_orc", CardZone.Equipped, victim);
            Character(server, victim).SetResolvedLevel(3);
            var item = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            var curse = Give(server, "base_lose_a_small_item", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim, item.Id), Is.True);
            var pending = server.CreateClientState(victim).PendingOrcCurse;
            Assert.That(pending, Is.Not.Null);
            Assert.That(item.Zone, Is.EqualTo(CardZone.Equipped), "Announcing a curse must not apply it before the target decides.");
            Assert.That(server.TryResolveOrcCurse(victim, pay, pending.Revision + 1), Is.False);
            Assert.That(server.TryResolveOrcCurse(Host, pay, pending.Revision), Is.False);
            Assert.That(server.TryResolveOrcCurse(victim, pay, pending.Revision), Is.True);
            Assert.That(server.IsOrcCursePending, Is.False);
            Assert.That(Character(server, victim).Level, Is.EqualTo(pay ? 2 : 3));
            Assert.That(item.Zone, Is.EqualTo(pay ? CardZone.Equipped : CardZone.InDiscard));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.TryResolveOrcCurse(victim, pay, pending.Revision), Is.False);
        }

        [Test]
        public void LevelOneOrcCannotPayAndProtectedOrcDoesNotNeedToPay()
        {
            using var server = Start();
            var victim = new PlayerId(2);
            Give(server, "db_orc", CardZone.Equipped, victim);
            var item = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            var curse = Give(server, "base_lose_a_small_item", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim, item.Id), Is.True);
            Assert.That(server.IsOrcCursePending, Is.False);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InDiscard));
            Character(server, victim).SetResolvedLevel(3);
            Give(server, "db_tinfoil_hat", CardZone.Equipped, victim);
            var levelCurse = Give(server, "base_lose_a_level", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, levelCurse.Id, victim), Is.True);
            Assert.That(server.IsOrcCursePending, Is.False);
            Assert.That(Character(server, victim).Level, Is.EqualTo(3));
        }

        [Test]
        public void HalflingDoublesOneSelectedSaleItemOnlyOnceInItsTurn()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            Give(server, "base_halfling", CardZone.Equipped, actor);
            var eligible = new[] { Card(server, "db_coat_of_arms"), Card(server, "base_horny_helmet") };
            Assert.That(eligible.Length, Is.EqualTo(2));
            foreach (var item in eligible) Put(server, item, CardZone.InHand, actor);
            Assert.That(server.CanUseHalflingSale(actor), Is.True);
            Assert.That(server.TrySellItems(actor, new[] { eligible[0].Id }, eligible[1].Id), Is.False);
            Assert.That(server.TrySellItems(actor, new[] { eligible[0].Id }, eligible[0].Id), Is.True);
            Assert.That(Character(server, actor).Level, Is.EqualTo(2));
            Assert.That(server.CanUseHalflingSale(actor), Is.False);
            Assert.That(server.TrySellItems(actor, new[] { eligible[1].Id }, eligible[1].Id), Is.False);
            Assert.That(eligible[1].Zone, Is.EqualTo(CardZone.InHand));
        }

        [Test]
        public void EachFightingWarriorHasItsOwnThreeCardBudget()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            var helper = server.Lobby.Seats.First(seat => seat.Id != actor).Id;
            Give(server, "base_warrior", CardZone.Equipped, actor, unused: true);
            Give(server, "base_warrior", CardZone.Equipped, helper, unused: true);
            Fight(server);
            Assert.That(server.TryOfferCombatHelp(actor, helper, 0), Is.True);
            Assert.That(server.TryRespondCombatHelp(helper, true), Is.True);
            int before = server.CreateClientState(actor).Combat.PlayerPower;
            foreach (var fighter in new[] { actor, helper })
            {
                var hand = Deck(server).Cards.Where(card => card.OwnerId == fighter && card.Zone == CardZone.InHand).Take(4).ToArray();
                Assert.That(hand.Length, Is.EqualTo(4));
                for (int i = 0; i < 3; i++)
                    Assert.That(server.TryUseClassAbility(fighter, ClassAbilityKind.WarriorBerserk, hand[i].Id), Is.True);
                Assert.That(server.TryUseClassAbility(fighter, ClassAbilityKind.WarriorBerserk, hand[3].Id), Is.False);
            }
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(before + 6));
        }

        [Test]
        public void TwoDifferentThievesMayBackstabTheSameFighterOnceEach()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            var thieves = server.Lobby.Seats.Where(seat => seat.Id != actor).Take(2).Select(seat => seat.Id).ToArray();
            foreach (var thief in thieves) Give(server, "base_thief", CardZone.Equipped, thief, unused: true);
            Fight(server);
            int before = server.CreateClientState(actor).Combat.PlayerPower;
            foreach (var thief in thieves)
            {
                var hand = Deck(server).Cards.Where(card => card.OwnerId == thief && card.Zone == CardZone.InHand).Take(2).ToArray();
                Assert.That(server.TryUseClassAbility(thief, ClassAbilityKind.ThiefBackstab, hand[0].Id, actor), Is.True);
                Assert.That(server.TryUseClassAbility(thief, ClassAbilityKind.ThiefBackstab, hand[1].Id, actor), Is.False);
            }
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(before - 4));
        }

        [Test]
        public void HalfBreedDoesNotEraseClassOrGenderMonsterModifiers()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            Give(server, "base_dwarf", CardZone.Equipped, actor);
            Give(server, "base_wizard", CardZone.Equipped, actor);
            Give(server, "base_half_breed", CardZone.Equipped, actor);
            var monster = Card(server, "base_plutonium_dragon");
            var definition = new CardDefinition("p4_identity_monster", "base_game", CardDeckType.Door, CardCategory.Monster,
                bonus: new CardBonus(conditionalBonuses: new[] {
                    new CardConditionalBonus("race", "dwarf", 6), new CardConditionalBonus("class", "wizard", -3),
                    new CardConditionalBonus("gender", "female", 2) }),
                monsterData: new CardMonsterData(10, 1, 1, 0, false, null, "", false, null));
            Put(server, monster, CardZone.InCombat, null, definition);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(9));
        }

        [Test]
        public void LevelOneThiefRejectionDoesNotSpendItsPaymentCard()
        {
            using var server = Start();
            var thief = server.ActiveTurnPlayer.Value;
            var victim = server.Lobby.Seats.First(seat => seat.Id != thief).Id;
            Give(server, "base_thief", CardZone.Equipped, thief);
            var item = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            var payment = Deck(server).Cards.First(card => card.OwnerId == thief && card.Zone == CardZone.InHand);
            Assert.That(server.TryUseClassAbility(thief, ClassAbilityKind.ThiefSteal, payment.Id, otherCard: item.Id), Is.False);
            Assert.That(payment.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(item.OwnerId, Is.EqualTo(victim));
            Assert.That(Character(server, thief).Level, Is.EqualTo(1));
        }

        [Test]
        public void OneWishingRingRemovesOnlyTheChosenCurse()
        {
            using var server = Start();
            var victim = server.ActiveTurnPlayer.Value;
            var caster = server.Lobby.Seats.First(seat => seat.Id != victim).Id;
            var chicken = Give(server, "base_chicken_on_your_head", CardZone.InHand, caster);
            var mirror = Give(server, "base_malign_mirror", CardZone.InHand, caster);
            Assert.That(server.TryPlayCurse(caster, chicken.Id, victim), Is.True);
            Assert.That(server.TryPlayCurse(caster, mirror.Id, victim), Is.True);
            var ring = Give(server, "base_wishing_ring", CardZone.InHand, victim);
            Assert.That(server.TryPlaySpecialCard(victim, ring.Id, target: victim,
                value: (int)ActiveCurseFlags.ChickenOnHead), Is.True);
            var flags = server.CreateClientState(victim).Seats.Single(seat => seat.Id == victim).ActiveCurses;
            Assert.That(flags.HasFlag(ActiveCurseFlags.ChickenOnHead), Is.False);
            Assert.That(flags.HasFlag(ActiveCurseFlags.MalignMirror), Is.True);
            Assert.That(ring.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SuccessfulTheftCanTakeCursedOrHirelingCarriedSmallEquipment(bool hirelingCarried)
        {
            using var server = Start();
            var thief = server.ActiveTurnPlayer.Value;
            var victim = server.Lobby.Seats.First(seat => seat.Id != thief).Id;
            Give(server, "base_thief", CardZone.Equipped, thief);
            var item = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            CardInstance hireling = null;
            if (hirelingCarried)
            {
                hireling = Give(server, "base_hireling", CardZone.InHand, victim);
                var controller = (HirelingController)typeof(MatchServer).GetField("_hirelings", Private).GetValue(server);
                Assert.That(controller.TryPlay(victim, hireling.Id, true, false), Is.True);
                Assert.That(controller.TryCarry(victim, item.Id, true, false), Is.True);
            }
            else Assert.That(server.TryApplyCursedThingy(item.Id), Is.True);

            // A fixed match seed exercises the normal authority dice; failed attempts pay their real cost.
            var payments = Deck(server).Cards.Where(card => card.OwnerId == thief && card.Zone == CardZone.InHand).ToArray();
            foreach (var payment in payments)
            {
                Character(server, thief).SetResolvedLevel(2);
                Assert.That(server.TryUseClassAbility(thief, ClassAbilityKind.ThiefSteal, payment.Id, otherCard: item.Id), Is.True);
                if (item.OwnerId == thief) break;
                Assert.That(Character(server, thief).Level, Is.EqualTo(1));
            }
            Assert.That(item.OwnerId, Is.EqualTo(thief));
            Assert.That(item.Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(server.HasCursedThingy(item.Id), Is.False);
            if (hirelingCarried) Assert.That(hireling.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void HelperIdentityModifiersApplyOnceEvenWhenBothFightersShareTheTrait()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            var helper = server.Lobby.Seats.First(seat => seat.Id != actor).Id;
            Give(server, "base_dwarf", CardZone.Equipped, actor, unused: true);
            Give(server, "base_dwarf", CardZone.Equipped, helper, unused: true);
            Give(server, "base_wizard", CardZone.Equipped, helper);
            var monster = Card(server, "base_plutonium_dragon");
            var definition = new CardDefinition("p4_helper_identity_monster", "base_game", CardDeckType.Door, CardCategory.Monster,
                bonus: new CardBonus(conditionalBonuses: new[] {
                    new CardConditionalBonus("race", "dwarf", 6), new CardConditionalBonus("class", "wizard", -3) }),
                monsterData: new CardMonsterData(10, 1, 1, 0, false, null, "", false, null));
            Put(server, monster, CardZone.InCombat, null, definition);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            Assert.That(server.TryOfferCombatHelp(actor, helper, 0), Is.True);
            Assert.That(server.TryRespondCombatHelp(helper, true), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(13));
        }

        [Test]
        public void BotOrcAcceptsItsPendingCurseWithoutStallingTheMatch()
        {
            using var server = Start(bots: true);
            var victim = new PlayerId(2);
            Give(server, "db_orc", CardZone.Equipped, victim);
            Character(server, victim).SetResolvedLevel(3);
            var item = Give(server, "base_boots_of_butt_kicking", CardZone.Equipped, victim);
            var curse = Give(server, "base_lose_a_small_item", CardZone.InHand, Host);
            Assert.That(server.TryPlayCurse(Host, curse.Id, victim, item.Id), Is.True);
            Assert.That(server.IsOrcCursePending, Is.True);
            Assert.That(server.AdvanceCombat(), Is.True);
            Assert.That(server.IsOrcCursePending, Is.False);
            Assert.That(item.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(Character(server, victim).Level, Is.EqualTo(3));
        }

        [Test]
        public void EscapeClockDoesNotRunWhileOrcChoosesWhetherToPay()
        {
            var clock = new Clock();
            using var server = Start(clock: clock);
            var actor = server.ActiveTurnPlayer.Value;
            var caster = server.Lobby.Seats.First(seat => seat.Id != actor).Id;
            Give(server, "db_orc", CardZone.Equipped, actor);
            Character(server, actor).SetResolvedLevel(3);
            Fight(server);
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(server.TryChooseCombatEscape(actor, combat.EncounterId), Is.True);
            clock.CurrentTicks += 1000;
            long before = server.EscapeRemainingMilliseconds;
            var curse = Give(server, "base_lose_a_level", CardZone.InHand, caster);
            Assert.That(server.TryPlayCurse(caster, curse.Id, actor), Is.True);
            clock.CurrentTicks += 60000;
            Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(before));
            var pending = server.CreateClientState(actor).PendingOrcCurse;
            Assert.That(server.TryResolveOrcCurse(actor, true, pending.Revision), Is.True);
            Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(before));
        }

        [Test]
        public void SupportingWizardCanCharmUsingItsOwnWholeHandWithoutGainingLevels()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            var helper = server.Lobby.Seats.First(seat => seat.Id != actor).Id;
            Give(server, "base_wizard", CardZone.Equipped, helper);
            Fight(server);
            Assert.That(server.TryOfferCombatHelp(actor, helper, 0), Is.True);
            Assert.That(server.TryRespondCombatHelp(helper, true), Is.True);
            int ownerHand = Deck(server).Cards.Count(card => card.OwnerId == actor && card.Zone == CardZone.InHand);
            int reward = server.CreateClientState(actor).Combat.Treasures;
            Assert.That(server.TryUseClassAbility(helper, ClassAbilityKind.WizardCharm, default), Is.True);
            Assert.That(Deck(server).Cards.Count(card => card.OwnerId == helper && card.Zone == CardZone.InHand), Is.Zero);
            Assert.That(Deck(server).Cards.Count(card => card.OwnerId == actor && card.Zone == CardZone.InHand), Is.EqualTo(ownerHand + reward));
            Assert.That(Character(server, actor).Level, Is.EqualTo(1));
            Assert.That(Character(server, helper).Level, Is.EqualTo(1));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void SingleClassSuperMunchkinIgnoresOnlyClassDisadvantages()
        {
            using var server = Start();
            var actor = server.ActiveTurnPlayer.Value;
            Give(server, "base_wizard", CardZone.Equipped, actor);
            Give(server, "base_super_munchkin", CardZone.Equipped, actor);
            var monster = Card(server, "base_plutonium_dragon");
            var definition = new CardDefinition("p4_super_munchkin_monster", "base_game", CardDeckType.Door, CardCategory.Monster,
                bonus: new CardBonus(conditionalBonuses: new[] {
                    new CardConditionalBonus("class", "wizard", 6), new CardConditionalBonus("gender", "female", 2) }),
                monsterData: new CardMonsterData(10, 1, 1, 0, false, null, "", false, null));
            Put(server, monster, CardZone.InCombat, null, definition);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(server);
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(12));
        }
    }
}
