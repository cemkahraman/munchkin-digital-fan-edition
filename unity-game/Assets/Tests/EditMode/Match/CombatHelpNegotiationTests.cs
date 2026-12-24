using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class CombatHelpNegotiationTests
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

        private static MatchServer Start(ulong seed, Clock clock, bool bots = false)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            if (bots)
            {
                server.Lobby.TryAddBot(Host, Guest, "Bot 2", LobbyGender.Male);
                server.Lobby.TryAddBot(Host, Other, "Bot 3", LobbyGender.Female);
            }
            else
            {
                server.Lobby.TryJoin(Guest);
                server.Lobby.TryJoin(Other);
                LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            }
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static void Advance(MatchServer server, Clock clock, int ms)
        {
            clock.CurrentTicks += ms;
            server.RecordHeartbeat(Host);
            server.RecordHeartbeat(Guest);
            server.RecordHeartbeat(Other);
            server.AdvanceCombat();
        }

        private static bool TryFindCombat(bool bots, out MatchServer server, out Clock clock, out PlayerId actor, out CombatState combat)
        {
            for (ulong seed = 1; seed <= 2000; seed++)
            {
                var c = new Clock();
                var s = Start(seed, c, bots);
                PlayerId active = s.ActiveTurnPlayer.Value;
                if (bots && active != Host) { s.Dispose(); continue; }
                if (!s.TryApplyCommand(active, new MatchCommand(MatchCommandKind.KickDoor)))
                {
                    s.Dispose();
                    continue;
                }
                CombatState battle = s.CreateClientState(active).Combat;
                if (battle != null && battle.Stage == CombatStage.Decision && battle.Treasures >= 1)
                {
                    server = s; clock = c; actor = active; combat = battle;
                    return true;
                }
                s.Dispose();
            }
            server = null; clock = null; actor = default; combat = null;
            return false;
        }

        [Test]
        public void HumanHelpOffer_AcceptCombinesPowerSplitsTreasuresAndRoundTripsWire()
        {
            Assert.That(TryFindCombat(bots: false, out var server, out var clock, out var actor, out var before), Is.True);
            using (server)
            {
                PlayerId helper = Seats.First(p => p != actor);
                int actorHandBefore = server.CreateClientState(actor).View.HandCounts[actor];
                int helperHandBefore = server.CreateClientState(helper).View.HandCounts[helper];
                int offer = 1;

                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.OfferCombatHelp, target: helper, value: offer)), Is.True);
                Assert.That(server.CreateClientState(actor).Combat.PendingHelper, Is.EqualTo(helper));

                Assert.That(server.TryApplyCommand(helper,
                    new MatchCommand(MatchCommandKind.RespondCombatHelp, value: 1)), Is.True);

                var afterJoin = server.CreateClientState(actor);
                Assert.That(afterJoin.Combat.Helper, Is.EqualTo(helper));
                Assert.That(afterJoin.Combat.HelperTreasureShare, Is.EqualTo(offer));
                Assert.That(afterJoin.Combat.PlayerPower, Is.GreaterThan(before.PlayerPower));

                // Wire codec round-trip
                Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(afterJoin), out var decoded), Is.True);
                Assert.That(decoded.Combat.Helper, Is.EqualTo(helper));
                Assert.That(decoded.Combat.HelperTreasureShare, Is.EqualTo(offer));

                // If combined power can win, verify split treasure award
                if (afterJoin.Combat.CanWin)
                {
                    Assert.That(server.TryApplyCommand(actor,
                        new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: afterJoin.Combat.EncounterId)), Is.True);
                    Advance(server, clock, 20200);
                    Assert.That(server.CreateClientState(helper).View.HandCounts[helper], Is.EqualTo(helperHandBefore + offer));
                    Assert.That(server.CreateClientState(actor).View.HandCounts[actor],
                        Is.EqualTo(actorHandBefore + Math.Max(0, afterJoin.Combat.Treasures - offer)));
                }
            }
        }

        [Test]
        public void HumanHelpOffer_DeclineClearsPendingAndLeavesSoloPower()
        {
            Assert.That(TryFindCombat(bots: false, out var server, out _, out var actor, out var before), Is.True);
            using (server)
            {
                PlayerId target = Seats.First(p => p != actor);
                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.OfferCombatHelp, target: target, value: 1)), Is.True);
                Assert.That(server.TryApplyCommand(target,
                    new MatchCommand(MatchCommandKind.RespondCombatHelp, value: 0)), Is.True);

                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.PendingHelper, Is.Null);
                Assert.That(after.Combat.Helper, Is.Null);
                Assert.That(after.Combat.PlayerPower, Is.EqualTo(before.PlayerPower));
            }
        }

        [Test]
        public void BotHelpOffer_AcceptsWithTreasureShareAndDeclinesZeroForNonElf()
        {
            Assert.That(TryFindCombat(bots: true, out var server, out _, out var actor, out var before), Is.True);
            using (server)
            {
                // Non-Elf bot declines 0 treasure share
                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.OfferCombatHelp, target: Guest, value: 0)), Is.True);
                Assert.That(server.CreateClientState(actor).Combat.Helper, Is.Null);

                // Bot accepts 1 treasure share immediately
                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.OfferCombatHelp, target: Guest, value: 1)), Is.True);
                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.Helper, Is.EqualTo(Guest));
                Assert.That(after.Combat.HelperTreasureShare, Is.EqualTo(1));
                Assert.That(after.Combat.PlayerPower, Is.GreaterThan(before.PlayerPower));
            }
        }

        [Test]
        public void OpenHelpCall_BotsSubmitOffers_AndOwnerAcceptsChosenBid()
        {
            Assert.That(TryFindCombat(bots: true, out var server, out _, out var actor, out var before), Is.True);
            using (server)
            {
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.OfferCombatHelp)), Is.True);
                var st = server.CreateClientState(actor);
                Assert.That(st.Combat.HelpRequested, Is.True);
                Assert.That(st.Combat.HelpOffers.Count, Is.EqualTo(2));

                var chosen = st.Combat.HelpOffers[0];
                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.RespondCombatHelp, target: chosen.Bidder, value: 1)), Is.True);
                var after = server.CreateClientState(actor);
                Assert.That(after.Combat.HelpRequested, Is.False);
                Assert.That(after.Combat.Helper, Is.EqualTo(chosen.Bidder));
                Assert.That(after.Combat.HelperTreasureShare, Is.EqualTo(chosen.RequestedTreasures));
                Assert.That(after.Combat.PlayerPower, Is.GreaterThan(before.PlayerPower));
            }
        }

        [Test]
        public void OpenHelpCall_HumanSubmitsBid_OwnerAccepts_AndWireRoundTrips()
        {
            Assert.That(TryFindCombat(bots: false, out var server, out _, out var actor, out var before), Is.True);
            using (server)
            {
                PlayerId bidder = Seats.First(s => s != actor);
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.OfferCombatHelp)), Is.True);
                Assert.That(server.TryApplyCommand(bidder,
                    new MatchCommand(MatchCommandKind.OfferCombatHelp, target: actor, value: 1)), Is.True);

                var st = server.CreateClientState(actor);
                byte[] bytes = MatchWireCodec.WriteState(st);
                Assert.That(MatchWireCodec.TryReadState(bytes, out ClientMatchState decoded), Is.True);
                Assert.That(decoded.Combat.HelpRequested, Is.True);
                Assert.That(decoded.Combat.HelpOffers.Count, Is.EqualTo(1));
                Assert.That(decoded.Combat.HelpOffers[0].Bidder, Is.EqualTo(bidder));
                Assert.That(decoded.Combat.HelpOffers[0].RequestedTreasures, Is.EqualTo(1));

                Assert.That(server.TryApplyCommand(actor,
                    new MatchCommand(MatchCommandKind.RespondCombatHelp, target: bidder, value: 1)), Is.True);
                Assert.That(server.CreateClientState(actor).Combat.Helper, Is.EqualTo(bidder));
                Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.GreaterThan(before.PlayerPower));
            }
        }
    }
}
