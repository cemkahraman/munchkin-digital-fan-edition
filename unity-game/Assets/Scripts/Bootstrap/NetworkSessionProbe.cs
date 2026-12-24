using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    /// <summary>Opt-in development-player probe used by independent Host and Client processes.</summary>
    public sealed partial class NetworkSessionProbe : MonoBehaviour
    {
        private NetworkLobbyBootstrap _root;
        private CancellationToken _cancellation;
        private readonly HashSet<int> _messages = new HashSet<int>();
        private readonly List<int> _messageOrder = new List<int>();
        private EventSubscription _subscription;
        private bool _reconnected;

        // This development fixture represents a client using the previous protocol.
        internal void ConfigureClientHandshake(byte[] greeting)
        {
            string role = Argument(Environment.GetCommandLineArgs(), "--mpc-role");
            if (role == "client-version")
                greeting[0] = (byte)(Infrastructure.Networking.ConnectionApprovalHandler.ProtocolVersion - 1);

        }

        public void Initialize(NetworkLobbyBootstrap root, CancellationToken cancellation)
        {
            _root = root;
            _cancellation = cancellation;
        }

        private async void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-p567-network")))
            {
                await RunPackage567Network(args);
                return;
            }
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-p7-takeover")))
            {
                await RunPackage7Takeover(args);
                return;
            }

            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-p234-network")))
            {
                await RunPackage234Network(args);
                return;
            }

            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-p234-gallery")))
            {
                await RunPackage234Gallery(args);
                return;
            }
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-preparation")))
            {
                await RunPreparationAcceptance(args);
                return;
            }
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-acceptance-gallery")))
            {
                await RunTabletopGallery(args);
                return;
            }
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-local-combat")))
            {
                await RunLocalCombat(args);
                return;
            }
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(Argument(args, "--mpc-combat-result")))
            {
                await RunCombatAcceptance(args);
                return;
            }
            string gallery = Argument(args, "--mpc-local-gallery");
            if (UnityEngine.Debug.isDebugBuild && !string.IsNullOrEmpty(gallery))
            {
                await VerifyLocalGallery(gallery);
                return;
            }
            string uiResult = Argument(args, "--mpc-ui-result");
            if (!string.IsNullOrEmpty(uiResult) && UnityEngine.Debug.isDebugBuild)
            {
                await CaptureUi(uiResult);
                return;
            }
            string role = Argument(args, "--mpc-role");
            if (string.IsNullOrEmpty(role))
                return;
            string result = Argument(args, "--mpc-result");
            if (role == "client-version" || role == "client-catalog")
            {
                await VerifyRejection(role, result, args);
                return;
            }
            bool visual = Array.IndexOf(args, "--mpc-visual") >= 0;
            int players = visual ? 4 : 3;
            bool playTurn = Array.IndexOf(args, "--mpc-turn") >= 0;
            string turnEvidence = "";
            int exit = 1;
            try
            {
                await Awaitable.NextFrameAsync(_cancellation);
                if (!UnityEngine.Debug.isDebugBuild || string.IsNullOrEmpty(result))
                    throw new InvalidOperationException("A development player and result path are required.");
                ushort port = ushort.Parse(Argument(args, "--mpc-port"));
                _subscription = _root.Events.Subscribe<MatchMessageReceivedEvent>(OnMessage);
                var joinTimer = Stopwatch.StartNew();
                bool started = role == "host" ? _root.StartHostDirectIp("127.0.0.1", port)
                    : _root.StartClientDirectIp("127.0.0.1", port);
                Require(started, "Transport startup");
                await Until(() => _root.State != null, "Initial seat state");
                long joinMilliseconds = joinTimer.ElapsedMilliseconds;
                int seat = _root.State.View.Viewer.Value;
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetProfile, text: "Probe " + seat, value: 1)), "Profile send");
                if (visual)
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetAvatar, value: seat % ClientSeatState.AvatarCount)), "Avatar send");
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: 1)), "Ready send");
                await Until(() => _root.State.Seats.Any(item => item.Id.Value == seat && item.Ready), "Own profile replication");
                await Until(() => _root.State.Seats.Count == players && _root.State.Seats.All(item => item.Ready), "All seats ready");
                Require(_root.State.Seats.All(s => s.Name == "Probe " + s.Id.Value && s.Gender == 1), "All replicated profiles");
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.Chat, text: "probe-" + seat)), "Chat send");
                await Until(() => _messages.Count == players, "RPC broadcast to every process");
                if (role == "host")
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.StartMatch, seed: (playTurn || visual) ? ulong.Parse(Argument(args, "--mpc-seed")) : 12345UL)), "Match start send");
                await Until(() => _root.State.TurnNumber > 0, "Match start replication");
                await CompleteInitialPreparation(GetComponent<UIDocument>().rootVisualElement);
                ClientViewState view = _root.State.View;
                Require(view.HandCounts.Count == players && view.HandCounts.All(pair => pair.Value == 8), "Opening hands");
                Require(view.Cards.Count(card => card.Zone == CardZone.InHand) == 8, "Own eight-card hand");
                Require(!view.Cards.Any(card => card.Zone == CardZone.InDeck ||
                    (card.Zone == CardZone.InHand && card.OwnerId != view.Viewer)), "Hidden card privacy");
                // Keep all three transports alive long enough to exercise heartbeat RPCs.
                string[] openingHand = PrivateHand(view);
                var timer = Stopwatch.StartNew();
                await Until(() => timer.ElapsedMilliseconds >= 2500, "Heartbeat interval");
                Require(_root.ConnectionState == Infrastructure.Networking.GatewayConnectionState.Connected, "Heartbeat connection");
                if (Array.IndexOf(args, "--mpc-reconnect") >= 0)
                {
                    _root.Disconnect();
                    await Until(() => !_root.IsBusy, "Client disconnect cleanup");
                    Require(_root.StartClientDirectIp("127.0.0.1", port), "Reconnect startup");
                    await Until(() => _root.State?.TurnNumber > 0, "Reconnect full resync");
                    Require(_root.State.View.Viewer.Value == seat, "Stable reconnect seat");
                    Require(_root.State.View.Cards.Count(card => card.Zone == CardZone.InHand) == 8, "Reconnect private hand");
                    Require(openingHand.SequenceEqual(PrivateHand(_root.State.View)), "Same private card instances and definitions");
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.Chat, text: "probe-reconnected")), "Reconnect RPC");
                }
                if (Array.IndexOf(args, "--mpc-await-reconnect") >= 0)
                    await Until(() => _reconnected, "Reconnect notification RPC");
                if (visual)
                    turnEvidence = await VerifyPublicEquipment(role, args);
                if (playTurn)
                    turnEvidence = await PlayNonCombatTurn(role, args);
                File.WriteAllText(result, $"PASS\nrole={role}\nseat={seat}\njoin_ms={joinMilliseconds}\nseats={players}\nchat_senders={players}\nchat_order={string.Join(",", _messageOrder)}\nlocal_hand=8\nprivacy=PASS\nheartbeat=PASS\nreconnect={_reconnected}\n{turnEvidence}");
                exit = 0;
            }
            catch (Exception error)
            {
                UnityEngine.Debug.LogException(error);
                if (!string.IsNullOrEmpty(result))
                    File.WriteAllText(result, "FAIL\n" + error);
            }
            finally
            {
                _subscription.Dispose();
                _root.Disconnect();
            }
            // Flush NGO shutdown before exiting the development player.
            try { await Until(() => !_root.IsBusy, "Clean session shutdown"); }
            catch (Exception error)
            {
                exit = 1;
                File.AppendAllText(result, "\nFAIL shutdown " + error.Message);
            }
            UnityEngine.Application.Quit(exit);
        }

        private static string[] PrivateHand(ClientViewState view) => view.Cards
            .Where(c => c.Zone == CardZone.InHand && c.OwnerId == view.Viewer)
            .Select(c => c.Id.Value + "/" + c.CardId).OrderBy(value => value, StringComparer.Ordinal).ToArray();

        private static void Submit(VisualElement root, string key)
        {
            var button = root.Q<Button>(key);
            Require(button != null && button.enabledInHierarchy && button.resolvedStyle.display != DisplayStyle.None, key);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button;
            button.SendEvent(evt);
        }

        private async Awaitable<string> PlayNonCombatTurn(string role, string[] args)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            string sync = Argument(args, "--mpc-sync");
            string capture = Argument(args, "--mpc-table-render");
            await Until(() => _root.State?.Phase == TurnPhase.StartOfTurnPrep, "Resume before first action");
            int openingTurn = _root.State.TurnNumber;
            int first = _root.State.ActivePlayer.Value.Value;
            Require(root.Q("table-mount").resolvedStyle.display != DisplayStyle.None, "Table is visible");
            if (!string.IsNullOrEmpty(capture))
                await CaptureUi(capture, false);
            File.WriteAllText(Path.Combine(sync, role + ".ready"), "ready");
            await Until(() => Directory.GetFiles(sync, "*.ready").Length == 3, "Three table views");
            if (first == _root.State.View.Viewer.Value)
            {
                Submit(root, "kick_door");
                await Until(() => _root.State.Phase == TurnPhase.KickOpenTheDoor, "Ordinary revealed door");
                Submit(root, "resolve_door");
                await Until(() => _root.State.Phase == TurnPhase.LookForTroubleOrLootTheRoom, "Room decision");
                Submit(root, "loot_room");
                await Until(() => _root.State.Phase == TurnPhase.PostActionAndTradeGate, "Post-action phase");
                Submit(root, "end_turn");
                await Until(() => _root.State.Phase == TurnPhase.Charity, "Distribution phase");
                int excess = _root.State.CharityExcess;
                Require(excess > 0, "Private excess count");
                var choices = root.Q("hand").Query<DropdownField>().ToList();
                Require(choices.Count >= excess, "Selectable private cards");
                foreach (var field in choices.Take(excess))
                    field.index = 1;
                Submit(root, "submit_charity");
            }
            await Until(() => _root.State.TurnNumber == openingTurn + 1 && _root.State.Phase == TurnPhase.StartOfTurnPrep, "Turn two");
            var state = _root.State;
            int next = state.ActivePlayer.Value.Value;
            Require(next != first && !state.View.Cards.Any(c => c.Zone == CardZone.InDeck ||
                (c.Zone == CardZone.InHand && c.OwnerId != state.View.Viewer)), "Public turn and private hand");
            if (role == "host")
                Require(_root.ReceivedClientHeartbeats > 0, "Server received heartbeat RPC");
            File.WriteAllText(Path.Combine(sync, role + ".done"), next.ToString());
            await Until(() => Directory.GetFiles(sync, "*.done").Length == 3, "Three independent turn observations");
            return $"turn={openingTurn + 1}\nfirst_seat={first}\nactive_seat={next}\nprofile_fields=verified\n" +
                $"received_heartbeat_rpcs={_root.ReceivedClientHeartbeats}\n";
        }

        private async Awaitable VerifyRejection(string role, string result, string[] args)
        {
            try
            {
                Require(UnityEngine.Debug.isDebugBuild, "Development player required");
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q<IntegerField>("server-port") != null, "Lobby ready");
                Submit(root, "online_game");
                root.Q<IntegerField>("server-port").value = int.Parse(Argument(args, "--mpc-port"));
                Submit(root, "join");
                await Until(() => !_root.IsBusy, "Rejected client cleanup");
                await Awaitable.NextFrameAsync(_cancellation);
                string reason = root.Q<Label>("connection-status").text;
                string key = role == "client-version" ? "ERR_VERSION" : "ERR_CATALOG";
                Require(reason == _root.LocalizedText(key) && reason != key && _root.State == null, "Final rejection reason: " + reason);
                File.WriteAllText(result, "PASS\n" + key + "\n" + reason);
                UnityEngine.Application.Quit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText(result, "FAIL\n" + error);
                UnityEngine.Application.Quit(1);
            }
        }

        private async Awaitable CaptureUi(string path, bool quit = true, int width = 1280, int height = 720)
        {
            RenderTexture target = null;
            Texture2D image = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                var document = GetComponent<UIDocument>();
                target = new RenderTexture(width, height, 24);
                target.Create();
                document.panelSettings.targetTexture = target;
                for (int frame = 0; frame < 10; frame++)
                    await Awaitable.NextFrameAsync(_cancellation);
                var root = document.rootVisualElement;
                var details = new System.Text.StringBuilder();
                details.AppendLine($"document_enabled={document.enabled}, panel={root.panel != null}");
                details.AppendLine($"root={root.layout}, children={root.childCount}, display={root.resolvedStyle.display}");
                foreach (VisualElement element in root.Children())
                    details.AppendLine($"{element.GetType().Name} {element.layout} {element.resolvedStyle.display}");
                File.WriteAllText(path, details.ToString());
                RenderTexture.active = target;
                image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path + ".png", image.EncodeToPNG());
                if (quit)
                    UnityEngine.Application.Quit(0);
            }
            catch (Exception error)
            {
                if (!quit)
                    throw;
                File.WriteAllText(path, error.ToString());
                UnityEngine.Application.Quit(1);
            }
            finally
            {
                RenderTexture.active = previous;
                GetComponent<UIDocument>().panelSettings.targetTexture = null;
                if (image != null)
                    Destroy(image);
                if (target != null)
                {
                    target.Release();
                    Destroy(target);
                }
            }
        }

        private void OnMessage(in MatchMessageReceivedEvent message)
        {
            if (message.Text == "probe-" + message.Sender.Value && _messages.Add(message.Sender.Value))
                _messageOrder.Add(message.Sender.Value);
            if (message.Text == "probe-reconnected")
                _reconnected = true;
        }

        private async Awaitable CompleteInitialPreparation(VisualElement root)
        {
            await Until(() => _root.State?.Phase == TurnPhase.CharacterPreparation, "Shared character preparation");
            Require(_root.State.ActivePlayer == null, "No active turn during preparation");
            await Until(() => root.Q<Button>("preparation-ready") != null, "Preparation ready action");
            Submit(root, "preparation-ready");
            await Until(() => _root.State.Phase != TurnPhase.CharacterPreparation, "Everyone prepared");
        }

        private async Awaitable Until(Func<bool> condition, string operation)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.Elapsed.TotalSeconds > 40)
                    throw new TimeoutException(operation);
                await Awaitable.NextFrameAsync(_cancellation);
            }
        }

        private static string Argument(string[] args, string key)
        {
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "";
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
