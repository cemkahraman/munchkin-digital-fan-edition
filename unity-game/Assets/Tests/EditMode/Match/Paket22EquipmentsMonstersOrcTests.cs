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
    public sealed class Paket22EquipmentsMonstersOrcTests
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

        private static CardInstance StartCombatWith(MatchServer server, CardDeckEngine deck, string monsterCardId)
        {
            CardInstance monster = deck.Cards.First(c => c.Definition.CardId == monsterCardId);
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

        [Test]
        public void RatOnAStick_EscapesLevel8OrLessMonster()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(301, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance rat = deck.Cards.First(c => c.Definition.CardId == "base_rat_on_a_stick");
            ForceZone(deck, rat, CardZone.InBackpack, actor);
            StartCombatWith(server, deck, "base_amazon"); // level 8

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, rat.Id,
                value: (int)ClassAbilityKind.MonsterSpecialAction)), Is.True);
            Assert.That(rat.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void KneepadsOfAllure_ForcesHigherLevelHelperForZeroTreasures()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(302, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId target = Seats.First(s => s != actor);
            GetCharacter(server, actor).SetResolvedLevel(2);
            GetCharacter(server, target).SetResolvedLevel(5);
            CardInstance knees = deck.Cards.First(c => c.Definition.CardId == "base_kneepads_of_allure");
            ForceZone(deck, knees, CardZone.Equipped, actor);
            StartCombatWith(server, deck, "base_lame_goblin");

            Assert.That(server.TryOfferCombatHelp(actor, target, 0), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Helper, Is.EqualTo(target));
            Assert.That(server.CreateClientState(actor).Combat.HelperTreasureShare, Is.EqualTo(0));
        }

        [Test]
        public void BlessedMallet_GrantsClericTurning_AndHelmBlocksBackstab()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(303, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId thief = Seats.First(s => s != actor);
            CardInstance mallet = deck.Cards.First(c => c.Definition.CardId == "db_blessed_mallet_of_st_eeeeeeuuuuuuuuw");
            CardInstance helm = deck.Cards.First(c => c.Definition.CardId == "db_helm_of_peripheral_vision");
            CardInstance thiefCard = deck.Cards.First(c => c.Definition.SpecialHandlerId == "class_thief");
            ForceZone(deck, mallet, CardZone.Equipped, actor);
            ForceZone(deck, helm, CardZone.Equipped, actor);
            ForceZone(deck, thiefCard, CardZone.Equipped, thief);
            CardInstance discardA = deck.Cards.First(c => c.Zone == CardZone.InDeck);
            CardInstance discardT = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Id != discardA.Id);
            ForceZone(deck, discardA, CardZone.InHand, actor);
            ForceZone(deck, discardT, CardZone.InHand, thief);

            StartCombatWith(server, deck, "base_undead_horse");
            int before = server.CreateClientState(actor).Combat.PlayerPower;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility, discardA.Id,
                value: (int)ClassAbilityKind.ClericTurning)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(before + 3));

            Assert.That(server.TryApplyCommand(thief, new MatchCommand(MatchCommandKind.UseClassAbility, discardT.Id,
                target: actor, value: (int)ClassAbilityKind.ThiefBackstab)), Is.False);
        }

        [Test]
        public void Raincoat_BlocksOutsiderPotions_AndSiegeEngineLowersEscape()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(304, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            CardInstance coat = deck.Cards.First(c => c.Definition.CardId == "db_raincoat");
            CardInstance siege = deck.Cards.First(c => c.Definition.CardId == "db_siege_engine");
            ForceZone(deck, coat, CardZone.Equipped, actor);
            ForceZone(deck, siege, CardZone.Equipped, actor);
            CardInstance potion = deck.Cards.First(c => c.Definition.Tags.IsPotion && c.Definition.Bonus.BaseBonus > 0);
            ForceZone(deck, potion, CardZone.InHand, opp);

            CardInstance goblin = StartCombatWith(server, deck, "base_lame_goblin");
            int expectedEscape = (goblin.Definition.MonsterData?.EscapeModifier ?? 0) - 1;
            Assert.That(server.CreateClientState(actor).Combat.EscapeModifier, Is.EqualTo(expectedEscape));
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, potion.Id, value: 1)), Is.False);
        }

        [Test]
        public void Ghoulfiends_UsesLevelOnly_AndInsuranceSalesman_UsesGearOnly()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(305, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            GetCharacter(server, actor).SetResolvedLevel(5);
            CardInstance eq = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment && c.Definition.Bonus.BaseBonus >= 2);
            ForceZone(deck, eq, CardZone.Equipped, actor);
            int expectedGear = server.GetTotalGearBonus(actor);
            StartCombatWith(server, deck, "base_ghoulfiends");
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(5));

            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(306, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            GetCharacter(server2, actor2).SetResolvedLevel(5);
            CardInstance eq2 = deck2.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment && c.Definition.Bonus.BaseBonus >= 2);
            ForceZone(deck2, eq2, CardZone.Equipped, actor2);
            int expectedGear2 = server2.GetTotalGearBonus(actor2);
            StartCombatWith(server2, deck2, "base_insurance_salesman");
            Assert.That(server2.CreateClientState(actor2).Combat.PlayerPower, Is.EqualTo(expectedGear2));
        }

        [Test]
        public void Gazebo_BlocksHelp_AndHydrantGetsPlus5Solo()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(307, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId helper = Seats.First(s => s != actor);
            StartCombatWith(server, deck, "base_gazebo");
            Assert.That(server.TryOfferCombatHelp(actor, helper, 1), Is.False);
            Assert.That(server.TryRequestOpenCombatHelp(actor), Is.False);

            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(308, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            StartCombatWith(server2, deck2, "db_hydrant");
            Assert.That(server2.CreateClientState(actor2).Combat.MonsterPower, Is.EqualTo(20)); // 15 + 5 solo
        }

        [Test]
        public void Halfling_InstakillsMightyGerm_AndCrawlingHandTransformsWithWishingRing()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(309, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance half = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_halfling");
            ForceZone(deck, half, CardZone.Equipped, actor);
            StartCombatWith(server, deck, "db_the_mighty_germ");
            Assert.That(server.CreateClientState(actor).Combat.CanWin, Is.True);

            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(310, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            int gearBefore = server2.GetTotalGearBonus(actor2);
            CardInstance ch = StartCombatWith(server2, deck2, "db_crawling_hand");
            CardInstance ring = deck2.Cards.First(c => c.Definition.SpecialHandlerId == "cancel_any_curse");
            ForceZone(deck2, ring, CardZone.InHand, actor2);
            Assert.That(server2.TryApplyCommand(actor2, new MatchCommand(MatchCommandKind.PlayCombatCard, ring.Id, value: 0)), Is.True);
            Assert.That(ch.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(server2.GetTotalGearBonus(actor2), Is.EqualTo(gearBefore + 3));
        }

        [Test]
        public void Orc_Sacrifices1LevelToCancelActiveCurse()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(311, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance orc = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_orc");
            ForceZone(deck, orc, CardZone.Equipped, actor);
            GetCharacter(server, actor).SetResolvedLevel(4);
            var chickenSet = (HashSet<PlayerId>)typeof(MatchServer).GetField("_chickenOnHead", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            chickenSet.Add(actor);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                value: (int)ClassAbilityKind.OrcSacrificeLevel)), Is.True);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(3));
            Assert.That(chickenSet.Contains(actor), Is.False);
        }

        [Test]
        public void Fungus_HumongousGivesPlus25_AndGiantSkunkBlocksOutsiders()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(312, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            StartCombatWith(server, deck, "db_fungus");
            CardInstance hum = deck.Cards.First(c => c.Definition.CardId == "base_humongous");
            ForceZone(deck, hum, CardZone.InHand, opp);
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, hum.Id, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(30)); // 5 + 25

            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(313, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            PlayerId opp2 = Seats.First(s => s != actor2);
            StartCombatWith(server2, deck2, "db_giant_skunk");
            CardInstance pot = deck2.Cards.First(c => c.Definition.Tags.IsPotion && c.Definition.Bonus.BaseBonus > 0);
            ForceZone(deck2, pot, CardZone.InHand, opp2);
            Assert.That(server2.TryApplyCommand(opp2, new MatchCommand(MatchCommandKind.PlayCombatCard, pot.Id, value: 1)), Is.False);
            Assert.That(server2.TryRequestOpenCombatHelp(actor2), Is.False);
        }

        [Test]
        public void SnotElemental_FloatingNoseSynergyAdds20_AndPlagueRatsFleeFromOrc()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(314, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            StartCombatWith(server, deck, "db_snot_elemental"); // 13
            CardInstance wand = deck.Cards.First(c => c.Definition.SpecialHandlerId == "wandering_monster_add");
            CardInstance nose = deck.Cards.First(c => c.Definition.CardId == "base_floating_nose"); // 10
            ForceZone(deck, wand, CardZone.InHand, opp);
            ForceZone(deck, nose, CardZone.InHand, opp);
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, wand.Id, nose.Id, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(43)); // 13 + 10 + 20

            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(315, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            CardInstance orc = deck2.Cards.First(c => c.Definition.SpecialHandlerId == "race_orc");
            ForceZone(deck2, orc, CardZone.Equipped, actor2);
            CardInstance rats = StartCombatWith(server2, deck2, "db_plague_rats");
            int lvBefore = server2.GetPlayerLevel(actor2).Value;
            Assert.That(server2.TryApplyCommand(actor2, new MatchCommand(MatchCommandKind.UseClassAbility,
                value: (int)ClassAbilityKind.MonsterSpecialAction)), Is.False, "Rats depart automatically and cannot grant rewards twice.");
            Assert.That(rats.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server2.GetPlayerLevel(actor2), Is.EqualTo(lvBefore));
            Assert.That(server2.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }
    }
}
