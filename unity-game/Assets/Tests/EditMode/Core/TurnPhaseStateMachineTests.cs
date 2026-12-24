using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class TurnPhaseStateMachineTests
    {
        internal static readonly PlayerId[] Seats = Enumerable.Range(1, 4).Select(id => new PlayerId(id)).ToArray();
        private const ulong Seed = 918273645;

        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void MatchStartsWithDeterministicSeatAndFourCardsOfEachDeck(int count)
        {
            var seats = Enumerable.Range(10, count).Select(id => new PlayerId(id)).ToArray();
            var first = Create(CardCategory.Race, seats);
            var second = Create(CardCategory.Race, seats);
            Assert.That(first.turn.ActiveSeatIndex, Is.EqualTo(second.turn.ActiveSeatIndex));
            Assert.That(first.turn.ActiveSeatIndex, Is.InRange(0, count - 1));
            Assert.That(first.turn.Phase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
            foreach (PlayerId seat in seats)
            {
                var hand = first.deck.Cards.Where(card => card.OwnerId == seat && card.Zone == CardZone.InHand);
                Assert.That(hand.Count(card => card.DeckType == CardDeckType.Door), Is.EqualTo(4));
                Assert.That(hand.Count(card => card.DeckType == CardDeckType.Treasure), Is.EqualTo(4));
            }
            Assert.That(Enumerable.Range(1, 32).Select(seed => TurnSeatOrder.StartingSeat((ulong)seed, count)).Distinct().Count(),
                Is.GreaterThan(1));
        }

        [Test]
        public void FourPlayerTurnsWrapClockwiseAndCannotAdvanceTwice()
        {
            var (turn, deck, _) = Create(CardCategory.Monster);
            var levelOneSeats = Seats.Select(seat => new CharitySeat(seat, 1)).ToArray();
            int start = turn.ActiveSeatIndex;
            for (int i = 0; i < Seats.Length; i++)
            {
                PlayerId active = turn.ActivePlayer;
                Assert.That(turn.ActiveSeatIndex, Is.EqualTo((start + i) % Seats.Length));
                Assert.That(turn.TryKickOpenTheDoor(active, out _), Is.True);
                Assert.That(turn.TryFinishCombat(), Is.True);
                Assert.That(turn.TryBeginCharity(active, 0, false), Is.True);
                var excess = deck.Cards.Where(card => card.Zone == CardZone.InHand && card.OwnerId == active)
                    .Take(3).Select(card => new CharityDistribution(card.Id, null)).ToArray();
                Assert.That(CharityPhaseResolver.TryDistribute(deck, turn, active, false, levelOneSeats, excess), Is.True);
                Assert.That(turn.TryFinishCharity(active, false), Is.True);
                Assert.That(turn.Phase, Is.EqualTo(TurnPhase.TurnEndAutosave));
                Assert.That(turn.TryAdvanceTurn(), Is.True);
                Assert.That(turn.TryAdvanceTurn(), Is.False);
            }
            Assert.That(turn.ActiveSeatIndex, Is.EqualTo(start));
            Assert.That(turn.TurnNumber, Is.EqualTo(5));
        }

        [Test]
        public void DoorMonsterSkipsTheOptionalBranchAfterCombat()
        {
            var (turn, _, _) = Create(CardCategory.Monster);
            PlayerId active = turn.ActivePlayer;
            Assert.That(turn.TryKickOpenTheDoor(Seats.First(player => player != active), out _), Is.False);
            Assert.That(turn.TryKickOpenTheDoor(active, out CardInstance monster), Is.True);
            Assert.That(monster.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(turn.TryFinishCombat(), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(turn.TryLootTheRoom(active), Is.False);
            Assert.That(turn.TryLookForTrouble(active, monster.Id), Is.False);
        }

        [Test]
        public void NonMonsterDoorAllowsExactlyOneFaceDownLoot()
        {
            var (turn, deck, _) = Create(CardCategory.Curse);
            PlayerId active = turn.ActivePlayer;
            Assert.That(turn.TryKickOpenTheDoor(active, out CardInstance revealed), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.KickOpenTheDoor));
            Assert.That(deck.TryMove(revealed.Id, CardZone.InDiscard, null), Is.True);
            Assert.That(turn.TryFinishDoorResolution(), Is.True);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));
            int count = deck.DeckCount(CardDeckType.Door);
            Assert.That(turn.TryLootTheRoom(active), Is.True);
            Assert.That(turn.TryLootTheRoom(active), Is.False);
            Assert.That(deck.DeckCount(CardDeckType.Door), Is.EqualTo(count - 1));
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void NonMonsterDoorAllowsAnOwnedMonsterInTheOptionalBranch()
        {
            var (turn, deck, _) = Create(CardCategory.Race, treasureCategory: CardCategory.Monster);
            PlayerId active = turn.ActivePlayer;
            Assert.That(turn.TryKickOpenTheDoor(active, out CardInstance revealed), Is.True);
            Assert.That(deck.TryMove(revealed.Id, CardZone.InHand, active), Is.True);
            Assert.That(turn.TryFinishDoorResolution(), Is.True);
            CardInstance monster = deck.Cards.First(card => card.OwnerId == active && card.Definition.Category == CardCategory.Monster);
            Assert.That(turn.TryLookForTrouble(active, monster.Id), Is.True);
            Assert.That(turn.TryLootTheRoom(active), Is.False);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.CombatSubflow));
        }

        [Test]
        public void InvalidSeatCountLeavesDeckUntouched()
        {
            var (turn, deck, _) = Create(CardCategory.Race, Array.Empty<PlayerId>());
            Assert.Throws<ArgumentOutOfRangeException>(() => turn.Initialize(Seed, Seats.Take(2).ToArray()));
            Assert.That(deck.Cards.All(card => card.Zone == CardZone.InDeck), Is.True);
        }

        [Test]
        public void MatchServerStartsAtLevelOneAndResolvesADivineDoorWithoutClerics()
        {
            var bus = new DomainEventBus();
            var phases = new List<TurnPhase>();
            bus.Subscribe((in TurnPhaseChangedEvent change) => phases.Add(change.Phase));
            var server = new MatchServer(Seats[0], new DivineCatalog(), new ServerClock(), new MonotonicClock(), bus);
            foreach (PlayerId player in Seats.Skip(1))
                Assert.That(server.Lobby.TryJoin(player), Is.True);
            foreach (PlayerId player in Seats)
            {
                Assert.That(server.Lobby.TrySetProfile(player, "Player " + player.Value, LobbyGender.Female), Is.True);
                Assert.That(server.Lobby.TrySetReady(player, true), Is.True);
            }

            Assert.That(server.TryStartPrepared(Seats[0], Seed), Is.True);
            Assert.That(Seats.Select(server.GetPlayerLevel), Is.All.EqualTo(1));
            PlayerId active = server.ActiveTurnPlayer.Value;
            Assert.That(server.GetClientUpdate(active).View.HandCounts[active], Is.EqualTo(8));
            Assert.That(server.TryKickOpenTheDoor(active), Is.True);
            Assert.That(server.TryResolveRevealedDoor(active), Is.True);
            Assert.That(server.TryResolveRevealedDoor(active), Is.False);
            Assert.That(Seats.Select(server.GetPlayerLevel), Is.All.EqualTo(1));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));
            Assert.That(phases, Is.EqualTo(new[]
            {
                TurnPhase.CharacterPreparation, TurnPhase.StartOfTurnPrep, TurnPhase.KickOpenTheDoor, TurnPhase.LookForTroubleOrLootTheRoom
            }));
        }

        private sealed class DivineCatalog : ICardCatalogLoader
        {
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> enabledExpansionIds, bool verifyManifestHashes)
            {
                var definitions = new Dictionary<string, CardDefinition>
                {
                    ["divine"] = new CardDefinition("divine", "base_game", CardDeckType.Door, CardCategory.Special, 40,
                        timingWindow: CardTimingWindow.ImmediateOnDraw, specialHandlerId: "divine_intervention"),
                    ["treasure"] = new CardDefinition("treasure", "base_game", CardDeckType.Treasure,
                        CardCategory.Equipment, 40)
                };
                return new LoadedCardCatalog(enabledExpansionIds, definitions, new byte[32], 80);
            }
        }

        internal static (TurnStateMachine turn, CardDeckEngine deck, DomainEventBus bus) Create(
            CardCategory doorCategory, PlayerId[] seats = null, CardCategory treasureCategory = CardCategory.Equipment)
        {
            var bus = new DomainEventBus();
            var deck = new CardDeckEngine(Seed, new[]
            {
                new CardDefinition("door", "base_game", CardDeckType.Door, doorCategory, 40),
                new CardDefinition("treasure", "base_game", CardDeckType.Treasure, treasureCategory, 40)
            }, bus);
            var turn = new TurnStateMachine(deck, bus);
            seats ??= Seats;
            if (seats.Length > 0)
                turn.Initialize(Seed, seats);
            return (turn, deck, bus);
        }
    }
}
