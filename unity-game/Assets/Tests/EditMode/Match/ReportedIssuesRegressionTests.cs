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
    public sealed class ReportedIssuesRegressionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly PlayerId P1 = new PlayerId(1);
        private static readonly PlayerId P2 = new PlayerId(2);
        private static readonly PlayerId P3 = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; } = 10000;
            public DateTime UtcNow => new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
            public double ElapsedMillisecondsSince(long since) => CurrentTicks - since;
        }

        private static MatchServer Start(bool bots = false, Clock clock = null, ulong seed = 42)
        {
            var server = new MatchServer(P1,
                new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)),
                clock ?? new Clock(), clock ?? new Clock(), new DomainEventBus());
            if (bots)
            {
                Assert.That(server.Lobby.TryAddBot(P1, P2, "Bot 2", LobbyGender.Male), Is.True);
                Assert.That(server.Lobby.TryAddBot(P1, P3, "Bot 3", LobbyGender.Female), Is.True);
                Assert.That(server.Lobby.TrySetRules(P1, new[] { "base_game", "unnatural_axe" }, false), Is.True);
                LobbySessionStateTests.Ready(server.Lobby, new[] { P1 });
            }
            else
            {
                Assert.That(server.Lobby.TryJoin(P2), Is.True);
                Assert.That(server.Lobby.TryJoin(P3), Is.True);
                Assert.That(server.Lobby.TrySetRules(P1, new[] { "base_game", "unnatural_axe" }, false), Is.True);
                LobbySessionStateTests.Ready(server.Lobby, new[] { P1, P2, P3 });
            }
            Assert.That(server.TryStartPrepared(P1, seed), Is.True);
            return server;
        }

        private static CardDeckEngine Deck(MatchServer s) => (CardDeckEngine)typeof(MatchServer).GetField("_deck", Private).GetValue(s);
        private static TurnStateMachine Turn(MatchServer s) => (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(s);
        private static CharacterState Char(MatchServer s, PlayerId id) =>
            ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", Private).GetValue(s))[id];
        private static CardInstance Card(MatchServer s, string id, bool unused = false) =>
            Deck(s).Cards.First(c => c.Definition.CardId == id && (!unused || c.Zone != CardZone.Equipped));

        private static void Put(MatchServer s, CardInstance card, CardZone zone, PlayerId? owner)
        {
            var pile = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(Deck(s));
            ((List<CardInstance>)pile.GetType().GetField("_deck", Private).GetValue(pile)).Remove(card);
            ((List<CardInstance>)pile.GetType().GetField("_discard", Private).GetValue(pile)).Remove(card);
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { zone, owner, card.Definition });
        }

        private static void EnterKickDoorCombat(MatchServer s, string monsterId)
        {
            var monster = Card(s, monsterId);
            Put(s, monster, CardZone.InCombat, null);
            var turn = Turn(s);
            var transition = typeof(TurnStateMachine).GetMethod("Transition", Private);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor }), Is.True);
            Assert.That((bool)transition.Invoke(turn, new object[] { TurnPhase.CombatSubflow }), Is.True);
            typeof(MatchServer).GetField("_combatStartedFromKickDoor", Private).SetValue(s, true);
        }

        [Test]
        public void NonPursuingMonsterFromKickDoorReturnsToLootOrTrouble()
        {
            using var server = Start();
            PlayerId actor = server.ActiveTurnPlayer.Value;
            Char(server, actor).SetResolvedLevel(2);
            EnterKickDoorCombat(server, "base_plutonium_dragon");
            Assert.That(server.TryUseClassAbility(actor, ClassAbilityKind.MonsterSpecialAction, default), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));
            Assert.That(server.TryLootTheRoom(actor), Is.True);
        }

        [Test]
        public void HoardAutoPlaysAndDrawsThreeClosedTreasuresWhenDrawn()
        {
            using var server = Start();
            var deck = Deck(server);
            var hoard = Card(server, "base_hoard");
            int beforeHand = deck.Cards.Count(c => c.OwnerId == P2 && c.Zone == CardZone.InHand);
            Put(server, hoard, CardZone.InDiscard, null);
            // Move into hand via event-producing TryMove so auto-hoard fires.
            Assert.That(deck.TryMove(hoard.Id, CardZone.InHand, P2), Is.True);
            typeof(MatchServer).GetMethod("ProcessAutoHoards", Private).Invoke(server, null);
            Assert.That(hoard.Zone, Is.EqualTo(CardZone.InDiscard));
            int afterHand = deck.Cards.Count(c => c.OwnerId == P2 && c.Zone == CardZone.InHand);
            Assert.That(afterHand, Is.EqualTo(beforeHand + 3));
        }

        [Test]
        public void CursedCoatOfArmsDropsHandCapacityAndTriggersHandChoice()
        {
            using var server = Start();
            var coat = Card(server, "db_coat_of_arms");
            Put(server, coat, CardZone.Equipped, P1);
            var oneHand = Deck(server).Cards.Where(c => c.Definition.Category == CardCategory.Equipment &&
                c.Definition.Slot == CardSlot.Hand1 && !c.Definition.IsBig).Take(3).ToArray();
            foreach (var h in oneHand) Put(server, h, CardZone.Equipped, P1);

            Assert.That(server.TryApplyCursedThingy(coat.Id), Is.True);
            var equip = (CharacterEquipmentService)typeof(MatchServer).GetField("_equipment", Private).GetValue(server);
            Assert.That(equip.NeedsHandChoice(Char(server, P1)), Is.True);
        }

        [Test]
        public void DwarfWithMultipleBigItemsCanUnequipAndAutoSwap()
        {
            using var server = Start();
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var dwarf = Card(server, "base_dwarf");
            Put(server, dwarf, CardZone.Equipped, actor);
            var bigs = Deck(server).Cards.Where(c => c.Definition.Category == CardCategory.Equipment &&
                c.Definition.IsBig && c.Definition.Restrictions.AllowedRaces.Count == 0 &&
                c.Definition.Restrictions.AllowedClasses.Count == 0 &&
                c.Definition.Restrictions.RequiredGender == null).Take(2).ToArray();
            Put(server, bigs[0], CardZone.Equipped, actor);
            Put(server, bigs[1], CardZone.Equipped, actor);

            Assert.That(server.TryStowEquipment(actor, bigs[0].Id), Is.True);
            Assert.That(bigs[0].Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(server.TryEquipItem(actor, bigs[0].Id), Is.True);
            Assert.That(bigs[0].Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void DeathLootingRevealsCorpseCardsOnTableAndBlocksNoCorpseLooting()
        {
            using var server = Start();
            var lootItem = Card(server, "base_boots_of_butt_kicking");
            Put(server, lootItem, CardZone.Equipped, P2);
            EnterKickDoorCombat(server, "base_plutonium_dragon");
            Assert.That(server.TryResolveCombatDeaths(new[] { new DeathLootCasualty(P2, noCorpseLooting: false) }), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.DeathLooting));
            Assert.That(lootItem.Zone, Is.EqualTo(CardZone.RevealedOnTable));
            var state = server.CreateClientState(P1);
            Assert.That(state.DeathLootVictim, Is.EqualTo(P2));
            Assert.That(state.DeathLootPicker.HasValue, Is.True);
        }

        [Test]
        public void ExtraTreasureSplitOpensWhenSecondMonsterAddedAfterAgreement()
        {
            using var server = Start();
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId[] others = new[] { P1, P2, P3 }.Where(id => id != actor).ToArray();
            PlayerId helper = others[0];
            PlayerId spoiler = others[1];
            Char(server, actor).SetResolvedLevel(9);
            Char(server, helper).SetResolvedLevel(9);
            EnterKickDoorCombat(server, "base_lame_goblin");
            Assert.That(server.TryOfferCombatHelp(actor, helper, 1), Is.True);
            Assert.That(server.TryRespondCombatHelp(helper, true), Is.True);

            var wm = Card(server, "base_wandering_monster");
            var extraMonster = Card(server, "base_bigfoot");
            Put(server, wm, CardZone.InHand, spoiler);
            Put(server, extraMonster, CardZone.InHand, spoiler);
            Assert.That(server.TryPlayCombatCard(spoiler, wm.Id, 1, extraMonster.Id), Is.True);

            var combat = server.CreateClientState(actor).Combat;
            Assert.That(server.TryChooseCombatVictory(actor, combat.EncounterId), Is.True);
            Assert.That(server.TryRespondCombatVictory(spoiler, false), Is.True);

            var split = server.CreateClientState(actor).PendingExtraSplit;
            Assert.That(split, Is.Not.Null);
            Assert.That(split.ExtraTreasures, Is.GreaterThan(0));
            Assert.That(server.TryProposeExtraTreasureSplit(actor, 1, split.Revision), Is.True);
            split = server.CreateClientState(actor).PendingExtraSplit;
            Assert.That(server.TryRespondExtraTreasureSplit(helper, true, split.Revision), Is.True);
            Assert.That(server.CreateClientState(actor).PendingExtraSplit, Is.Null);
        }

        [Test]
        public void WishingRingCanCancelIncomingLoseSmallItemCurse()
        {
            using var server = Start();
            var small = Card(server, "base_boots_of_butt_kicking");
            var curse = Card(server, "base_lose_a_small_item");
            var ring = Card(server, "base_wishing_ring");
            Put(server, small, CardZone.Equipped, P2);
            Put(server, curse, CardZone.InHand, P1);
            Put(server, ring, CardZone.InHand, P2);

            Assert.That(server.TryPlayCurse(P1, curse.Id, P2, small.Id), Is.True);
            Assert.That(server.IsOrcCursePending, Is.True);
            Assert.That(server.TryPlaySpecialCard(P2, ring.Id), Is.True);
            Assert.That(server.IsOrcCursePending, Is.False);
            Assert.That(small.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(ring.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void KingTutEscapeCostsTwoLevelsAboveLevelThree()
        {
            var clock = new Clock();
            using var server = Start(clock: clock);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            Char(server, actor).SetResolvedLevel(5);
            EnterKickDoorCombat(server, "base_king_tut");
            var combat = server.CreateClientState(actor).Combat;
            Assert.That(server.TryChooseCombatEscape(actor, combat.EncounterId), Is.True);
            // Force a high die so the player escapes.
            typeof(MatchServer).GetMethod("SetCombatStage", Private).Invoke(server,
                new object[] { CombatStage.EscapeWindow, (int?)6, "test" });
            clock.CurrentTicks += 11000;
            Assert.That(server.AdvanceCombat(), Is.True);
            Assert.That(Char(server, actor).Level, Is.EqualTo(3));
        }

        [Test]
        public void NecrophobiaAutoEscapesWhenUndeadMonsterEntersCombat()
        {
            using var server = Start();
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId caster = actor == P1 ? P2 : P1;
            var necro = Card(server, "db_necrophobia");
            Put(server, necro, CardZone.InHand, caster);
            Assert.That(server.TryPlayCurse(caster, necro.Id, actor), Is.True);
            // Resolve pending ring window if any.
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(actor, false, server.CreateClientState(actor).PendingOrcCurse.Revision), Is.True);

            EnterKickDoorCombat(server, "base_undead_horse");
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));
        }

        [Test]
        public void IncomeTaxLetsPlayerChooseWhichItemToSacrifice()
        {
            using var server = Start();
            var low = Card(server, "base_boots_of_butt_kicking");
            var high = Card(server, "base_chainsaw_of_bloody_dismemberment");
            Put(server, low, CardZone.Equipped, P1);
            Put(server, high, CardZone.Equipped, P1);
            var tax = Card(server, "base_income_tax");
            Put(server, tax, CardZone.InHand, P2);
            Assert.That(server.TryPlayCurse(P2, tax.Id, P1, low.Id), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(P1, false, server.CreateClientState(P1).PendingOrcCurse.Revision), Is.True);
            Assert.That(low.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(high.Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void ThiefCanUseLoadedDieOnStealRoll()
        {
            using var server = Start();
            Char(server, P1).SetResolvedLevel(3);
            Put(server, Card(server, "base_thief"), CardZone.Equipped, P1);
            var targetItem = Card(server, "base_boots_of_butt_kicking");
            Put(server, targetItem, CardZone.Equipped, P2);
            var dieCard = Card(server, "base_loaded_die");
            var discard = Deck(server).Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.CardId != "base_loaded_die");
            Put(server, dieCard, CardZone.InHand, P1);
            Put(server, discard, CardZone.InHand, P1);

            Assert.That(server.TryUseClassAbility(P1, ClassAbilityKind.ThiefSteal, discard.Id, otherCard: targetItem.Id), Is.True);
            var pending = server.CreateClientState(P1).PendingThiefRoll;
            Assert.That(pending, Is.Not.Null);
            Assert.That(server.TryResolveThiefRoll(P1, dieCard.Id, 6, pending.Revision), Is.True);
            Assert.That(server.CreateClientState(P1).PendingThiefRoll, Is.Null);
            Assert.That(targetItem.OwnerId, Is.EqualTo(P1));
            Assert.That(dieCard.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void VoteForBotHandsOverImmediatelyWhenMajorityReached()
        {
            var clock = new Clock();
            using var server = Start(clock: clock);
            Assert.That(server.NotifySeatDisconnected(P3), Is.True);
            for (int i = 0; i < 10; i++)
            {
                clock.CurrentTicks += 6100;
                server.RecordHeartbeat(P1);
                server.RecordHeartbeat(P2);
                server.UpdateConnections();
            }
            Assert.That(server.HasReconnectVote(P3), Is.True);
            Assert.That(server.VoteForBot(P3, P1, true), Is.True);
            Assert.That(server.VoteForBot(P3, P2, true), Is.True);
            Assert.That(server.GetSeatControl(P3), Is.EqualTo(SeatControl.TempBotControlled));
        }
    }
}
