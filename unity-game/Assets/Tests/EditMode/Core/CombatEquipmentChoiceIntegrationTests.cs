using System.Collections.Generic;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Core
{
    public sealed class CombatEquipmentChoiceIntegrationTests
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void ForcedDwarfLoss_FreezesCombatTimeUntilOneBigItemIsChosen(bool verifyAfkVote, bool cursedBigItem)
        {
            var clock = new MatchClock();
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            for (ulong seed = 1; seed <= 32; seed++)
            {
                using var server = new MatchServer(seats[0], new Catalog(), new ServerClock(), clock, new DomainEventBus());
                foreach (PlayerId seat in seats.Skip(1))
                    Assert.That(server.Lobby.TryJoin(seat), Is.True);
                foreach (PlayerId seat in seats)
                {
                    Assert.That(server.Lobby.TrySetProfile(seat, $"Seat {seat.Value}", LobbyGender.Male), Is.True);
                    Assert.That(server.Lobby.TrySetReady(seat, true), Is.True);
                }
                Assert.That(server.TryStartPrepared(seats[0], seed), Is.True);
                PlayerId active = server.ActiveTurnPlayer.Value;
                var cards = server.GetClientUpdate(active).View.Cards;
                if (!cards.Any(card => card.CardId == "dwarf") ||
                    !cards.Any(card => card.CardId == "helm") || !cards.Any(card => card.CardId == "armor"))
                    continue;

                var dwarf = cards.First(card => card.CardId == "dwarf").Id;
                var helm = cards.First(card => card.CardId == "helm").Id;
                var armor = cards.First(card => card.CardId == "armor").Id;
                Assert.That(server.TryPlayIdentityCard(active, dwarf), Is.True);
                Assert.That(server.TryEquipItem(active, helm), Is.True);
                Assert.That(server.TryEquipItem(active, armor), Is.True);
                if (cursedBigItem)
                    Assert.That(server.TryApplyCursedThingy(helm), Is.True);
                Assert.That(server.TryKickOpenTheDoor(active), Is.True);
                if (verifyAfkVote)
                    Assert.That(server.TryBeginEscapeResponseWindow(), Is.True);
                else
                    Assert.That(server.TryBeginCombatVictory(1), Is.True);
                clock.CurrentTicks = 300;
                Assert.That(server.TryApplyForcedIdentityLoss(active, dwarf), Is.True);
                if (cursedBigItem)
                {
                    Assert.That(server.IsCombatChoicePending, Is.False);
                    Assert.That(server.GetMandatoryChoiceActor(), Is.EqualTo(active));
                    Assert.That(server.HasCursedThingy(helm), Is.True);
                    Assert.That(server.GetPublicTable().Cards.Single(card => card.Id == armor).Zone, Is.EqualTo(CardZone.InBackpack));
                    clock.CurrentTicks = 900;
                    Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(900));
                    Assert.That(server.ReactionRemainingMilliseconds, Is.EqualTo(19100));
                    return;
                }
                Assert.That(server.IsCombatChoicePending, Is.True);
                Assert.That(server.GetMandatoryChoiceActor(), Is.EqualTo(active));
                if (verifyAfkVote)
                {
                    clock.CurrentTicks = 120001;
                    foreach (PlayerId seat in seats)
                        server.RecordHeartbeat(seat);
                    server.UpdateConnections(server.GetMandatoryChoiceActor());
                    Assert.That(server.HasReconnectVote(active), Is.True);
                    Assert.That(seats.Where(seat => seat != active).Any(server.HasReconnectVote), Is.False);
                    Assert.That(server.EscapeRemainingMilliseconds, Is.EqualTo(9700));
                    return;
                }
                clock.CurrentTicks = 900;
                Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(300));
                Assert.That(server.ReactionRemainingMilliseconds, Is.EqualTo(19700));
                server.ResolveCombatVictory(1);
                Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
                Assert.That(server.TryResolveBigItemChoice(active, helm), Is.True);
                Assert.That(server.IsCombatChoicePending, Is.False);
                Assert.That(server.GetMandatoryChoiceActor(), Is.EqualTo(active));
                Assert.That(server.GetPublicTable().Cards.Single(card => card.Id == armor).Zone, Is.EqualTo(CardZone.InBackpack));
                clock.CurrentTicks = 925;
                Assert.That(server.CombatElapsedMilliseconds, Is.EqualTo(325));
                Assert.That(server.ReactionRemainingMilliseconds, Is.EqualTo(19675));
                return;
            }
            Assert.Fail("The deterministic fixture did not produce the equipment and race setup.");
        }

        private sealed class MatchClock : IMonotonicClock
        {
            public long CurrentTicks { get; set; }
            public double ElapsedMillisecondsSince(long startTicks) => CurrentTicks - startTicks;
        }

        private sealed class Catalog : ICardCatalogLoader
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
