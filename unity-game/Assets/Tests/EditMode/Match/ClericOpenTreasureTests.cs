using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class ClericOpenTreasureTests
    {
        private static readonly PlayerId Owner = new PlayerId(1);
        private static readonly PlayerId Helper = new PlayerId(2);
        private static readonly PlayerId Observer = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; } = 10000;
            public DateTime UtcNow => new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
            public double ElapsedMillisecondsSince(long since) => CurrentTicks - since;
        }

        private sealed class Fixture : IDisposable
        {
            internal readonly MatchServer Server;
            internal readonly CardDeckEngine Deck;

            internal Fixture(bool ownerCleric = true, bool helperCleric = false, bool helperBot = false)
            {
                var clock = new Clock();
                Server = new MatchServer(Owner, new Catalog(), clock, clock, new DomainEventBus());
                LobbySessionStateTests.Ready(Server.Lobby, Owner);
                if (helperBot)
                    Assert.That(Server.Lobby.TryAddBot(Owner, Helper, "Bot helper", LobbyGender.Male), Is.True);
                else
                {
                    Assert.That(Server.Lobby.TryJoin(Helper), Is.True);
                    LobbySessionStateTests.Ready(Server.Lobby, Helper);
                }
                Assert.That(Server.Lobby.TryJoin(Observer), Is.True);
                LobbySessionStateTests.Ready(Server.Lobby, Observer);
                Assert.That(Server.TryStart(Owner, 53), Is.True);
                Deck = (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Server);
                if (ownerCleric) EquipCleric(Owner);
                if (helperCleric) EquipCleric(Helper);
                foreach (var seat in Server.Lobby.Seats)
                    Assert.That(Server.TrySetPreparationReady(seat.Id, true), Is.True);
                var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Server);
                typeof(TurnStateMachine).GetField("<Phase>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(turn, TurnPhase.CombatSubflow);
            }

            private void EquipCleric(PlayerId seat)
            {
                var card = Deck.Cards.First(c => c.OwnerId == seat && c.Zone == CardZone.InHand && c.Definition.Category == CardCategory.Class);
                Assert.That(Server.TryPlayIdentityCard(seat, card.Id), Is.True);
            }

            internal CardInstance[] DiscardTreasures(int count)
            {
                var drawn = Deck.Draw(CardDeckType.Treasure, Observer, count).ToArray();
                Assert.That(drawn.Length, Is.EqualTo(count));
                foreach (var card in drawn)
                    Assert.That(Deck.TryMove(card.Id, CardZone.InDiscard, null), Is.True);
                return drawn.Reverse().ToArray();
            }

            internal int HandCount(PlayerId seat) => Deck.Cards.Count(c => c.OwnerId == seat && c.Zone == CardZone.InHand);

            internal bool Queue(int ownerCount, int helperCount = 0, bool finishCombat = true)
            {
                return (bool)typeof(MatchServer).GetMethod("QueueOpenTreasureRewards", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(Server, new object[] { Owner, ownerCount, helperCount > 0 ? (PlayerId?)Helper : null, helperCount, finishCombat });
            }

            public void Dispose() => Server.Dispose();
        }

        private sealed class Catalog : ICardCatalogLoader
        {
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> expansions, bool validate)
            {
                var definitions = Enumerable.Range(1, 80).ToDictionary(index => "treasure_" + index,
                    index => new CardDefinition("treasure_" + index, "base_game", CardDeckType.Treasure,
                        CardCategory.Equipment, titleTr: "Hazine " + index));
                definitions.Add("cleric", new CardDefinition("cleric", "base_game", CardDeckType.Door, CardCategory.Class,
                    copyCount: 40, specialHandlerId: "class_cleric", titleTr: "Keşiş"));
                return new LoadedCardCatalog(expansions, definitions, new byte[32], 120);
            }
        }

        [Test]
        public void ClericResurrectionIsDisabledForTreasureRewardsAndDrawsDirectly()
        {
            using var f = new Fixture(ownerCleric: true);
            var discard = f.DiscardTreasures(2);
            int before = f.HandCount(Owner);
            Assert.That(f.Queue(2, 0, finishCombat: true), Is.False);
            Assert.That(f.Server.IsTreasureDrawPending, Is.False);
            Assert.That(f.HandCount(Owner), Is.EqualTo(before + 2));
            Assert.That(discard[0].Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(f.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void OwnerAndClericHelperBothReceiveExactTreasureCountsWithoutPause()
        {
            using var f = new Fixture(ownerCleric: false, helperCleric: true);
            var discard = f.DiscardTreasures(2);
            int ownerBefore = f.HandCount(Owner);
            int helperBefore = f.HandCount(Helper);
            Assert.That(f.Queue(2, 1, finishCombat: true), Is.False);
            Assert.That(f.Server.IsTreasureDrawPending, Is.False);
            Assert.That(f.HandCount(Owner), Is.EqualTo(ownerBefore + 2));
            Assert.That(f.HandCount(Helper), Is.EqualTo(helperBefore + 1));
            Assert.That(discard[0].Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(f.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void MidFightRewardDoesNotFinishRemainingCombat()
        {
            using var f = new Fixture(ownerCleric: true);
            f.DiscardTreasures(1);
            int before = f.HandCount(Owner);
            Assert.That(f.Queue(1, 0, finishCombat: false), Is.False);
            Assert.That(f.HandCount(Owner), Is.EqualTo(before + 1));
            Assert.That(f.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
        }

        [Test]
        public void ClericBotReceivesOrdinaryTreasureRewardsWithoutPendingChoice()
        {
            using var f = new Fixture(ownerCleric: false, helperCleric: true, helperBot: true);
            var discard = f.DiscardTreasures(1);
            int helperBefore = f.HandCount(Helper);
            Assert.That(f.Queue(0, 2, finishCombat: true), Is.False);
            Assert.That(f.HandCount(Helper), Is.EqualTo(helperBefore + 2));
            Assert.That(discard[0].Zone, Is.EqualTo(CardZone.InDiscard));
        }
    }
}
