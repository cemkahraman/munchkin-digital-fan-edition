using System.Linq;
using System.Collections.Generic;
using Munchkin.Application.Match;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Contracts;
using Munchkin.Tests.EditMode.Match;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class TurnPauseAndAutosaveTriggerTests
    {
        [Test]
        public void CharitySurvivesAReconnectAndCompletionIsEmittedOnce()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            PlayerId active = server.ActiveTurnPlayer.Value;
            server.TryKickOpenTheDoor(active);
            server.ResolveCombatVictory(1);
            server.TryEndTurn(active);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.Charity));
            int completions = 0;
            using var subscription = fixture.Events.Subscribe<OnTurnCompleted>((in OnTurnCompleted turn) => completions++);
            var before = fixture.Hand(active).Select(card => card.Id).ToArray();
            PlayerId missing = fixture.Seats.First(seat => seat != active);
            byte[] token = server.GetSeatSessionToken(missing);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnPaused));
            var distribution = before.Take(before.Length - 5).Select(id => new CharityDistribution(id, missing)).ToArray();
            Assert.That(server.TryDistributeCharity(active, distribution), Is.False);
            Assert.That(server.TryAdvanceTurn(), Is.False);
            Assert.That(completions, Is.Zero);
            Assert.That(server.TryReconnect(missing, token), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.Charity));
            Assert.That(fixture.Hand(active).Select(card => card.Id), Is.EqualTo(before));
            Assert.That(server.TryDistributeCharity(active, distribution), Is.True);
            Assert.That(completions, Is.Zero);
            Assert.That(server.TryAdvanceTurn(), Is.True);
            Assert.That(server.TryAdvanceTurn(), Is.False);
            Assert.That(completions, Is.EqualTo(1));
        }

        [Test]
        public void DisconnectCancelsContentionAndPreservesTheTwentySecondWindow()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            PlayerId active = server.ActiveTurnPlayer.Value;
            PlayerId missing = fixture.Seats.First(seat => seat != active);
            server.TryKickOpenTheDoor(active);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(missing);
            server.TryBeginCombatVictory(1);
            PlayerId reactor = fixture.Seats.First(seat => seat != active && seat != missing);
            var card = fixture.Hand(reactor).First(item => item.CardId == "response");
            server.QueuePostCombatReaction(reactor, card.Id, 0);
            server.DrainCommands();
            server.UpdateConnections();
            fixture.Clock.CurrentTicks += 2000;
            server.AdvancePostCombatWindow();
            Assert.That(server.AcceptedReactionCard, Is.Null);
            Assert.That(fixture.Hand(reactor).Any(item => item.Id == card.Id), Is.True);
            server.TryReconnect(missing, server.GetSeatSessionToken(missing));
            Assert.That(server.ReactionRemainingMilliseconds, Is.EqualTo(20000));
            fixture.Clock.CurrentTicks += 20150;
            server.AdvancePostCombatWindow();
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void EscapeWindowPreservesRemainingTimeWhileCombatClockExcludesReconnectTime()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            server.TryKickOpenTheDoor(server.ActiveTurnPlayer.Value);
            fixture.Clock.CurrentTicks = 6500;
            Assert.That(server.TryBeginEscapeResponseWindow(), Is.True);
            fixture.Clock.CurrentTicks = 10000;
            var missing = fixture.Seats[2];
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(6500));
            fixture.Clock.CurrentTicks = 12500;
            Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(10000));
            server.TryReconnect(missing, server.GetSeatSessionToken(missing));
            Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(6500));
            fixture.Clock.CurrentTicks += 25;
            Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(10025));
            Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(6475));
        }

        [Test]
        public void CompletionRequiresSettledTurnAndOverlappingPausesPreserveThePhase()
        {
            using var fixture = new SprintThreeFixture();
            var deck = new Munchkin.Foundation.Cards.CardDeckEngine(17,
                fixture.LoadAndValidate(new[] { "base_game" }, true), fixture.Events);
            var turn = new TurnStateMachine(deck, fixture.Events);
            turn.Initialize(17, fixture.Seats);
            var pause = new TurnPauseController(turn);
            var trigger = new TurnEndAutosaveTrigger(turn, fixture.Events);
            Assert.That(trigger.TryComplete(false, false, false), Is.False);
            Assert.That(pause.Set(TurnPauseReason.Reconnect, true), Is.True);
            Assert.That(pause.Set(TurnPauseReason.MandatoryChoice, true), Is.True);
            pause.Set(TurnPauseReason.Reconnect, false);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.TurnPaused));
            pause.Set(TurnPauseReason.MandatoryChoice, false);
            Assert.That(turn.Phase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
            turn.TryKickOpenTheDoor(turn.ActivePlayer, out _);
            turn.TryFinishDeathLooting(true);
            Assert.That(trigger.TryComplete(true, false, false), Is.False);
            Assert.That(trigger.TryComplete(false, true, false), Is.False);
            Assert.That(trigger.TryComplete(false, false, true), Is.False);
            Assert.That(trigger.TryComplete(false, false, false), Is.True);
            Assert.That(trigger.TryComplete(false, false, false), Is.False);
        }

        [Test]
        public void ReconnectInvalidatesReactionCommandsStillWaitingInTheQueue()
        {
            using var fixture = new SprintThreeFixture();
            var server = fixture.Server;
            server.TryKickOpenTheDoor(server.ActiveTurnPlayer.Value);
            server.TryBeginCombatVictory(1);
            PlayerId missing = fixture.Seats.First(seat => seat != server.ActiveTurnPlayer);
            var card = fixture.Hand(missing).First(item => item.CardId == "response");
            server.QueuePostCombatReaction(missing, card.Id, 0);
            fixture.Clock.CurrentTicks = 10000;
            fixture.KeepConnectedExcept(missing);
            server.UpdateConnections();
            server.TryReconnect(missing, server.GetSeatSessionToken(missing));
            server.DrainCommands();
            fixture.Clock.CurrentTicks += 150;
            server.AdvancePostCombatWindow();
            Assert.That(server.AcceptedReactionCard, Is.Null);
            Assert.That(fixture.Hand(missing).Any(item => item.Id == card.Id), Is.True);
        }

        [Test]
        public void TurnCompletionListenerCannotReenterAdvance()
        {
            using var fixture = new SprintThreeFixture();
            fixture.FinishTurn();
            int completions = 0;
            using var subscription = fixture.Events.Subscribe<OnTurnCompleted>((in OnTurnCompleted turn) =>
            {
                completions++;
                Assert.That(fixture.Server.TryAdvanceTurn(), Is.False);
            });
            Assert.That(fixture.Server.TryAdvanceTurn(), Is.True);
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(fixture.Server.CurrentTurnNumber, Is.EqualTo(2));
        }

        [Test]
        public void ReconnectDuringMandatoryDwarfChoiceKeepsTheOriginalCombatMilliseconds()
        {
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            for (ulong seed = 1; seed <= 32; seed++)
            {
                var clock = new SprintThreeFixture.TestClock();
                using var server = new MatchServer(seats[0], new ForcedChoiceCatalog(), new ServerClock(), clock, new DomainEventBus());
                foreach (PlayerId seat in seats.Skip(1))
                    server.Lobby.TryJoin(seat);
                foreach (PlayerId seat in seats)
                {
                    server.Lobby.TrySetProfile(seat, "Seat " + seat.Value, LobbyGender.Male);
                    server.Lobby.TrySetReady(seat, true);
                }
                server.TryStartPrepared(seats[0], seed);
                PlayerId active = server.ActiveTurnPlayer.Value;
                var cards = server.GetClientUpdate(active).View.Cards;
                if (!new[] { "dwarf", "helm", "armor" }.All(key => cards.Any(card => card.CardId == key)))
                    continue;
                CardInstanceId dwarf = cards.First(card => card.CardId == "dwarf").Id;
                CardInstanceId helm = cards.First(card => card.CardId == "helm").Id;
                CardInstanceId armor = cards.First(card => card.CardId == "armor").Id;
                server.TryPlayIdentityCard(active, dwarf);
                server.TryEquipItem(active, helm);
                server.TryEquipItem(active, armor);
                server.TryKickOpenTheDoor(active);
                clock.CurrentTicks = 300;
                Assert.That(server.TryApplyForcedIdentityLoss(active, dwarf), Is.True);
                Assert.That(server.IsCombatChoicePending, Is.True);
                PlayerId missing = seats.First(seat => seat != active && seat != seats[0]);
                clock.CurrentTicks = 10000;
                foreach (PlayerId seat in seats.Where(seat => seat != missing))
                    server.RecordHeartbeat(seat);
                server.UpdateConnections();
                clock.CurrentTicks = 15000;
                Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(300));
                server.TryReconnect(missing, server.GetSeatSessionToken(missing));
                Assert.That(server.IsCombatChoicePending, Is.True);
                Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(300));
                Assert.That(server.TryResolveBigItemChoice(active, helm), Is.True);
                clock.CurrentTicks += 25;
                Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(325));
                return;
            }
            Assert.Fail("No deterministic race/equipment setup was found.");
        }

        private sealed class ForcedChoiceCatalog : ICardCatalogLoader
        {
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> expansions, bool verifyManifestHashes)
            {
                var cards = new Dictionary<string, CardDefinition>
                {
                    ["monster"] = new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster, 24),
                    ["dwarf"] = new CardDefinition("dwarf", "base_game", CardDeckType.Treasure, CardCategory.Race, 12,
                        specialHandlerId: "race_dwarf"),
                    ["helm"] = new CardDefinition("helm", "base_game", CardDeckType.Treasure, CardCategory.Equipment, 12,
                        slot: CardSlot.Head, isBig: true),
                    ["armor"] = new CardDefinition("armor", "base_game", CardDeckType.Treasure, CardCategory.Equipment, 12,
                        slot: CardSlot.Armor, isBig: true)
                };
                return new LoadedCardCatalog(expansions, cards, new byte[32], 60);
            }
        }
    }
}
