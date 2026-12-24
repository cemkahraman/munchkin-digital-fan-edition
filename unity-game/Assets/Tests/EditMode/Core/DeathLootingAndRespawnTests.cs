using System.Collections.Generic;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class DeathLootingAndRespawnTests
    {
        private static readonly PlayerId[] Seats = { new PlayerId(1), new PlayerId(2), new PlayerId(3) };

        [Test]
        public void ActiveDeath_RunsHighestFirstAndRespawnsOnlyOnceOnTheNextOwnTurn()
        {
            var fixture = new Fixture();
            var active = fixture.Turn.ActivePlayer;
            var survivors = Seats.Where(seat => seat != active).ToArray();
            var ranked = new[] { new DeathLootSeat(active, 6), new DeathLootSeat(survivors[0], 9),
                new DeathLootSeat(survivors[1], 2) };
            int deaths = 0;
            fixture.Events.Subscribe((in PlayerDiedEvent death) => deaths++);
            Assert.That(fixture.Loot.TryBegin(new[] { new DeathLootCasualty(active) }, ranked), Is.True);
            Assert.That(fixture.Loot.TryBegin(new[] { new DeathLootCasualty(active) }, ranked), Is.False);
            Assert.That(deaths, Is.EqualTo(1));
            Assert.That(fixture.Loot.LootOrder, Is.EqualTo(survivors));
            Assert.That(fixture.Turn.Phase, Is.EqualTo(TurnPhase.DeathLooting));
            Assert.That(fixture.Loot.TryTake(survivors[1], fixture.Loot.LootPool[0]), Is.False);
            Assert.That(fixture.Loot.TryTake(survivors[0], fixture.Loot.LootPool[0]), Is.True);
            Assert.That(fixture.Loot.TryTake(survivors[0], fixture.Loot.LootPool[0]), Is.False);
            Assert.That(fixture.Loot.TryTake(survivors[1], fixture.Loot.LootPool[0]), Is.True);
            Assert.That(fixture.Turn.Phase, Is.EqualTo(TurnPhase.TurnEndAutosave));
            Assert.That(fixture.Respawn.IsDead(active), Is.True);
            Assert.That(fixture.Respawn.TryRespawn(active, TurnPhase.StartOfTurnPrep, fixture.Turn.TurnNumber), Is.False);
            Assert.That(fixture.Respawn.TryRespawn(active, TurnPhase.StartOfTurnPrep, fixture.Turn.TurnNumber + 3), Is.True);
            Assert.That(fixture.Respawn.TryRespawn(active, TurnPhase.StartOfTurnPrep, fixture.Turn.TurnNumber + 3), Is.False);
            Assert.That(fixture.Hand(active, CardDeckType.Door), Is.EqualTo(4));
            Assert.That(fixture.Hand(active, CardDeckType.Treasure), Is.EqualTo(4));
        }

        [TestCase(true, TurnPhase.TurnEndAutosave)]
        [TestCase(false, TurnPhase.PostActionAndTradeGate)]
        public void NoCorpseLooting_DiscardsCardsAndPreservesEquippedIdentity(bool activeDies, TurnPhase next)
        {
            var fixture = new Fixture();
            PlayerId victim = activeDies ? fixture.Turn.ActivePlayer : Seats.First(seat => seat != fixture.Turn.ActivePlayer);
            CardInstance race = fixture.Give("race", victim);
            Assert.That(fixture.Deck.TryMove(race.Id, CardZone.Equipped, victim), Is.True);
            bool enteredLootPhase = false;
            fixture.Events.Subscribe((in TurnPhaseChangedEvent change) =>
                enteredLootPhase |= change.Phase == TurnPhase.DeathLooting);

            Assert.That(fixture.Loot.TryBegin(new[] { new DeathLootCasualty(victim, true) }, Ranked()), Is.True);
            Assert.That(enteredLootPhase, Is.False);
            Assert.That(fixture.Loot.CurrentPicker, Is.Null);
            Assert.That(fixture.Turn.Phase, Is.EqualTo(next));
            Assert.That(race.Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(race.OwnerId, Is.EqualTo(victim));
            Assert.That(fixture.Deck.Cards.Where(card => card.OwnerId == victim), Is.EqualTo(new[] { race }));
        }

        [TestCase(true, TurnPhase.LookForTroubleOrLootTheRoom)]
        [TestCase(false, TurnPhase.PostActionAndTradeGate)]
        public void ExileCommand_RoutesTheAuthoritativeDoorOrCombatPhase(bool divine, TurnPhase expected)
        {
            var events = new DomainEventBus();
            using var server = new MatchServer(Seats[0], new ExileCatalog(divine), new ServerClock(),
                new MonotonicClock(), events);
            server.Lobby.TryJoin(Seats[1]);
            server.Lobby.TryJoin(Seats[2]);
            foreach (PlayerId seat in Seats)
            {
                server.Lobby.TrySetProfile(seat, $"Player {seat.Value}", LobbyGender.Male);
                server.Lobby.TrySetReady(seat, true);
            }

            Assert.That(server.TryStartPrepared(Seats[0], 37), Is.True);
            PlayerId active = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(player => player != active);
            Assert.That(server.TryKickOpenTheDoor(active), Is.True);
            var target = server.GetPublicTable().Cards.Single().Id;
            var cancel = server.GetClientUpdate(other).View.Cards.First(card => card.Zone == CardZone.InHand &&
                card.DeckType == CardDeckType.Treasure).Id;
            Assert.That(server.TryExileRevealedCard(other, cancel, target).Applied, Is.True);
            Assert.That(server.GetPublicTable().Cards.Single(card => card.Id == target).Zone, Is.EqualTo(CardZone.ExiledFromMatch));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(expected));
        }

        [Test]
        public void EmptyDecks_DoNotPreventRespawn()
        {
            var fixture = new Fixture();
            PlayerId active = fixture.Turn.ActivePlayer;
            Assert.That(fixture.Loot.TryBegin(new[] { new DeathLootCasualty(active, true) }, Ranked()), Is.True);
            foreach (CardDeckType type in new[] { CardDeckType.Door, CardDeckType.Treasure })
                fixture.Deck.Draw(type, new PlayerId(99), fixture.Deck.Cards.Count);
            Assert.That(fixture.Respawn.TryRespawn(active, TurnPhase.StartOfTurnPrep, fixture.Turn.TurnNumber + 3), Is.True);
            Assert.That(fixture.Respawn.IsDead(active), Is.False);
            Assert.That(fixture.Hand(active, CardDeckType.Door) + fixture.Hand(active, CardDeckType.Treasure), Is.Zero);
        }

        [Test]
        public void SimultaneousDeaths_ActiveCorpseComesFirstAndNeitherVictimCanLoot()
        {
            var fixture = new Fixture();
            PlayerId active = fixture.Turn.ActivePlayer;
            PlayerId[] others = Seats.Where(seat => seat != active).ToArray();
            Assert.That(fixture.Loot.TryBegin(
                new[] { new DeathLootCasualty(others[0]), new DeathLootCasualty(active) }, Ranked()), Is.True);
            Assert.That(fixture.Loot.CurrentVictim, Is.EqualTo(active));
            Assert.That(fixture.Loot.CurrentPicker, Is.EqualTo(others[1]));
            Assert.That(fixture.Loot.TryTake(others[1], fixture.Loot.LootPool[0]), Is.True);
            Assert.That(fixture.Loot.CurrentVictim, Is.EqualTo(others[0]));
            Assert.That(fixture.Loot.TryTake(others[1], fixture.Loot.LootPool[0]), Is.True);
            Assert.That(fixture.Turn.Phase, Is.EqualTo(TurnPhase.TurnEndAutosave));
        }

        [Test]
        public void CharacterGear_HirelingAndCarriedItemCanBeLootedAndCheatIsDiscarded()
        {
            var fixture = new Fixture();
            PlayerId active = fixture.Turn.ActivePlayer;
            CardInstance hireling = fixture.Give("hireling", active);
            CardInstance carried = fixture.Give("carried", active);
            CardInstance cheat = fixture.Give("cheat", active);
            CardInstance cheated = fixture.Give("cheated", active);
            Assert.That(fixture.Hirelings.TryPlay(active, hireling.Id, true, false), Is.True);
            Assert.That(fixture.Hirelings.TryCarry(active, carried.Id, true, false), Is.True);
            Assert.That(fixture.Cheats.TryAttach(active, cheat.Id, cheated.Id, true, false), Is.True);
            Assert.That(fixture.Loot.TryBegin(new[] { new DeathLootCasualty(active) }, Ranked()), Is.True);
            Assert.That(fixture.Loot.LootPool, Has.Member(hireling.Id).And.Member(carried.Id).And.Member(cheated.Id));
            Assert.That(fixture.Loot.LootPool, Has.No.Member(cheat.Id));
            Assert.That(cheat.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(fixture.Loot.TryTake(fixture.Loot.CurrentPicker.Value, cheated.Id), Is.True);
            Assert.That(fixture.Cheats.IsCheated(cheated.Id), Is.False);
            Assert.That(fixture.Hirelings.TryGetCarriedItem(active, out _), Is.False);
        }

        private static DeathLootSeat[] Ranked() =>
            Seats.Select(seat => new DeathLootSeat(seat, seat.Value)).ToArray();

        private sealed class ExileCatalog : ICardCatalogLoader
        {
            private readonly bool _divine;

            public ExileCatalog(bool divine) => _divine = divine;

            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> enabledExpansionIds, bool verifyManifestHashes)
            {
                var definitions = new Dictionary<string, CardDefinition>
                {
                    ["door"] = new CardDefinition("door", "base_game", CardDeckType.Door,
                        _divine ? CardCategory.Special : CardCategory.Monster, copyCount: 24,
                        timingWindow: CardTimingWindow.ImmediateOnDraw, specialHandlerId: _divine ? "divine_intervention" : null),
                    ["exile"] = new CardDefinition("exile", "base_game", CardDeckType.Treasure,
                        CardCategory.Special, copyCount: 24, timingWindow: CardTimingWindow.AnytimeExileCancel)
                };
                return new LoadedCardCatalog(enabledExpansionIds, definitions, new byte[32], 48);
            }
        }

        private sealed class Fixture
        {
            public Fixture()
            {
                Deck = new CardDeckEngine(37, new[]
                {
                    new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster, copyCount: 30),
                    new CardDefinition("treasure", "base_game", CardDeckType.Treasure, CardCategory.Equipment, copyCount: 30),
                    Define("race", CardCategory.Race),
                    Define("hireling", CardCategory.Special, "hireling"),
                    Define("carried", CardCategory.Equipment),
                    Define("cheat", CardCategory.Special, "cheat_attach_to_item"),
                    Define("cheated", CardCategory.Equipment)
                }, Events);
                Turn = new TurnStateMachine(Deck, Events);
                Turn.Initialize(37, Seats);
                Assert.That(Turn.TryKickOpenTheDoor(Turn.ActivePlayer, out _), Is.True);
                Assert.That(Turn.Phase, Is.EqualTo(TurnPhase.CombatSubflow));
                Respawn = new PlayerRespawnService(Deck);
                Hirelings = new HirelingController(Deck, Events);
                Cheats = new CheatAttachmentService(Deck, Events, Hirelings);
                Loot = new DeathLootingResolver(Deck, Events, Turn, Respawn, 37, player =>
                {
                    Cheats.ReleaseForDeath(player);
                    Hirelings.ReleaseForDeath(player);
                });
            }

            public DomainEventBus Events { get; } = new DomainEventBus();
            public CardDeckEngine Deck { get; }
            public TurnStateMachine Turn { get; }
            public PlayerRespawnService Respawn { get; }
            public DeathLootingResolver Loot { get; }
            public HirelingController Hirelings { get; }
            public CheatAttachmentService Cheats { get; }

            public int Hand(PlayerId player, CardDeckType type) =>
                Deck.Cards.Count(card => card.Zone == CardZone.InHand && card.OwnerId == player && card.DeckType == type);

            public CardInstance Give(string name, PlayerId player)
            {
                CardInstance card = Deck.Cards.Single(item => item.Definition.CardId == name);
                while (card.Zone == CardZone.InDeck)
                    Deck.Draw(card.DeckType, new PlayerId(99), 1);

                if (card.OwnerId != player)
                    Assert.That(Deck.TryMove(card.Id, CardZone.InHand, player), Is.True);
                return card;
            }

            private static CardDefinition Define(string name, CardCategory category, string handler = null) =>
                new CardDefinition(name, "base_game", CardDeckType.Treasure, category,
                    specialHandlerId: handler, bonus: new CardBonus(2));
        }
    }
}
