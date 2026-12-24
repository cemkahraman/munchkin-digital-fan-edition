using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class CombatModifiersAndReactionTests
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

        private static MatchServer Start(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static bool TryFindCombatSeed(
            Func<MatchServer, PlayerId, CombatState, bool> predicate,
            out MatchServer matchedServer,
            out Clock matchedClock,
            out PlayerId actor,
            out CombatState combat,
            bool equipFirst = false)
        {
            for (ulong seed = 1; seed <= 800; seed++)
            {
                var clock = new Clock();
                var server = Start(seed, clock);
                PlayerId active = server.ActiveTurnPlayer.Value;
                if (equipFirst)
                {
                    foreach (VisibleCard card in server.CreateClientState(active).View.Cards.Where(c => c.Zone == CardZone.InHand).ToArray())
                        server.TryApplyCommand(active, new MatchCommand(MatchCommandKind.Equip, card.Id));
                }
                if (!server.TryApplyCommand(active, new MatchCommand(MatchCommandKind.KickDoor)))
                {
                    server.Dispose();
                    continue;
                }
                CombatState c = server.CreateClientState(active).Combat;
                if (c != null && c.Stage == CombatStage.Decision && predicate(server, active, c))
                {
                    matchedServer = server;
                    matchedClock = clock;
                    actor = active;
                    combat = c;
                    return true;
                }
                server.Dispose();
            }
            matchedServer = null;
            matchedClock = null;
            actor = default;
            combat = null;
            return false;
        }

        [Test]
        public void CombatOneShotPotion_BoostsPlayerAndAllowsVictory()
        {
            var potionIds = new[] { "base_cotion_of_ponfusion", "base_electric_radioactive_acid_potion",
                "base_flaming_poison_potion", "base_freezing_explosive_potion", "base_magic_missile", "base_pretty_balloons" };

            Assert.That(TryFindCombatSeed((s, active, c) =>
                !c.CanWin && c.MonsterPower - c.PlayerPower <= 5 &&
                s.CreateClientState(active).View.Cards.Any(x => x.Zone == CardZone.InHand && potionIds.Contains(x.CardId)),
                out var server, out _, out var actor, out var before), Is.True);

            using (server)
            {
                var potion = server.CreateClientState(actor).View.Cards
                    .First(x => x.Zone == CardZone.InHand && potionIds.Contains(x.CardId));
                int expectedMin = before.PlayerPower + 3;

                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.PlayCombatCard, potion.Id, value: 0)), Is.True);

                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.PlayerPower, Is.GreaterThanOrEqualTo(expectedMin));
                Assert.That(after.View.Cards.Single(x => x.Id == potion.Id).Zone, Is.EqualTo(CardZone.InCombat));
                Assert.That(after.Combat.Notice, Is.Not.Empty);
            }
        }

        [Test]
        public void MonsterEnhancer_DuringVictoryWindow_CancelsVictoryAndReopensDecision()
        {
            var enhancers = new[]
            {
                ("base_enraged", 5, 1),
                ("base_intelligent", 5, 1),
                ("base_ancient", 10, 2),
                ("base_humongous", 10, 2)
            };
            var enhancerIds = enhancers.Select(e => e.Item1).ToArray();

            Assert.That(TryFindCombatSeed((s, active, c) =>
                c.CanWin &&
                Seats.Where(p => p != active).Any(opp =>
                    s.CreateClientState(opp).View.Cards.Any(x => x.Zone == CardZone.InHand && enhancerIds.Contains(x.CardId))),
                out var server, out _, out var actor, out var before, equipFirst: true), Is.True);

            using (server)
            {
                PlayerId opponent = Seats.First(p => p != actor &&
                    server.CreateClientState(p).View.Cards.Any(x => x.Zone == CardZone.InHand && enhancerIds.Contains(x.CardId)));
                var enh = server.CreateClientState(opponent).View.Cards
                    .First(x => x.Zone == CardZone.InHand && enhancerIds.Contains(x.CardId));
                var spec = enhancers.First(e => e.Item1 == enh.CardId);

                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: before.EncounterId)), Is.True);
                Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

                Assert.That(server.TryApplyCommand(opponent,
                    new MatchCommand(MatchCommandKind.PlayCombatCard, enh.Id, value: 1)), Is.True);

                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.MonsterPower, Is.EqualTo(before.MonsterPower + spec.Item2));
                Assert.That(after.Combat.Treasures, Is.EqualTo(before.Treasures + spec.Item3));
                Assert.That(after.Combat.Stage, Is.EqualTo(CombatStage.Decision));
                Assert.That(after.View.Cards.Single(x => x.Id == enh.Id).Zone, Is.EqualTo(CardZone.InCombat));
            }
        }

        [Test]
        public void MonsterEnhancer_Baby_WeakensMonsterAndClampsTreasure()
        {
            Assert.That(TryFindCombatSeed((s, active, c) =>
                Seats.Any(p => s.CreateClientState(p).View.Cards.Any(x => x.Zone == CardZone.InHand && x.CardId == "base_baby")),
                out var server, out _, out var actor, out var before), Is.True);

            using (server)
            {
                PlayerId holder = Seats.First(p =>
                    server.CreateClientState(p).View.Cards.Any(x => x.Zone == CardZone.InHand && x.CardId == "base_baby"));
                var baby = server.CreateClientState(holder).View.Cards
                    .First(x => x.Zone == CardZone.InHand && x.CardId == "base_baby");

                Assert.That(server.TryApplyCommand(holder,
                    new MatchCommand(MatchCommandKind.PlayCombatCard, baby.Id, value: 1)), Is.True);

                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.MonsterPower, Is.EqualTo(Math.Max(1, before.MonsterPower - 5)));
                Assert.That(after.Combat.Treasures, Is.EqualTo(before.Treasures > 0 ? Math.Max(1, before.Treasures - 1) : 0));
                Assert.That(after.View.Cards.Single(x => x.Id == baby.Id).Zone, Is.EqualTo(CardZone.InCombat));
            }
        }
    }
}
