using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;
namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class Package567WireTests
    {
        [Test]
        public void TakeoverBallotAndTwentySecondClockSurviveProjectionAndWireRoundTrip()
        {
            var a = new PlayerId(1); var b = new PlayerId(2);
            var seats = new[] {
                new ClientSeatState(a, "A", false, 1, true, 1, 0, false, 0),
                new ClientSeatState(b, "B", false, 2, true, 1, 0, false, 1, hasTakeoverVote: true) };
            var view = new ClientViewState(a, Array.Empty<VisibleCard>(),
                new Dictionary<PlayerId, int> { [a] = 0, [b] = 0 }, Array.Empty<VisibleCard>());
            var state = new ClientMatchState(view, seats, TurnPhase.CombatSubflow, a, 1, 20000, 0);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state.WithClocks(20000, 0)), out var copy), Is.True);
            Assert.That(copy.ReactionRemaining, Is.EqualTo(20000));
            Assert.That(copy.Seats.Single(s => s.Id == b).HasTakeoverVote, Is.True);
            Assert.That(copy.Seats.Single(s => s.Id == a).HasTakeoverVote, Is.False);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state.WithClocks(20001, 0)), out _), Is.False);
        }
        [Test]
        public void MapOrderCommandPreservesTopFirstOrderAndAllowsEmptyDeckConfirmation()
        {
            var seats = new[] { new PlayerId(1), new PlayerId(2) };
            foreach (int count in new[] { 0, 1, 3 })
            {
                var cards = Enumerable.Range(1, count).Reverse()
                    .Select(n => new MatchCardSelection(new CardInstanceId(n))).ToArray();
                var command = new MatchCommand(MatchCommandKind.ApplyMapOrder, cards: cards);
                Assert.That(MatchWireCodec.TryReadCommand(MatchWireCodec.WriteCommand(command, 7, seats), seats, out var copy, out _), Is.True);
                Assert.That(copy.Cards.Select(c => c.Card), Is.EqualTo(cards.Select(c => c.Card)));
            }
        }

        [Test]
        public void AttachedToCardIdSurvivesWireRoundTrip()
        {
            var a = new PlayerId(1);
            var b = new PlayerId(2);
            var hostId = new CardInstanceId(10);
            var enhancerId = new CardInstanceId(11);
            var cheatId = new CardInstanceId(12);
            var hirelingId = new CardInstanceId(13);
            var standaloneId = new CardInstanceId(14);
            var cards = new[] {
                new VisibleCard(hostId, "base_chainsaw", a, CardZone.Equipped, CardDeckType.Treasure, cheated: true),
                new VisibleCard(enhancerId, "base_really_impressive", a, CardZone.Equipped, CardDeckType.Treasure, attachedToCardId: hostId),
                new VisibleCard(cheatId, "base_cheat", a, CardZone.Equipped, CardDeckType.Door, attachedToCardId: hostId),
                new VisibleCard(hirelingId, "base_hireling", a, CardZone.Equipped, CardDeckType.Door, attachedToCardId: hostId),
                new VisibleCard(standaloneId, "base_boots", b, CardZone.Equipped, CardDeckType.Treasure)
            };
            var seats = new[] {
                new ClientSeatState(a, "A", false, 1, true, 1, 0, false, 0),
                new ClientSeatState(b, "B", false, 2, true, 1, 0, false, 0)
            };
            var view = new ClientViewState(a, cards,
                new Dictionary<PlayerId, int> { [a] = 0, [b] = 0 }, Array.Empty<VisibleCard>());
            var state = new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, a, 1, 0, 0);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state), out var copy), Is.True);
            Assert.That(copy.View.Cards.Single(c => c.Id == hostId).AttachedToCardId, Is.Null);
            Assert.That(copy.View.Cards.Single(c => c.Id == enhancerId).AttachedToCardId, Is.EqualTo(hostId));
            Assert.That(copy.View.Cards.Single(c => c.Id == cheatId).AttachedToCardId, Is.EqualTo(hostId));
            Assert.That(copy.View.Cards.Single(c => c.Id == hirelingId).AttachedToCardId, Is.EqualTo(hostId));
            Assert.That(copy.View.Cards.Single(c => c.Id == standaloneId).AttachedToCardId, Is.Null);
        }
    }
}
