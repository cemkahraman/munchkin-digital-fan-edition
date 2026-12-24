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
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class P5EscapeSessionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly PlayerId Host = new PlayerId(1);
        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 24);
            public double ElapsedMillisecondsSince(long since) => CurrentTicks - since;
        }
        private static MatchServer Start(Clock clock = null, ulong seed = 23)
        {
            clock ??= new Clock();
            var server = new MatchServer(Host, new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath)), clock, clock, new DomainEventBus());
            Assert.That(server.Lobby.TryJoin(new PlayerId(2)), Is.True);
            Assert.That(server.Lobby.TryJoin(new PlayerId(3)), Is.True);
            Assert.That(server.Lobby.TrySetRules(Host, new[] { "base_game", "unnatural_axe" }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host, new PlayerId(2), new PlayerId(3));
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }
        private static CardDeckEngine Deck(MatchServer s) => (CardDeckEngine)typeof(MatchServer).GetField("_deck", Private).GetValue(s);
        private static CharacterState Character(MatchServer s, PlayerId p) => ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", Private).GetValue(s))[p];
        private static CardInstance Give(MatchServer server, string id, CardZone zone, PlayerId? owner)
        {
            CardInstance card = Deck(server).Cards.First(c => c.Definition.CardId == id);
            var pile = typeof(CardDeckEngine).GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure", Private).GetValue(Deck(server));
            ((List<CardInstance>)pile.GetType().GetField("_deck", Private).GetValue(pile)).Remove(card);
            ((List<CardInstance>)pile.GetType().GetField("_discard", Private).GetValue(pile)).Remove(card);
            typeof(CardInstance).GetMethod("Move", Private).Invoke(card, new object[] { zone, owner, card.Definition });
            return card;
        }
        private static CombatState State(MatchServer s) => s.CreateClientState(s.ActiveTurnPlayer.Value).Combat;
        private static void Fight(MatchServer s, string monster, PlayerId? helper = null, bool mate = false)
        {
            Give(s, monster, CardZone.InCombat, null);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", Private).GetValue(s);
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine).GetMethod("Transition", Private).Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            if (helper.HasValue)
            {
                typeof(MatchServer).GetField("_combatHelper", Private).SetValue(s, helper);
                typeof(MatchServer).GetMethod("BeginSingleCombat", Private).Invoke(s, new object[] { true });
            }
            if (mate)
            {
                CardInstance copy = Give(s, "base_mate", CardZone.InHand, s.ActiveTurnPlayer);
                Assert.That(s.TryPlayCombatCard(s.ActiveTurnPlayer.Value, copy.Id, 0), Is.True);
            }
        }
        private static void BeginEscape(MatchServer s) => typeof(MatchServer).GetMethod("StartEscapeSequence", Private).Invoke(s, null);
        private static void Die(MatchServer s, int face) => typeof(MatchServer).GetMethod("SetCombatStage", Private).Invoke(s, new object[] { CombatStage.EscapeWindow, face, "" });
        private static void Settle(MatchServer s) => Assert.That((bool)typeof(MatchServer).GetMethod("ResolveEscapeNow", Private).Invoke(s, new object[] { true }), Is.True);

        [Test]
        public void MateHasItsOwnRollAndBadStuffForEachFighter()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Character(s, owner).SetResolvedLevel(5); Character(s, helper).SetResolvedLevel(5);
            Fight(s, "base_undead_horse", helper, mate: true);
            BeginEscape(s);
            var sources = new HashSet<CardInstanceId>();
            for (int i = 0; i < 4; i++)
            {
                CombatState c = State(s);
                Assert.That(c.EscapeCount, Is.EqualTo(4));
                Assert.That(c.EscapeIndex, Is.EqualTo(i));
                Assert.That(c.EscapingPlayer, Is.EqualTo(i < 2 ? owner : helper));
                sources.Add(c.EscapeMonster);
                Die(s, 1); Settle(s);
            }
            Assert.That(sources.Count, Is.EqualTo(2), "The clone source differs from the original monster.");
            Assert.That(Character(s, owner).Level, Is.EqualTo(1));
            Assert.That(Character(s, helper).Level, Is.EqualTo(1));
            Assert.That(State(s).EscapeRolls.Count, Is.EqualTo(4));
            Assert.That(State(s).EscapeRolls.All(r => !r.Escaped), Is.True);
            Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void FailedInvisibilityConsumesOnceAndProtectsOnlyItsFighter()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Character(s, owner).SetResolvedLevel(5); Character(s, helper).SetResolvedLevel(5);
            foreach (var glue in Deck(s).Cards.Where(c => c.Definition.SpecialHandlerId == "flask_of_glue_reroll").ToArray())
                Give(s, glue.Definition.CardId, CardZone.InDiscard, null);
            CardInstance potion = Give(s, "base_invisibility_potion", CardZone.InHand, owner);
            Fight(s, "base_undead_horse", helper, mate: true);
            Assert.That(s.TryPlayCombatCard(owner, potion.Id, 0), Is.False);
            BeginEscape(s); Die(s, 6);
            Assert.That(s.TryPlayCombatCard(owner, potion.Id, 0), Is.False, "A successful die needs no rescue.");
            Die(s, 1);
            Assert.That(s.TryPlayCombatCard(helper, potion.Id, 0), Is.False);
            Assert.That(s.TryPlayCombatCard(owner, potion.Id, 0), Is.True);
            Assert.That(potion.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(State(s).EscapingPlayer, Is.EqualTo(helper));
            Assert.That(State(s).EscapeRolls.Count, Is.EqualTo(2));
            Assert.That(State(s).EscapeRolls.All(r => r.Player == owner && r.Escaped), Is.True);
            while (State(s).Stage == CombatStage.EscapeWindow) { Die(s, 1); Settle(s); }
            Assert.That(Character(s, owner).Level, Is.EqualTo(5));
            Assert.That(Character(s, helper).Level, Is.EqualTo(1));
            Assert.That(s.TryPlayCombatCard(owner, potion.Id, 0), Is.False);
        }

        [Test]
        public void HelperUsesOwnEscapeModifiersAndPaysOwnWizardFlight()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Give(s, "base_elf", CardZone.Equipped, helper);
            Give(s, "base_wizard", CardZone.Equipped, helper);
            CardInstance payment = Give(s, "base_wishing_ring", CardZone.InHand, helper);
            CardInstance loaded = Give(s, "base_loaded_die", CardZone.InHand, owner);
            Fight(s, "base_undead_horse", helper);
            BeginEscape(s); int ownerMod = State(s).EscapeModifier; Die(s, 6); Settle(s);
            Assert.That(State(s).EscapingPlayer, Is.EqualTo(helper));
            Assert.That(State(s).EscapeModifier, Is.EqualTo(ownerMod + 1));
            Assert.That(s.TryModifyEscapeDie(owner, loaded.Id, 6), Is.False);
            Assert.That(loaded.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(s.TryUseClassAbility(helper, ClassAbilityKind.WizardFlight, payment.Id), Is.True);
            Assert.That(payment.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(State(s).EscapeModifier, Is.EqualTo(ownerMod + 2));
        }

        [Test]
        public void LowLevelNonPursuitDoesNotSkipTheFightAndIgnoresFailedEscapeDie()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            Fight(s, "base_plutonium_dragon");
            Assert.That(State(s).Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(s.TryChooseCombatEscape(owner, State(s).EncounterId), Is.True);
            Die(s, 1);
            Assert.That(State(s).EscapeRollSucceeded, Is.True, "Nonpursuit succeeds even though the raw die is below five.");
            Settle(s);
            Assert.That(State(s).Stage, Is.EqualTo(CombatStage.Escaped));
            Assert.That(State(s).EscapeRolls.Single().Escaped, Is.True);
            Assert.That(Character(s, owner).Level, Is.EqualTo(1));
        }

        [Test]
        public void BothFightersDeathResultsEnterOneLootSessionAfterBothRolls()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Character(s, owner).SetResolvedLevel(6); Character(s, helper).SetResolvedLevel(6);
            Fight(s, "base_plutonium_dragon", helper);
            BeginEscape(s); Die(s, 1); Settle(s);
            Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(State(s).EscapingPlayer, Is.EqualTo(helper));
            Die(s, 1); Settle(s);
            Assert.That(State(s).EscapeRolls.Count, Is.EqualTo(2));
            Assert.That(s.IsAwaitingRespawn(owner), Is.True);
            Assert.That(s.IsAwaitingRespawn(helper), Is.True);
            Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.DeathLooting));
        }

        [Test]
        public void OrcHelperMakesRatsLeaveAutomaticallyWithoutLevels()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Give(s, "db_orc", CardZone.Equipped, helper);
            int hand = s.CreateClientState(owner).View.HandCounts[owner];
            CardInstance rats = Deck(s).Cards.First(c => c.Definition.CardId == "db_plague_rats");
            int treasure = rats.Definition.MonsterData.TreasuresReward;
            Fight(s, "db_plague_rats", helper);
            Assert.That(rats.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(State(s).Stage, Is.EqualTo(CombatStage.Won));
            Assert.That(Character(s, owner).Level, Is.EqualTo(1));
            Assert.That(Character(s, helper).Level, Is.EqualTo(1));
            Assert.That(s.CreateClientState(owner).View.HandCounts[owner], Is.EqualTo(hand + treasure));
            Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void GolemPeacefulChoiceRemainsOptionalAndGrantsNoReward()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            int hand = s.CreateClientState(owner).View.HandCounts[owner];
            Fight(s, "base_stoned_golem");
            Assert.That(State(s).Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(s.TryUseClassAbility(owner, ClassAbilityKind.MonsterSpecialAction, default), Is.True);
            Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(Character(s, owner).Level, Is.EqualTo(1));
            Assert.That(s.CreateClientState(owner).View.HandCounts[owner], Is.EqualTo(hand));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SquidzillaPeacefulLowLevelExceptionExcludesElves(bool elf)
        {
            using var s = Start(); PlayerId owner = s.ActiveTurnPlayer.Value;
            if (elf) Give(s, "base_elf", CardZone.Equipped, owner);
            Fight(s, "base_squidzilla");
            Assert.That(State(s).Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(s.TryUseClassAbility(owner, ClassAbilityKind.MonsterSpecialAction, default), Is.EqualTo(!elf));
            if (!elf)
            {
                Assert.That(s.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
                Assert.That(Character(s, owner).Level, Is.EqualTo(1));
            }
            else
            {
                Assert.That(s.TryChooseCombatEscape(owner, State(s).EncounterId), Is.True);
                Die(s, 1); Settle(s);
                Assert.That(State(s).EscapeRolls.Single().Escaped, Is.False, "An Elf is pursued even below level five.");
                Assert.That(s.IsAwaitingRespawn(owner), Is.True);
            }
        }

        [TestCase(6, 4)]
        [TestCase(1, 1)]
        public void WightBrothersTakeTwoLevelsOnSuccessfulEscapeOrAllLevelsWhenCaught(int die, int level)
        {
            using var s = Start(); PlayerId owner = s.ActiveTurnPlayer.Value;
            Character(s, owner).SetResolvedLevel(6);
            Fight(s, "base_wight_brothers"); BeginEscape(s); Die(s, die); Settle(s);
            Assert.That(Character(s, owner).Level, Is.EqualTo(level));
        }

        [Test]
        public void PlagueRatsNonOrcEscapePenaltyIsMinusOneOnly()
        {
            using var s = Start(); PlayerId owner = s.ActiveTurnPlayer.Value;
            Fight(s, "db_plague_rats"); BeginEscape(s);
            Assert.That(State(s).EscapeModifier, Is.EqualTo(-1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LawyersOnlyExchangeTwoExplicitTreasureCardsAndOtherwisePassWithoutRewards(bool exchange)
        {
            using var s = Start(); PlayerId owner = s.ActiveTurnPlayer.Value;
            Give(s, "base_thief", CardZone.Equipped, owner);
            CardInstance first = Give(s, "base_loaded_die", CardZone.InHand, owner);
            CardInstance second = Give(s, "base_wishing_ring", CardZone.InHand, owner);
            CardInstance wrong = Give(s, "base_elf", CardZone.InHand, owner);
            Fight(s, "base_lawyers");
            int hand = s.CreateClientState(owner).View.HandCounts[owner];
            Assert.That(s.TryUseClassAbility(owner, ClassAbilityKind.MonsterSpecialAction, first.Id, otherCard: wrong.Id), Is.False);
            Assert.That(first.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(s.TryUseClassAbility(owner, ClassAbilityKind.MonsterSpecialAction,
                exchange ? first.Id : default, otherCard: exchange ? second.Id : default), Is.True);
            Assert.That(s.CreateClientState(owner).View.HandCounts[owner], Is.EqualTo(hand));
            Assert.That(first.Zone, Is.EqualTo(exchange ? CardZone.InDiscard : CardZone.InHand));
            Assert.That(second.Zone, Is.EqualTo(exchange ? CardZone.InDiscard : CardZone.InHand));
            Assert.That(wrong.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(Character(s, owner).Level, Is.EqualTo(1));
        }

        [Test]
        public void ReconnectAndWirePreserveTheCurrentHelperDieAndCompletedOwnerRoll()
        {
            var clock = new Clock(); using var s = Start(clock);
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId helper = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Fight(s, "base_undead_horse", helper); BeginEscape(s); Die(s, 6); Settle(s); Die(s, 2);
            byte[] token = s.GetSeatSessionToken(helper);
            Assert.That(s.NotifySeatDisconnected(helper), Is.True);
            Assert.That(s.TryReconnect(helper, token), Is.True);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(s.CreateClientState(helper)), out var decoded), Is.True);
            Assert.That(decoded.Combat.EscapingPlayer, Is.EqualTo(helper));
            Assert.That(decoded.Combat.Die, Is.EqualTo(2));
            Assert.That(decoded.Combat.EscapeIndex, Is.EqualTo(1));
            Assert.That(decoded.Combat.EscapeRolls.Single().Player, Is.EqualTo(owner));
            Assert.That(decoded.Combat.EscapeRolls.Single().Die, Is.EqualTo(6));
        }

        [Test]
        public void Orcs3872BadStuffRollsDieForDeathOnLowOrLevelLossOnHigh()
        {
            bool sawDeath = false;
            bool sawLevelLoss = false;
            for (ulong seed = 1; seed <= 60 && (!sawDeath || !sawLevelLoss); seed++)
            {
                var clock = new Clock();
                using var s = Start(clock, seed);
                PlayerId owner = s.ActiveTurnPlayer.Value;
                Character(s, owner).SetResolvedLevel(8);
                Fight(s, "base_3_872_orcs");
                BeginEscape(s);
                Die(s, 1);
                Settle(s);
                int expectedDie = new SeededRng(seed ^ (1UL * 0x517CC1B727220A95UL) ^ (ulong)owner.Value).NextInt(6) + 1;
                if (expectedDie <= 2)
                {
                    Assert.That(s.IsAwaitingRespawn(owner), Is.True, $"Seed {seed} rolled {expectedDie} and must kill.");
                    sawDeath = true;
                }
                else
                {
                    Assert.That(s.IsAwaitingRespawn(owner), Is.False, $"Seed {seed} rolled {expectedDie} and must not kill.");
                    Assert.That(Character(s, owner).Level, Is.EqualTo(Math.Max(1, 8 - expectedDie)),
                        $"Seed {seed} rolled {expectedDie} and must lose {expectedDie} levels.");
                    sawLevelLoss = true;
                }
            }
            Assert.That(sawDeath, Is.True, "Expected at least one seed to roll 1-2 (death).");
            Assert.That(sawLevelLoss, Is.True, "Expected at least one seed to roll 3-6 (level loss).");
        }

        [Test]
        public void UndeadMonsterJoinsUndeadCombatWithoutWanderingMonster()
        {
            using var s = Start();
            PlayerId owner = s.ActiveTurnPlayer.Value;
            PlayerId outsider = s.Lobby.Seats.First(p => p.Id != owner).Id;
            Fight(s, "base_undead_horse");
            int initialPower = State(s).MonsterPower;
            CardInstance kingTut = Give(s, "base_king_tut", CardZone.InHand, outsider);
            CardInstance plant = Give(s, "base_potted_plant", CardZone.InHand, outsider);

            Assert.That(s.TryPlayCombatCard(outsider, plant.Id, 1), Is.False,
                "Non-undead monster must require Wandering Monster.");
            Assert.That(plant.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(s.TryPlayCombatCard(outsider, kingTut.Id, 1), Is.True,
                "Undead monster must join an undead combat without Wandering Monster.");
            Assert.That(kingTut.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(State(s).MonsterPower, Is.GreaterThan(initialPower));

            using var s2 = Start();
            PlayerId owner2 = s2.ActiveTurnPlayer.Value;
            PlayerId outsider2 = s2.Lobby.Seats.First(p => p.Id != owner2).Id;
            Fight(s2, "base_potted_plant");
            CardInstance tut2 = Give(s2, "base_king_tut", CardZone.InHand, outsider2);
            CardInstance undeadEnhancer = Give(s2, "db_undead", CardZone.InHand, outsider2);
            Assert.That(s2.TryPlayCombatCard(outsider2, tut2.Id, 1), Is.False,
                "Undead monster cannot join a non-undead combat without Wandering Monster.");
            Assert.That(s2.TryPlayCombatCard(outsider2, undeadEnhancer.Id, 1), Is.True);
            Assert.That(s2.TryPlayCombatCard(outsider2, tut2.Id, 1), Is.True,
                "Undead enhancer must unlock free Undead monster reinforcement.");
            Assert.That(tut2.Zone, Is.EqualTo(CardZone.InCombat));
        }
    }
}
