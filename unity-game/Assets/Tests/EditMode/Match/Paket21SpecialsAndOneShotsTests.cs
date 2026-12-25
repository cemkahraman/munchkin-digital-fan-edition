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
    public sealed class Paket21SpecialsAndOneShotsTests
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

        [Test]
        public void Friendly_LootOption_GrantsTreasuresWithoutLevels()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(201, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance m = StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
            CardInstance friendly = deck.Cards.First(c => c.Definition.CardId == "db_friendly");
            ForceZone(deck, friendly, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            int levelBefore = server.GetPlayerLevel(actor).Value;
            int expectedTreasures = m.Definition.MonsterData.TreasuresReward;

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, friendly.Id, value: 0)), Is.True);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(levelBefore));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBefore - 1 + expectedTreasures));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void Friendly_FightOption_Adds2d6ToMonsterPower()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(202, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            int before = server.CreateClientState(actor).Combat.MonsterPower;
            CardInstance friendly = deck.Cards.First(c => c.Definition.CardId == "db_friendly");
            ForceZone(deck, friendly, CardZone.InHand, actor);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, friendly.Id, value: 1)), Is.True);
            int after = server.CreateClientState(actor).Combat.MonsterPower;
            Assert.That(after - before, Is.InRange(2, 12));
        }

        [Test]
        public void Illusion_SwapsMonsterAndClearsEnhancers()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(203, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            CardInstance m1 = StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) == 2);
            CardInstance enh = deck.Cards.First(c => c.Definition.CardId == "base_ancient");
            ForceZone(deck, enh, CardZone.InHand, opp);
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, enh.Id, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(12));

            CardInstance illusion = deck.Cards.First(c => c.Definition.CardId == "base_illusion");
            CardInstance m2 = deck.Cards.First(c => c.Id != m1.Id && c.Zone == CardZone.InDeck &&
                c.Definition.Category == CardCategory.Monster && (c.Definition.MonsterData?.MonsterLevel ?? 0) == 4);
            ForceZone(deck, illusion, CardZone.InHand, opp);
            ForceZone(deck, m2, CardZone.InHand, opp);

            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, illusion.Id, m2.Id, value: 1)), Is.True);
            Assert.That(m1.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(enh.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(m2.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(server.CreateClientState(actor).Combat.MonsterPower, Is.EqualTo(4));
        }

        [Test]
        public void OutToLunch_RemovesMonstersAndDraws2Treasures()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(204, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster);
            CardInstance lunch = deck.Cards.First(c => c.Definition.CardId == "base_out_to_lunch");
            ForceZone(deck, lunch, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, lunch.Id, value: 0)), Is.True);
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBefore - 1 + 2));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void FriendshipPotion_RemovesMonstersWithNoReward()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(205, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
            CardInstance fp = deck.Cards.First(c => c.Definition.CardId == "base_friendship_potion");
            ForceZone(deck, fp, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            int lvBefore = server.GetPlayerLevel(actor).Value;

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, fp.Id, value: 0)), Is.True);
            Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(lvBefore));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBefore - 1));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void PollymorphAndDead_RemoveMonsterKeepTreasureNoLevel()
        {
            foreach (string id in new[] { "base_pollymorph_potion", "db_dead" })
            {
                var clock = new Clock();
                using var server = StartWithDeliBalta(206, clock);
                var deck = GetDeck(server);
                PlayerId actor = server.ActiveTurnPlayer.Value;
                CardInstance m = StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
                CardInstance card = deck.Cards.First(c => c.Definition.CardId == id);
                ForceZone(deck, card, CardZone.InHand, actor);
                int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
                int lvBefore = server.GetPlayerLevel(actor).Value;

                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, card.Id, value: 0)), Is.True, id);
                Assert.That(m.Zone, Is.EqualTo(CardZone.InDiscard), id);
                Assert.That(server.GetPlayerLevel(actor), Is.EqualTo(lvBefore), id);
                Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand),
                    Is.EqualTo(handBefore - 1 + m.Definition.MonsterData.TreasuresReward), id);
            }
        }

        [Test]
        public void MagicLamp_WorksInEscapeWindowAndKeepsSingleMonsterTreasure()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(207, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance m = StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) >= 10);
            int enc = server.CreateClientState(actor).Combat.EncounterId;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: enc)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));

            CardInstance lamp = deck.Cards.First(c => c.Definition.CardId == "base_magic_lamp");
            ForceZone(deck, lamp, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, lamp.Id, value: 0)), Is.True);
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand),
                Is.EqualTo(handBefore - 1 + m.Definition.MonsterData.TreasuresReward));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void PotionOfDisbelief_SingleMonsterGivesNoTreasure()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(208, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
            CardInstance dis = deck.Cards.First(c => c.Definition.CardId == "db_potion_of_disbelief");
            ForceZone(deck, dis, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, dis.Id, value: 0)), Is.True);
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBefore - 1));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void DeadBroke_AndTrojanHorse_ZeroTreasures()
        {
            foreach (string id in new[] { "db_dead_broke", "db_trojan_horse" })
            {
                var clock = new Clock();
                using var server = StartWithDeliBalta(209, clock);
                var deck = GetDeck(server);
                PlayerId actor = server.ActiveTurnPlayer.Value;
                PlayerId opp = Seats.First(s => s != actor);
                StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.TreasuresReward ?? 0) >= 2);
                CardInstance card = deck.Cards.First(c => c.Definition.CardId == id);
                ForceZone(deck, card, CardZone.InHand, opp);

                Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, card.Id, value: 1)), Is.True, id);
                Assert.That(server.CreateClientState(actor).Combat.Treasures, Is.EqualTo(0), id);
            }
        }

        [Test]
        public void ItchingPowder_DiscardsArmorButRejectsWeapons()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(210, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster);

            CardInstance weapon = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Hand1);
            CardInstance armor = deck.Cards.First(c => c.Zone == CardZone.InDeck && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Armor);
            ForceZone(deck, weapon, CardZone.Equipped, actor);
            ForceZone(deck, armor, CardZone.Equipped, actor);

            CardInstance powder = deck.Cards.First(c => c.Definition.CardId == "db_itching_powder");
            ForceZone(deck, powder, CardZone.InHand, opp);

            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, powder.Id, weapon.Id, value: 1)), Is.False);
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, powder.Id, armor.Id, value: 1)), Is.True);
            Assert.That(armor.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void Cowardice_ForcesEscapeRollEvenWhenWinning()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(211, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            GetCharacter(server, actor).SetResolvedLevel(8);
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 99) == 1);
            Assert.That(server.CreateClientState(actor).Combat.CanWin, Is.True);

            CardInstance coward = deck.Cards.First(c => c.Definition.CardId == "db_potion_of_cowardice");
            ForceZone(deck, coward, CardZone.InHand, opp);
            Assert.That(server.TryApplyCommand(opp, new MatchCommand(MatchCommandKind.PlayCombatCard, coward.Id, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.EscapeWindow));
        }

        [Test]
        public void TransferralPotion_TransfersCombatOwner()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(212, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = Seats.First(s => s != actor);
            StartCombatWith(server, deck, d => d.Category == CardCategory.Monster);

            CardInstance trans = deck.Cards.First(c => c.Definition.CardId == "base_transferral_potion");
            ForceZone(deck, trans, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, trans.Id, target: opp, value: 1)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Owner, Is.EqualTo(opp));
        }

        [Test]
        public void AutoEscapePotions_AllowImmediateEscape()
        {
            foreach (string id in new[] { "base_instant_wall", "base_invisibility_potion", "db_baby_oil" })
            {
                var clock = new Clock();
                using var server = StartWithDeliBalta(213, clock);
                var deck = GetDeck(server);
                PlayerId actor = server.ActiveTurnPlayer.Value;
                StartCombatWith(server, deck, d => d.Category == CardCategory.Monster && (d.MonsterData?.MonsterLevel ?? 0) >= 10);
                if (id == "base_invisibility_potion")
                {
                    int enc = server.CreateClientState(actor).Combat.EncounterId;
                    Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.RunAway, value: enc)), Is.True);
                }
                CardInstance pot = deck.Cards.First(c => c.Definition.CardId == id);
                ForceZone(deck, pot, CardZone.InHand, actor);
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, pot.Id, value: 0)), Is.True, id);
                Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate), id);
            }
        }

        [Test]
        public void WishingRing_Wand_Hoard_ReallyImpressiveTitle_DeckSwap_Annihilation()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(214, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            // Really Impressive Title (+3 passive bonus)
            int gearBefore = server.GetTotalGearBonus(actor);
            CardInstance title = deck.Cards.First(c => c.Definition.CardId == "base_really_impressive_title");
            ForceZone(deck, title, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlaySpecialCard, title.Id)), Is.True);
            Assert.That(server.GetTotalGearBonus(actor), Is.EqualTo(gearBefore + 3));

            // Hoard (draw 3 treasures)
            CardInstance hoard = deck.Cards.First(c => c.Definition.CardId == "base_hoard");
            ForceZone(deck, hoard, CardZone.InHand, actor);
            int handBefore = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlaySpecialCard, hoard.Id)), Is.True);
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBefore - 1 + 3));

            // Wand of Dowsing (retrieve hoard from discard -> Zula! auto-plays and draws 3 closed treasures)
            int handBeforeWand = deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            CardInstance wand = deck.Cards.First(c => c.Definition.CardId == "base_wand_of_dowsing");
            ForceZone(deck, wand, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlaySpecialCard, wand.Id, hoard.Id)), Is.True);
            Assert.That(hoard.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(handBeforeWand + 3));

            // Wishing Ring (clear active curse)
            var chickenSet = (HashSet<PlayerId>)typeof(MatchServer).GetField("_chickenOnHead", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            chickenSet.Add(actor);
            CardInstance ring = deck.Cards.First(c => c.Definition.CardId == "base_wishing_ring");
            ForceZone(deck, ring, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlaySpecialCard, ring.Id, target: actor)), Is.True);
            Assert.That(chickenSet.Contains(actor), Is.False);

            // Deck of Too Many Things (swap 2 cards: 1 door + 1 treasure)
            CardInstance swap = deck.Cards.First(c => c.Definition.CardId == "db_deck_of_too_many_things");
            ForceZone(deck, swap, CardZone.InHand, actor);
            CardInstance[] picks = deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand && c.Id != swap.Id).Take(2).ToArray();
            Assert.That(picks.Length, Is.EqualTo(2));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.PlaySpecialCard, swap.Id, value: 1,
                cards: picks.Select(p => new MatchCardSelection(p.Id)))), Is.True);
            Assert.That(picks.All(p => p.Zone == CardZone.InDiscard), Is.True);

            // Annihilation (exile equipped card)
            CardInstance ann = deck.Cards.First(c => c.Definition.CardId == "db_annihilation");
            ForceZone(deck, ann, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Exile, ann.Id, title.Id)), Is.True);
            Assert.That(title.Zone, Is.EqualTo(CardZone.ExiledFromMatch));
        }
    }
}
