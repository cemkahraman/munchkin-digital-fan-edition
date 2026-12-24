using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    public sealed partial class NetworkSessionProbe
    {
        private ulong TakeoverFixtureSeed()
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var catalog = loader.LoadAndValidate(new[] { "base_game" }, true);
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            for (ulong seed = 1; seed <= 512; seed++)
            {
                using var server = new MatchServer(seats[0], loader, new ServerClock(), new MonotonicClock(), new DomainEventBus());
                foreach (var seat in seats)
                {
                    if (seat != seats[0]) server.Lobby.TryJoin(seat);
                    server.Lobby.TrySetProfile(seat, "Fixture", LobbyGender.Female);
                    server.Lobby.TrySetReady(seat, true);
                }
                if (!server.TryStart(seats[0], seed)) continue;
                foreach (var seat in seats) server.TrySetPreparationReady(seat, true);
                var actor = server.ActiveTurnPlayer.Value;
                if (actor == seats[0]) continue;
                // Overlay replacement can legally discard an owned overlay. Exclude that unrelated
                // mechanic so the reconnect assertion can demand all original owned card IDs.
                if (server.CreateClientState(actor).View.Cards.Any(c => c.OwnerId == actor &&
                    catalog.CardsById[c.CardId].OverlaySlot != CardOverlaySlot.None)) continue;
                if (!server.TryKickOpenTheDoor(actor)) continue;
                var door = server.CreateClientState(actor).View.Cards.FirstOrDefault(c => c.Zone == CardZone.RevealedOnTable);
                if (door.Id.Value != 0 && catalog.CardsById[door.CardId].Category is
                    CardCategory.Race or CardCategory.Class or CardCategory.Enhancer) return seed;
            }
            throw new InvalidOperationException("No deterministic remote takeover fixture seed.");
        }

        private async Awaitable TakeoverUntil(Func<bool> condition, string operation, double seconds = 100)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.Elapsed.TotalSeconds > seconds) throw new TimeoutException(operation);
                await Awaitable.NextFrameAsync(_cancellation);
            }
        }

        private string TakeoverGameplayFingerprint(ClientMatchState state) =>
            state.Phase + ":" + state.TurnNumber + ":" + state.ActivePlayer + ":" +
            string.Join(",", state.View.Cards.Where(c => c.OwnerId == state.View.Viewer)
                .OrderBy(c => c.Id.Value).Select(c => c.Id.Value + "-" + c.Zone)) + ":" +
            string.Join(",", state.View.HandCounts.OrderBy(c => c.Key.Value).Select(c => c.Key.Value + "-" + c.Value));

        private async Awaitable RunPackage7Takeover(string[] args)
        {
            string directory = Argument(args, "--mpc-p7-takeover");
            string role = Argument(args, "--mpc-role");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Takeover home");
                ushort port = ushort.Parse(Argument(args, "--mpc-port"));
                Require(role == "host" ? _root.StartHostDirectIp("127.0.0.1", port) :
                    _root.StartClientDirectIp("127.0.0.1", port), "Takeover transport startup");
                await Until(() => _root.State != null, "Takeover initial seat");
                var me = _root.State.View.Viewer;
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetProfile,
                    text: "Bot Devri " + me.Value, value: 1)), "Takeover profile");
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: 1)), "Takeover ready");
                await Until(() => _root.State.Seats.Count == 3 && _root.State.Seats.All(s => s.Ready), "Three takeover peers");
                ulong seed = TakeoverFixtureSeed();
                if (role == "host") Require(_root.TrySend(new MatchCommand(MatchCommandKind.StartMatch, seed: seed)), "Takeover start");
                await Until(() => _root.State.TurnNumber == 1, "Takeover deal");
                await CompleteInitialPreparation(root);
                var missing = _root.State.ActivePlayer.Value;
                Require(missing != new PlayerId(1), "Deterministic fixture requires remote active seat");
                var originalOwned = _root.State.View.Cards.Where(c => c.OwnerId == me).Select(c => c.Id).ToArray();
                File.WriteAllText(Path.Combine(directory, role + ".ready.flag"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.ready.flag").Length == 3, "Takeover peer barrier");
                string progressed = Path.Combine(directory, "bot-opened-door.flag");
                if (me == missing)
                {
                    _root.Disconnect();
                    await Until(() => !_root.IsBusy, "Takeover disconnected client cleanup");
                    await TakeoverUntil(() => File.Exists(progressed), "Voted temporary bot actually opens Door");
                    Require(_root.StartClientDirectIp("127.0.0.1", port), "Takeover authenticated return startup");
                    await Until(() => _root.State?.TurnNumber > 0 && _root.State.View.Viewer == me &&
                        _root.State.Seats.Single(s => s.Id == me).Control == 0, "Human owns original seat again");
                    Require(originalOwned.All(id => _root.State.View.Cards.Any(c => c.Id == id && c.OwnerId == me)),
                        "Original card instances survive bot equipment movement and reconnect");
                    File.WriteAllText(Path.Combine(directory, "human-returned.flag"), "ready");
                }
                else
                {
                    await Until(() => _root.State.Seats.Single(s => s.Id == missing).Control == 1, "Disconnect enters wait");
                    await TakeoverUntil(() => _root.State.Seats.Single(s => s.Id == missing).HasTakeoverVote,
                        "Real sixty-second wait opens majority ballot");
                    await Until(() => root.Q<Button>("vote-bot-" + missing.Value) != null, "Takeover vote button");
                    Submit(root, "vote-bot-" + missing.Value);
                    await Until(() => _root.State.Seats.Single(s => s.Id == missing).Control == 2, "Two humans vote temporary bot");
                    Require(_root.State.Seats.Single(s => s.Id == missing).IsBot == false, "Original human seat identity retained");
                    await Until(() => _root.State.Phase != TurnPhase.StartOfTurnPrep, "Temporary bot performs real Door command");
                    File.WriteAllText(progressed, "turn=" + _root.State.TurnNumber + " phase=" + _root.State.Phase);
                    await Until(() => File.Exists(Path.Combine(directory, "human-returned.flag")) &&
                        _root.State.Seats.Single(s => s.Id == missing).Control == 0, "Returned human replicated to observers");
                }
                CheckPrivateState(_root.State);
                Require(_root.State.ActivePlayer == missing && _root.State.TurnNumber == 1, "Human returned before its turn finished");
                var settled = Stopwatch.StartNew();
                await Until(() => settled.ElapsedMilliseconds >= 350, "Resync settles");
                string fingerprint = TakeoverGameplayFingerprint(_root.State);
                var observation = Stopwatch.StartNew();
                await Until(() => observation.ElapsedMilliseconds >= 1600, "No further bot action after human return");
                Require(fingerprint == TakeoverGameplayFingerprint(_root.State), "No double action after bot relinquishes control");
                await CaptureUi(Path.Combine(directory, role + "-returned"), false, 1920, 1080);
                File.WriteAllText(Path.Combine(directory, role + ".verified.flag"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.verified.flag").Length == 3, "Three takeover verifications");
                File.WriteAllText(Path.Combine(directory, role + ".txt"), "PASS\nrole=" + role + "\nseat=" + me.Value +
                    "\nmissing=" + missing.Value + "\nseed=" + seed +
                    "\ndisconnect_wait_and_vote=PASS\nactual_temporary_bot_action=PASS\nhuman_return=PASS\n" +
                    "original_owned_cards=PASS\nno_duplicate_action=PASS\nprivacy=PASS\ninput=programmatic_UI\n");
                exit = 0;
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
                File.WriteAllText(Path.Combine(directory, role + ".txt"), "FAIL\n" + error);
            }
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }
    }
}
