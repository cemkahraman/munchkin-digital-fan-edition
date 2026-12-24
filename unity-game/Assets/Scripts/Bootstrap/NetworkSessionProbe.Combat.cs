using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    public sealed partial class NetworkSessionProbe
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out WindowRect rectangle);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out WindowRect rectangle);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowStyle(IntPtr window, int index);

        private async Awaitable CapturePlayerFrame(string path)
        {
            Require(GetComponent<UIDocument>().panelSettings.targetTexture == null, "Real player display target");
            for (int frame = 0; frame < 4; frame++) await Awaitable.NextFrameAsync(_cancellation);
            await Awaitable.EndOfFrameAsync(_cancellation);
            Texture2D frameTexture = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(path + ".png", frameTexture.EncodeToPNG()); }
            finally { Destroy(frameTexture); }
            using var process = Process.GetCurrentProcess();
            IntPtr window = process.MainWindowHandle;
            GetClientRect(window, out WindowRect client);
            GetWindowRect(window, out WindowRect bounds);
            long style = GetWindowStyle(window, -16).ToInt64();
            File.WriteAllText(path + "-display.txt", $"screen={Screen.width}x{Screen.height}\nfullscreen={Screen.fullScreen}\nmode={Screen.fullScreenMode}\n" +
                $"display={Screen.currentResolution.width}x{Screen.currentResolution.height}\nwindow={bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom}\n" +
                $"client={client.Right-client.Left}x{client.Bottom-client.Top}\ncaption={(style & 0x00C00000L) != 0}\nhwnd={window}\npid={process.Id}\nrender_texture=false\n");
            Require(Screen.width == 1920 && Screen.height == 1080 && Screen.fullScreen, "1080p fullscreen player");
            Require(window != IntPtr.Zero && client.Right - client.Left == 1920 && client.Bottom - client.Top == 1080 &&
                (style & 0x00C00000L) == 0, "Borderless 1920x1080 Windows client area");
        }

        private static void CheckPrivateState(ClientMatchState state)
        {
            Require(!state.View.Cards.Any(c => c.Zone == CardZone.InDeck ||
                (c.Zone == CardZone.InHand && c.OwnerId != state.View.Viewer)), "Seat-scoped private cards");
            Require(state.View.Cards.Count(c => c.Zone == CardZone.InHand) == state.View.HandCounts[state.View.Viewer],
                "Complete own private hand");
        }

        private async Awaitable RunCombatAcceptance(string[] args)
        {
            string directory = Argument(args, "--mpc-combat-result");
            string role = Argument(args, "--mpc-role");
            string scenario = Argument(args, "--mpc-case");
            bool host = role == "host";
            string result = Path.Combine(directory, role + ".txt");
            int exit = 1;
            int rejected = 0;
            EventSubscription errors = default;
            try
            {
                Directory.CreateDirectory(directory);
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Main menu");
                errors = _root.Events.Subscribe<MatchCommandRejectedEvent>((in MatchCommandRejectedEvent error) => rejected++);
                Submit(root, "online_game");
                root.Q<IntegerField>("server-port").value = int.Parse(Argument(args, "--mpc-port"));
                Submit(root, host ? "host" : "join");
                await Until(() => _root.State != null, "Direct IP lobby");
                if (host) File.WriteAllText(Path.Combine(directory, "host.listening"), "ready");
                int seat = _root.State.View.Viewer.Value;
                root.Q<TextField>("player-name").value = "Savaş " + seat;
                Submit(root, "save_profile");
                await Until(() => _root.State.Seats.Single(s => s.Id.Value == seat).Name == "Savaş " + seat, "Profile");
                Submit(root, "ready");
                await Until(() => _root.State.Seats.Count == 3 && _root.State.Seats.All(s => s.Ready), "Three ready seats");
                if (host)
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.StartMatch,
                        seed: ulong.Parse(Argument(args, "--mpc-seed")))), "Seeded normal start command");
                await Until(() => _root.State.TurnNumber == 1, "Match entered from lobby");
                await CompleteInitialPreparation(root);
                CheckPrivateState(_root.State);
                bool owner = _root.State.ActivePlayer == _root.State.View.Viewer;
                int originalActor = _root.State.ActivePlayer.Value.Value;
                if (owner)
                {
                    var opening = _root.State.View.Cards.Where(c => c.Zone == CardZone.InHand).ToArray();
                    foreach (VisibleCard card in opening)
                    {
                        bool equip = scenario == "victory" || (scenario == "footwear" && card.CardId == "base_sandals_of_protection");
                        if (!equip) continue;
                        Button button = root.Q("card-" + card.Id.Value)?.Q<Button>("table_equip");
                        if (button == null) continue;
                        var row = root.Q("card-" + card.Id.Value);
                        using (var hover = PointerEnterEvent.GetPooled()) { hover.target = row; row.SendEvent(hover); }
                        float raised = Time.realtimeSinceStartup + 0.2f;
                        await Until(() => Time.realtimeSinceStartup >= raised, "Raised action controls");
                        CheckHandActionBounds(row);
                        Submit(root.Q("card-" + card.Id.Value), "table_equip");
                        float deadline = Time.realtimeSinceStartup + 0.25f;
                        await Until(() => Time.realtimeSinceStartup >= deadline, "Equipment response");
                    }
                    Submit(root, "kick_door");
                }
                await Until(() => _root.State.Combat != null && _root.State.Phase == TurnPhase.CombatSubflow, "Monster from real door");
                CombatState combat = _root.State.Combat;
                Require(combat.Stage == CombatStage.Decision, "Supported monster decision");
                string monsterKey = _root.State.View.Cards.Single(c => c.Id == combat.Monster).CardId;
                string[] ownHand = PrivateHand(_root.State.View);
                int levelBefore = _root.State.Seats.Single(s => s.Id == combat.Owner).Level;
                int cardsBefore = _root.State.View.HandCounts[combat.Owner];
                int footwear = _root.State.View.Cards.Where(c => c.Zone == CardZone.Equipped && c.OwnerId == combat.Owner &&
                    c.CardId == "base_sandals_of_protection").Select(c => c.Id.Value).SingleOrDefault();
                if (scenario == "footwear") Require(footwear != 0, "Sandals equipped before slime");
                await CapturePlayerFrame(Path.Combine(directory, role + "-combat"));
                File.WriteAllText(Path.Combine(directory, role + ".seen"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.seen").Length == 3, "Three battle projections");

                int unauthorizedSeat = _root.State.Seats.First(s => s.Id != combat.Owner).Id.Value;
                if (seat == unauthorizedSeat)
                {
                    int previous = rejected;
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.RunAway, value: combat.EncounterId)), "Unauthorized intent sent");
                    await Until(() => rejected > previous, "Unauthorized command rejected by host");
                    Require(root.Q<Label>("command-error").style.display.value == DisplayStyle.Flex &&
                        root.Q<Label>("command-error").text == _root.LocalizedText("ERR_ACTION"), "Visible Turkish rejection feedback");
                    Require(_root.State.Combat.Stage == CombatStage.Decision, "Unauthorized command leaves battle unchanged");
                    File.WriteAllText(Path.Combine(directory, "unauthorized.done"), seat.ToString());
                }
                await Until(() => File.Exists(Path.Combine(directory, "unauthorized.done")), "Authorization proof");

                int returning = originalActor == 1 ? 3 : originalActor;
                if (seat == returning)
                {
                    _root.Disconnect();
                    await Until(() => !_root.IsBusy, "Battle disconnect");
                    Require(_root.StartClientDirectIp("127.0.0.1", ushort.Parse(Argument(args, "--mpc-port"))), "Battle reconnect");
                    await Until(() => _root.State?.Combat?.EncounterId == combat.EncounterId &&
                        _root.State.Phase == TurnPhase.CombatSubflow, "Current battle resync");
                    Require(_root.State.View.Viewer.Value == seat && ownHand.SequenceEqual(PrivateHand(_root.State.View)), "Same seat and private hand");
                    Require(_root.State.View.Cards.Any(c => c.Id == combat.Monster && c.Zone == CardZone.InCombat), "Monster preserved on reconnect");
                    CheckPrivateState(_root.State);
                    File.WriteAllText(Path.Combine(directory, "reconnect.done"), seat.ToString());
                }
                await Until(() => File.Exists(Path.Combine(directory, "reconnect.done")) &&
                    _root.State.Phase == TurnPhase.CombatSubflow, "Reconnected battle resumed");
                if (owner)
                {
                    Require(scenario != "victory" || combat.CanWin, "Winning power");
                    int previous = rejected;
                    Submit(root, scenario == "victory" ? "combat_victory" : "combat_escape");
                    Require(_root.TrySend(new MatchCommand(scenario == "victory" ? MatchCommandKind.ClaimCombatVictory : MatchCommandKind.RunAway,
                        value: combat.EncounterId)), "Repeated decision sent");
                    await Until(() => rejected > previous, "Repeated decision rejected");
                }
                await Until(() => _root.State.Phase == TurnPhase.PostActionAndTradeGate, "Combat cleanup");
                CombatState outcome = _root.State.Combat;
                CombatStage expected = scenario == "victory" ? CombatStage.Won : scenario == "escape" ? CombatStage.Escaped : CombatStage.BadStuff;
                Require(outcome.Stage == expected, "Expected combat outcome");
                int levelAfter = _root.State.Seats.Single(s => s.Id == combat.Owner).Level;
                Require(levelAfter == (scenario == "victory" ? levelBefore + combat.Levels :
                    scenario == "footwear" || scenario == "escape" ? levelBefore : Math.Max(1, levelBefore - 1)), "Authoritative level");
                Require(_root.State.View.HandCounts[combat.Owner] == cardsBefore + (scenario == "victory" ? combat.Treasures : 0), "Reward count once");
                if (scenario == "footwear") Require(_root.State.View.Cards.Any(c => c.Id.Value == footwear && c.Zone == CardZone.InDiscard), "Footwear discarded");
                Require(_root.State.View.Cards.Any(c => c.Id == combat.Monster && c.Zone == CardZone.InDiscard), "Monster in Door discard");
                CheckPrivateState(_root.State);
                await CapturePlayerFrame(Path.Combine(directory, role + "-outcome"));
                File.WriteAllText(Path.Combine(directory, role + ".outcome"), $"{outcome.EncounterId}/{outcome.Stage}/{outcome.Die}/{levelAfter}/{_root.State.View.HandCounts[combat.Owner]}");
                await Until(() => Directory.GetFiles(directory, "*.outcome").Length == 3, "Three identical outcome checks");
                Require(Directory.GetFiles(directory, "*.outcome").Select(File.ReadAllText).Distinct().Count() == 1, "Same public outcome on every seat");
                if (owner)
                {
                    Submit(root, "end_turn");
                    await Until(() => _root.State.Phase == TurnPhase.Charity || _root.State.TurnNumber == 2, "Post-combat turn end");
                    if (_root.State.Phase == TurnPhase.Charity)
                    {
                        int excess = _root.State.CharityExcess;
                        foreach (DropdownField field in root.Q("hand").Query<DropdownField>().ToList().Take(excess)) field.index = 1;
                        Submit(root, "submit_charity");
                    }
                }
                await Until(() => _root.State.TurnNumber == 2 && _root.State.Phase == TurnPhase.StartOfTurnPrep, "Next clockwise seat");
                Require(_root.State.ActivePlayer.Value.Value == originalActor % 3 + 1, "Clockwise handoff");
                CheckPrivateState(_root.State);
                File.WriteAllText(Path.Combine(directory, role + ".done"), "done");
                await Until(() => Directory.GetFiles(directory, "*.done").Length == 5, "All seats finished");
                File.WriteAllText(result, $"PASS\nrole={role}\nseat={seat}\nmonster={monsterKey}\nscenario={scenario}\n" +
                    $"player_power={combat.PlayerPower}\nmonster_power={combat.MonsterPower}\ndie={outcome.Die}\nescape_modifier={outcome.EscapeModifier}\n" +
                    $"outcome={outcome.Stage}\nlevel={levelAfter}\nturn=2\nactive_seat={_root.State.ActivePlayer.Value.Value}\n" +
                    $"privacy=PASS\nunauthorized=PASS\nrejection_feedback=PASS\nrepeat_decision=PASS\nreward_once=PASS\nreconnect_seat={returning}\ninput=programmatic_UI_and_gateway\n");
                exit = 0;
            }
            catch (Exception error) { UnityEngine.Debug.LogException(error); File.WriteAllText(result, "FAIL\n" + error); }
            finally { errors.Dispose(); _root.Disconnect(); }
            await Until(() => !_root.IsBusy, "Probe session shutdown");
            UnityEngine.Application.Quit(exit);
        }
    }
}
