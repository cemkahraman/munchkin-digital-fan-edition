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
                // Reward settlement is isolated from combat strength; all hands and discard piles remain real.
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
            internal CardInstance Cost(PlayerId seat) => Deck.Cards.First(c => c.OwnerId == seat && c.Zone == CardZone.InHand);
            internal PendingTreasureDrawState Pending => Server.CreateClientState(Owner).PendingTreasureDraw;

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
        public void ClericChoosesTopDiscardWithOwnHandCostThenCanDrawTheNextRewardNormally()
        {
            using var fixture = new Fixture();
            var topFirst = fixture.DiscardTreasures(2);
            int handBefore = fixture.HandCount(Owner);
            Assert.That(fixture.Queue(2), Is.True);
            var pending = fixture.Pending;
            Assert.That(pending.Recipient, Is.EqualTo(Owner));
            Assert.That(pending.Remaining, Is.EqualTo(2));
            Assert.That(pending.CanResurrect, Is.True);
            Assert.That(pending.ResurrectCard.Value.Id, Is.EqualTo(topFirst[0].Id));
            var payment = fixture.Cost(Owner);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, payment.Id, pending.Revision), Is.True);
            Assert.That(payment.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(topFirst[0].Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(topFirst[0].OwnerId, Is.EqualTo(Owner));
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(handBefore));
            pending = fixture.Pending;
            Assert.That(pending.Remaining, Is.EqualTo(1));
            Assert.That(pending.ResurrectCard.Value.Id, Is.EqualTo(topFirst[1].Id));
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, revision: pending.Revision), Is.True);
            Assert.That(fixture.Server.IsTreasureDrawPending, Is.False);
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(handBefore + 1));
            Assert.That(fixture.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(fixture.Server.ActionNotice, Does.Contain(topFirst[0].Definition.TitleTr));
        }

        [Test]
        public void ResurrectionCostsNeverBecomeResurrectionCandidatesInTheSameRewardBatch()
        {
            using var fixture = new Fixture();
            var original = fixture.DiscardTreasures(1).Single();
            var payment = fixture.Cost(Owner);
            int before = fixture.HandCount(Owner);
            Assert.That(fixture.Queue(3), Is.True);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, payment.Id, fixture.Pending.Revision), Is.True);
            Assert.That(original.OwnerId, Is.EqualTo(Owner));
            Assert.That(payment.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(fixture.Server.IsTreasureDrawPending, Is.False,
                "Once the original discard snapshot is exhausted, the remaining rewards are ordinary draws.");
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before + 2));
            Assert.That(fixture.Deck.ReadDiscard(payment.DeckType).Any(c => c.Id == payment.Id), Is.True);
        }

        [Test]
        public void OwnerCompletesAllRewardChoicesBeforeTheClericHelperReceivesAChoice()
        {
            using var fixture = new Fixture(helperCleric: true);
            var top = fixture.DiscardTreasures(3)[0];
            int ownerBefore = fixture.HandCount(Owner), helperBefore = fixture.HandCount(Helper);
            Assert.That(fixture.Queue(2, 1), Is.True);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Helper, revision: fixture.Pending.Revision), Is.False);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, revision: fixture.Pending.Revision), Is.True);
            Assert.That(fixture.Pending.Recipient, Is.EqualTo(Owner));
            Assert.That(fixture.Pending.Remaining, Is.EqualTo(1));
            Assert.That(fixture.HandCount(Helper), Is.EqualTo(helperBefore));
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, revision: fixture.Pending.Revision), Is.True);
            Assert.That(fixture.Pending.Recipient, Is.EqualTo(Helper));
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(ownerBefore + 2));
            var payment = fixture.Cost(Helper);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Helper, payment.Id, fixture.Pending.Revision), Is.True);
            Assert.That(top.OwnerId, Is.EqualTo(Helper));
            Assert.That(fixture.HandCount(Helper), Is.EqualTo(helperBefore));
            Assert.That(fixture.Server.IsTreasureDrawPending, Is.False);
        }

        [Test]
        public void WrongActorWrongCostAndStaleRevisionCannotPayOrReceiveTwice()
        {
            using var fixture = new Fixture();
            var top = fixture.DiscardTreasures(2)[0];
            var payment = fixture.Cost(Owner);
            var foreignPayment = fixture.Cost(Observer);
            Assert.That(fixture.Queue(2), Is.True);
            int revision = fixture.Pending.Revision;
            int before = fixture.HandCount(Owner);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Helper, payment.Id, revision), Is.False);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, foreignPayment.Id, revision), Is.False);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, payment.Id, revision - 1), Is.False);
            Assert.That(payment.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(top.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before));
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, payment.Id, revision), Is.True);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, payment.Id, revision), Is.False);
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before));
            Assert.That(fixture.Pending.Revision, Is.GreaterThan(revision));
        }

        [Test]
        public void OrdinaryOwnersDrawFirstAndOnlyThenDoesTheClericHelperChoose()
        {
            using var fixture = new Fixture(ownerCleric: false, helperCleric: true);
            fixture.DiscardTreasures(1);
            int before = fixture.HandCount(Owner), helperBefore = fixture.HandCount(Helper);
            Assert.That(fixture.Queue(3, 1), Is.True);
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before + 3));
            Assert.That(fixture.HandCount(Helper), Is.EqualTo(helperBefore));
            Assert.That(fixture.Pending.Recipient, Is.EqualTo(Helper));
        }

        [Test]
        public void ClericBotDriverTakesOrdinaryRewardsThroughTwoCommittedDecisionsWithoutConsumingTheDiscard()
        {
            using var fixture = new Fixture(ownerCleric: false, helperCleric: true, helperBot: true);
            var discard = fixture.DiscardTreasures(1).Single();
            int before = fixture.HandCount(Owner), botBefore = fixture.HandCount(Helper);
            Assert.That(fixture.Queue(2, 2), Is.True);
            Assert.That(fixture.Pending.Recipient, Is.EqualTo(Helper));
            Assert.That(fixture.Server.TryStepLocalBot(), Is.True);
            Assert.That(fixture.Pending.Remaining, Is.EqualTo(1));
            Assert.That(fixture.Server.TryStepLocalBot(), Is.True);
            Assert.That(fixture.Server.IsTreasureDrawPending, Is.False);
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before + 2));
            Assert.That(fixture.HandCount(Helper), Is.EqualTo(botBefore + 2));
            Assert.That(discard.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void EmptyDiscardNeverOpensAnUnanswerableClericChoice()
        {
            using var fixture = new Fixture(helperCleric: true);
            int before = fixture.HandCount(Owner), helperBefore = fixture.HandCount(Helper);
            Assert.That(fixture.Deck.ReadDiscard(CardDeckType.Treasure), Is.Empty);
            Assert.That(fixture.Queue(2, 1), Is.False);
            Assert.That(fixture.Pending, Is.Null);
            Assert.That(fixture.HandCount(Owner), Is.EqualTo(before + 2));
            Assert.That(fixture.HandCount(Helper), Is.EqualTo(helperBefore + 1));
            Assert.That(fixture.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void MidFightRewardChoiceDoesNotFinishTheRemainingCombat()
        {
            using var fixture = new Fixture();
            fixture.DiscardTreasures(1);
            Assert.That(fixture.Queue(1, finishCombat: false), Is.True);
            Assert.That(fixture.Server.TryResolveTreasureDraw(Owner, revision: fixture.Pending.Revision), Is.True);
            Assert.That(fixture.Pending, Is.Null);
            Assert.That(fixture.Server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(fixture.Server.IsCombatChoicePending, Is.False);
        }
    }
}
