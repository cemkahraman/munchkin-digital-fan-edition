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
    public sealed class Paket5BCursesAndUiTests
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

        private static MatchServer StartWithDeliBalta(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host, Guest, Other);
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
        public void All27Curses_AreSupportedByMatchServer()
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var catalog = loader.LoadAndValidate(
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, true);
            var curses = catalog.CardsById.Values.Where(c => c.Category == CardCategory.Curse).ToArray();
            Assert.That(curses.Length, Is.EqualTo(27));
            Assert.That(curses.All(MatchServer.IsSupportedCurse), Is.True);
        }

        [Test]
        public void NewEditionRules_LowersAllLivingPlayersByOneLevel()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(50, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            foreach (PlayerId seat in Seats) chars[seat].SetResolvedLevel(4);

            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "db_new_edition_rules");
            ForceZone(deck, curse, CardZone.InHand, Host);
            Assert.That(server.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: Guest)), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(Guest, false, server.CreateClientState(Guest).PendingOrcCurse.Revision), Is.True);
            foreach (PlayerId seat in Seats)
                Assert.That(server.GetPlayerLevel(seat).Value, Is.EqualTo(3));
        }

        [Test]
        public void BigFeet_And_TinyHands_BlockInvalidEquipment()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(51, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            CardInstance bigFeet = deck.Cards.First(c => c.Definition.CardId == "db_big_feet");
            CardInstance tinyHands = deck.Cards.First(c => c.Definition.CardId == "db_tiny_hands");
            CardInstance boots = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Footwear);
            CardInstance twoHand = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Hand2);
            ForceZone(deck, bigFeet, CardZone.InHand, other);
            ForceZone(deck, tinyHands, CardZone.InHand, other);
            ForceZone(deck, boots, CardZone.InHand, actor);
            ForceZone(deck, twoHand, CardZone.InHand, actor);

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, bigFeet.Id, target: actor)), Is.True);
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, tinyHands.Id, target: actor)), Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, boots.Id)), Is.False);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, twoHand.Id)), Is.False);
        }

        [Test]
        public void ChickenOnHead_MalignMirror_FoolsGold_And_NoHelper_ApplyDuringCombat()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(52, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            CardInstance chicken = deck.Cards.First(c => c.Definition.CardId == "base_chicken_on_your_head");
            CardInstance mirror = deck.Cards.First(c => c.Definition.CardId == "base_malign_mirror");
            CardInstance fools = deck.Cards.First(c => c.Definition.CardId == "db_fools_gold");
            CardInstance bo = deck.Cards.First(c => c.Definition.CardId == "db_b_o");
            ForceZone(deck, chicken, CardZone.InHand, other);
            ForceZone(deck, mirror, CardZone.InHand, other);
            ForceZone(deck, fools, CardZone.InHand, other);
            ForceZone(deck, bo, CardZone.InHand, other);

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, chicken.Id, target: actor)), Is.True);
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, mirror.Id, target: actor)), Is.True);
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, fools.Id, target: actor)), Is.True);
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, bo.Id, target: actor)), Is.True);

            CardInstance weapon = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment &&
                c.Definition.Slot is CardSlot.Hand0 or CardSlot.Hand1 && c.Definition.Bonus.BaseBonus > 0 &&
                c.Definition.HandSlotDelta <= 1 && c.Definition.Restrictions.AllowedClasses.Count == 0 &&
                c.Definition.Restrictions.AllowedRaces.Count == 0 && c.Definition.Restrictions.ForbiddenClasses.Count == 0 &&
                c.Definition.Restrictions.ForbiddenRaces.Count == 0 && string.IsNullOrEmpty(c.Definition.Restrictions.RequiredGender));
            ForceZone(deck, weapon, CardZone.Equipped, actor);

            CardInstance monster = deck.Cards.First(c => c.Definition.CardId == "base_lame_goblin");
            ForceZone(deck, monster, CardZone.InCombat, actor);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });

            var combat = server.CreateClientState(actor).Combat;
            Assert.That(combat.EscapeModifier, Is.EqualTo((monster.Definition.MonsterData?.EscapeModifier ?? 0) - 1));
            Assert.That(combat.PlayerPower, Is.EqualTo(1)); // Malign Mirror negates non-armor weapon
            Assert.That(combat.Treasures, Is.EqualTo(0)); // Fool's Gold negates treasures
        }

        [Test]
        public void ChangeRace_And_Generosity_ResolveCleanly()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(53, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            CardInstance race = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_elf");
            CardInstance changeRace = deck.Cards.First(c => c.Definition.CardId == "base_change_race");
            CardInstance generosity = deck.Cards.First(c => c.Definition.CardId == "db_generosity");
            ForceZone(deck, race, CardZone.Equipped, actor);
            ForceZone(deck, changeRace, CardZone.InHand, other);
            ForceZone(deck, generosity, CardZone.InHand, other);

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, changeRace.Id, target: actor)), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(actor, false, server.CreateClientState(actor).PendingOrcCurse.Revision), Is.True);
            Assert.That(changeRace.Zone, Is.EqualTo(CardZone.InDiscard));

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, generosity.Id, target: actor)), Is.True);
            if (server.IsOrcCursePending)
                Assert.That(server.TryResolveOrcCurse(actor, false, server.CreateClientState(actor).PendingOrcCurse.Revision), Is.True);
            Assert.That(generosity.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void LoseTwoCards_TransfersFirstToLeftNeighbor_ThenSecondToRightNeighbor()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(54, clock);
            var deck = GetDeck(server);
            PlayerId victim = Host;
            var order = (PlayerId[])typeof(MatchServer).GetField("_seatOrder", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            int idx = Array.IndexOf(order, victim);
            PlayerId left = order[(idx + 1) % order.Length];
            PlayerId right = order[(idx - 1 + order.Length) % order.Length];

            int victimBefore = deck.Cards.Count(c => c.OwnerId == victim && c.Zone == CardZone.InHand);
            int leftBefore = deck.Cards.Count(c => c.OwnerId == left && c.Zone == CardZone.InHand);
            int rightBefore = deck.Cards.Count(c => c.OwnerId == right && c.Zone == CardZone.InHand);

            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "base_lose_two_cards");
            ForceZone(deck, curse, CardZone.InHand, left);
            leftBefore++;

            Assert.That(server.TryApplyCommand(left, new MatchCommand(MatchCommandKind.PlayCurse, curse.Id, target: victim)), Is.True);
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(deck.Cards.Count(c => c.OwnerId == victim && c.Zone == CardZone.InHand), Is.EqualTo(victimBefore - 2));
            Assert.That(deck.Cards.Count(c => c.OwnerId == left && c.Zone == CardZone.InHand), Is.EqualTo(leftBefore)); // -1 played curse, +1 drawn from victim
            Assert.That(deck.Cards.Count(c => c.OwnerId == right && c.Zone == CardZone.InHand), Is.EqualTo(rightBefore + 1));
        }

        [Test]
        public void OwnTurnNonCombatPhases_AllowEquippingItemsDuringLookForTrouble()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(55, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.LookForTroubleOrLootTheRoom);

            CardInstance item = deck.Cards.First(c => c.Definition.Category == CardCategory.Equipment &&
                c.Definition.Slot == CardSlot.Head && c.Definition.Restrictions.AllowedClasses.Count == 0 &&
                c.Definition.Restrictions.AllowedRaces.Count == 0 && c.Definition.Restrictions.ForbiddenClasses.Count == 0 &&
                c.Definition.Restrictions.ForbiddenRaces.Count == 0 && string.IsNullOrEmpty(c.Definition.Restrictions.RequiredGender));
            ForceZone(deck, item, CardZone.InHand, actor);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.Equip, item.Id)), Is.True);
            Assert.That(item.Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void ChickenOnHead_ProjectsActiveCurseFlagThroughWireCodec_AndClearsOnLoseHeadgear()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(56, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            CardInstance chicken = deck.Cards.First(c => c.Definition.CardId == "base_chicken_on_your_head");
            CardInstance loseHead = deck.Cards.First(c => c.Definition.CardId == "base_lose_headgear");
            ForceZone(deck, chicken, CardZone.InHand, other);
            ForceZone(deck, loseHead, CardZone.InHand, other);

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, chicken.Id, target: actor)), Is.True);

            ClientMatchState rawState = server.CreateClientState(actor);
            Assert.That(rawState.Seats.First(s => s.Id == actor).ActiveCurses.HasFlag(ActiveCurseFlags.ChickenOnHead), Is.True);

            byte[] wire = MatchWireCodec.WriteState(rawState);
            Assert.That(MatchWireCodec.TryReadState(wire, out ClientMatchState decoded), Is.True);
            Assert.That(decoded.Seats.First(s => s.Id == actor).ActiveCurses.HasFlag(ActiveCurseFlags.ChickenOnHead), Is.True);

            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, loseHead.Id, target: actor)), Is.True);
            Assert.That(server.CreateClientState(actor).Seats.First(s => s.Id == actor).ActiveCurses.HasFlag(ActiveCurseFlags.ChickenOnHead), Is.False);
        }

        [Test]
        public void ActivePlayerCanPlayCurseDuringCharity_AndAutoFinishesWhenHandLimitMet()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(57, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.Charity);

            // Clear hand and place exactly 7 cards (including 2 curses) -> excess 2
            foreach (CardInstance c in deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray())
                ForceZone(deck, c, CardZone.InDiscard, null);
            var curses = deck.Cards.Where(c => c.Definition.Category == CardCategory.Curse).Take(2).ToArray();
            var fillers = deck.Cards.Where(c => c.Zone == CardZone.InDeck && !curses.Contains(c)).Take(5).ToArray();
            foreach (CardInstance c in curses.Concat(fillers))
                ForceZone(deck, c, CardZone.InHand, actor);

            Assert.That(server.CreateClientState(actor).CharityExcess, Is.EqualTo(2));
            Assert.That(server.TryPlayCurse(actor, curses[0].Id, other), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.Charity));
            Assert.That(server.CreateClientState(actor).CharityExcess, Is.EqualTo(1));

            Assert.That(server.TryPlayCurse(actor, curses[1].Id, other), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        [Test]
        public void NonActivePlayerCanPlayCurseDuringCharity()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(58, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(s => s != actor);

            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.Charity);

            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "base_chicken_on_your_head");
            ForceZone(deck, curse, CardZone.InHand, other);

            Assert.That(server.TryPlayCurse(other, curse.Id, actor), Is.True);
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CreateClientState(actor).Seats.First(s => s.Id == actor).ActiveCurses.HasFlag(ActiveCurseFlags.ChickenOnHead), Is.True);
        }

        [Test]
        public void ActivePlayerCanEquipIdentityCardDuringCharity_AndAutoFinishesWhenHandLimitMet()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(59, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.Charity);

            // Clear hand & equipped races; give Elf equipped + Orc in hand + 5 fillers => 6 cards (excess 1)
            foreach (CardInstance c in deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray())
                ForceZone(deck, c, CardZone.InDiscard, null);
            CardInstance elf = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_elf");
            CardInstance dwarf = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_dwarf");
            var fillers = deck.Cards.Where(c => c.Zone == CardZone.InDeck && c != elf && c != dwarf).Take(5).ToArray();
            ForceZone(deck, elf, CardZone.Equipped, actor);
            ForceZone(deck, dwarf, CardZone.InHand, actor);
            foreach (CardInstance f in fillers)
                ForceZone(deck, f, CardZone.InHand, actor);

            Assert.That(server.CreateClientState(actor).CharityExcess, Is.EqualTo(1));
            Assert.That(server.TryPlayIdentityCard(actor, dwarf.Id, elf.Id), Is.True);
            Assert.That(dwarf.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(elf.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        [Test]
        public void AdvancingTurn_ClearsStaleCombatState()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(60, clock);
            var deck = GetDeck(server);
            PlayerId actorA = server.ActiveTurnPlayer.Value;

            CardInstance monster = deck.Cards.First(c => c.Definition.CardId == "base_lame_goblin");
            ForceZone(deck, monster, CardZone.InCombat, actorA);
            var turn = (Munchkin.Core.Turn.TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.CombatSubflow);
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
            Assert.That(server.CreateClientState(actorA).Combat, Is.Not.Null);

            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.TurnEndAutosave);
            Assert.That(server.TryAdvanceTurn(), Is.True);

            PlayerId actorB = server.ActiveTurnPlayer.Value;
            Assert.That(actorB, Is.Not.EqualTo(actorA));
            typeof(Munchkin.Core.Turn.TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.LookForTroubleOrLootTheRoom);
            Assert.That(server.TryLootTheRoom(actorB), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(server.CreateClientState(actorB).Combat, Is.Null);
        }

        [Test]
        public void PlayerCanReplaceElfWithOrc_AndRemoveIdentity()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(61, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            CardInstance elf = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_elf");
            CardInstance orc = deck.Cards.First(c => c.Definition.SpecialHandlerId == "race_orc");
            ForceZone(deck, elf, CardZone.Equipped, actor);
            ForceZone(deck, orc, CardZone.InHand, actor);

            Assert.That(server.TryPlayIdentityCard(actor, orc.Id, elf.Id), Is.True);
            Assert.That(orc.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(elf.Zone, Is.EqualTo(CardZone.InDiscard));

            Assert.That(server.TryRemoveIdentityCard(actor, orc.Id), Is.True);
            Assert.That(orc.Zone, Is.EqualTo(CardZone.InDiscard));
        }
    }
}
