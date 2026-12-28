using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Networking
{
    public sealed class RuleChoiceWireTests
    {
        private static readonly PlayerId A = new PlayerId(1), B = new PlayerId(2), C = new PlayerId(3);
        private static ClientMatchState State(PendingTreasureDrawState treasure = null, PendingOrcCurseState curse = null)
        {
            var seats = new[] {
                new ClientSeatState(A, "A", false, 1, true, 3, 0, false, 0),
                new ClientSeatState(B, "B", false, 2, true, 3, 0, false, 0),
                new ClientSeatState(C, "C", false, 1, true, 3, 0, false, 0)
            };
            var view = new ClientViewState(A, Array.Empty<VisibleCard>(),
                new Dictionary<PlayerId, int> { [A] = 3, [B] = 3, [C] = 3 }, Array.Empty<VisibleCard>());
            return new ClientMatchState(view, seats, TurnPhase.CombatSubflow, A, 4, 0, 0,
                pendingTreasureDraw: treasure, pendingOrcCurse: curse);
        }

        [Test]
        public void OpenTreasureChoicePreservesItsRecipientRevisionAndPublicDiscardCandidate()
        {
            var candidate = new VisibleCard(new CardInstanceId(31), "treasure_top", null, CardZone.InDiscard, CardDeckType.Treasure);
            var pending = new PendingTreasureDrawState(B, 2, true, 19, candidate);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(State(treasure: pending)), out var copy), Is.True);
            Assert.That(copy.PendingTreasureDraw.Recipient, Is.EqualTo(B));
            Assert.That(copy.PendingTreasureDraw.Remaining, Is.EqualTo(2));
            Assert.That(copy.PendingTreasureDraw.Revision, Is.EqualTo(19));
            Assert.That(copy.PendingTreasureDraw.ResurrectCard.Value.Id, Is.EqualTo(candidate.Id));
            Assert.That(copy.PendingTreasureDraw.CanResurrect, Is.True);
            Assert.That(copy.View.Cards, Is.Empty);
        }

        [Test]
        public void OrcChoicePreservesTheCasterChosenTargetAndDecisionRevision()
        {
            var curse = new VisibleCard(new CardInstanceId(21), "targeted_curse", A, CardZone.Resolving, CardDeckType.Door);
            var pending = new PendingOrcCurseState(A, B, curse, new CardInstanceId(15), 8, true);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(State(curse: pending)), out var copy), Is.True);
            Assert.That(copy.PendingOrcCurse.Source, Is.EqualTo(A));
            Assert.That(copy.PendingOrcCurse.Target, Is.EqualTo(B));
            Assert.That(copy.PendingOrcCurse.ChosenTarget.Value, Is.EqualTo(15));
            Assert.That(copy.PendingOrcCurse.Revision, Is.EqualTo(8));
            Assert.That(copy.PendingOrcCurse.CanPay, Is.True);
            Assert.That(copy.View.Cards, Is.Empty, "The public played curse must not expose the rest of its caster's hand.");
        }

        [Test]
        public void CountdownRoundingPreservesEachPendingRuleDecision()
        {
            var candidate = new VisibleCard(new CardInstanceId(31), "top", null, CardZone.InDiscard, CardDeckType.Treasure);
            var treasure = new PendingTreasureDrawState(B, 2, true, 19, candidate);
            var rounded = State(treasure: treasure).WithClocks(7000, 9000);
            Assert.That(rounded.PendingTreasureDraw, Is.SameAs(treasure));
            var card = new VisibleCard(new CardInstanceId(21), "curse", A, CardZone.Resolving, CardDeckType.Door);
            var curse = new PendingOrcCurseState(A, B, card, default, 3, true);
            Assert.That(State(curse: curse).WithClocks(7000, 9000).PendingOrcCurse, Is.SameAs(curse));
        }

        [Test]
        public void RuleResponsesCarryTheVersionedDecisionRatherThanOnlyAButtonLabel()
        {
            var seats = new[] { A, B, C };
            var command = new MatchCommand(MatchCommandKind.ResolveOrcCurse, value: 1, seed: 25);
            Assert.That(MatchWireCodec.TryReadCommand(MatchWireCodec.WriteCommand(command, 2, seats), seats,
                out var copy, out _), Is.True);
            Assert.That(copy.Kind, Is.EqualTo(MatchCommandKind.ResolveOrcCurse));
            Assert.That(copy.Value, Is.EqualTo(1));
            Assert.That(copy.Seed, Is.EqualTo(25));
        }

        [Test]
        public void GenerosityChoicePreservesTargetRemainingOpponentsOrderFlagAndRevision()
        {
            var seats = new[] {
                new ClientSeatState(A, "A", false, 1, true, 3, 0, false, 0),
                new ClientSeatState(B, "B", false, 2, true, 3, 0, false, 0),
                new ClientSeatState(C, "C", false, 1, true, 3, 0, false, 0)
            };
            var view = new ClientViewState(A, Array.Empty<VisibleCard>(),
                new Dictionary<PlayerId, int> { [A] = 3, [B] = 3, [C] = 3 }, Array.Empty<VisibleCard>());
            var pendingStage1 = new PendingGenerosityState(A, new[] { C, B }, 12, orderConfirmed: false);
            var state1 = new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, A, 2, 0, 0,
                pendingGenerosity: pendingStage1);

            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state1), out var copy1), Is.True);
            Assert.That(copy1.PendingGenerosity, Is.Not.Null);
            Assert.That(copy1.PendingGenerosity.Target, Is.EqualTo(A));
            Assert.That(copy1.PendingGenerosity.RemainingOpponents, Is.EqualTo(new[] { C, B }));
            Assert.That(copy1.PendingGenerosity.Revision, Is.EqualTo(12));
            Assert.That(copy1.PendingGenerosity.OrderConfirmed, Is.False);

            var pendingStage2 = new PendingGenerosityState(A, new[] { C, B }, 13, orderConfirmed: true);
            var state2 = new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, A, 2, 0, 0,
                pendingGenerosity: pendingStage2);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state2), out var copy2), Is.True);
            Assert.That(copy2.PendingGenerosity.OrderConfirmed, Is.True);
            Assert.That(state2.WithClocks(5000, 4000).PendingGenerosity, Is.SameAs(pendingStage2));

            var seatIds = new[] { A, B, C };
            var orderCmd = new MatchCommand(MatchCommandKind.ResolveGenerosity, value: 1, seed: 12, text: "3,2");
            Assert.That(MatchWireCodec.TryReadCommand(MatchWireCodec.WriteCommand(orderCmd, 1, seatIds), seatIds,
                out var orderCopy, out _), Is.True);
            Assert.That(orderCopy.Kind, Is.EqualTo(MatchCommandKind.ResolveGenerosity));
            Assert.That(orderCopy.Value, Is.EqualTo(1));
            Assert.That(orderCopy.Text, Is.EqualTo("3,2"));
            Assert.That(orderCopy.Seed, Is.EqualTo(12));

            var itemCmd = new MatchCommand(MatchCommandKind.ResolveGenerosity, new CardInstanceId(44), target: C, value: 0, seed: 13);
            Assert.That(MatchWireCodec.TryReadCommand(MatchWireCodec.WriteCommand(itemCmd, 2, seatIds), seatIds,
                out var itemCopy, out _), Is.True);
            Assert.That(itemCopy.Kind, Is.EqualTo(MatchCommandKind.ResolveGenerosity));
            Assert.That(itemCopy.Card.Value, Is.EqualTo(44));
            Assert.That(itemCopy.Target, Is.EqualTo(C));
            Assert.That(itemCopy.Seed, Is.EqualTo(13));
        }
    }
}
