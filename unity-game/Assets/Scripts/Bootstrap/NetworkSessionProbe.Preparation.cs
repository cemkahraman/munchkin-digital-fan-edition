using System;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    public sealed partial class NetworkSessionProbe
    {
        private async Awaitable RunPreparationAcceptance(string[] args)
        {
            string directory = Argument(args, "--mpc-preparation");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                int count = int.Parse(Argument(args, "--mpc-seats"));
                Require(count is >= 3 and <= 6, "Supported preparation seat count");
                await Until(() => root.Q("home") != null, "Preparation home");
                _root.LocalSeedOverride = 23;
                Submit(root, "local_game");
                while (root.Q("local-seats").childCount != count)
                    Submit(root, root.Q("local-seats").childCount < count ? "add_seat" : "remove_seat");
                Submit(root, "start_local");
                await Until(() => _root.State?.Phase == TurnPhase.CharacterPreparation, "Preparation deal");
                Require(_root.State.ActivePlayer == null && _root.State.TurnNumber == 1, "No active turn yet");
                Require(_root.State.View.HandCounts.All(entry => entry.Value == 8), "Four Door and four Treasure per seat");
                Require(root.Q<Button>("kick_door") == null && root.Q<Button>("end_turn") == null, "No turn actions yet");
                CheckPrivateState(_root.State);
                await CaptureUi(Path.Combine(directory, "dealt"), quit: false, width: 1920, height: 1080);

                var opening = _root.State.View.Cards.Where(card => card.Zone == CardZone.InHand).ToArray();
                foreach (var card in opening)
                {
                    var def = _root.ProbeCatalog.CardsById[card.CardId];
                    string action = def.Category is CardCategory.Race or CardCategory.Class ? "table_identity" :
                        def.Category == CardCategory.Equipment ? "table_equip" : null;
                    if (def.Category == CardCategory.Equipment &&
                        (def.Restrictions.AllowedClasses.Count > 0 || def.Restrictions.AllowedRaces.Count > 0 ||
                         def.Restrictions.ForbiddenClasses.Count > 0 || def.Restrictions.ForbiddenRaces.Count > 0 ||
                         def.Restrictions.RequiredGender != null || def.OverlaySlot != CardOverlaySlot.None))
                        continue;
                    var row = root.Q("card-" + card.Id.Value);
                    if (action == null || row?.Q<Button>(action) == null) continue;
                    Submit(row, action);
                    await Awaitable.NextFrameAsync(_cancellation);
                }

                await Until(() => _root.State.Seats.Where(seat => seat.IsBot).All(seat => seat.Ready), "Bots build and approve");
                Require(_root.State.Phase == TurnPhase.CharacterPreparation, "Bots cannot start before human approval");
                Require(!_root.State.Seats.Single(seat => !seat.IsBot).Ready, "Human still choosing");
                Require(_root.State.View.Cards.Any(card => card.Zone == CardZone.Equipped), "Character cards are playable before first turn");
                CheckPrivateState(_root.State);
                await CaptureUi(Path.Combine(directory, "waiting-for-human"), quit: false, width: 1920, height: 1080);

                _root.SuspendProbePresentation = true;
                Submit(root, "preparation-ready");
                await Until(() => _root.State.Phase == TurnPhase.StartOfTurnPrep, "First normal turn after all approvals");
                Require(_root.State.ActivePlayer.HasValue && _root.State.TurnNumber == 1, "First turn starts once");
                Require(root.Q<Button>("preparation-ready") == null, "Preparation controls closed");
                await CaptureUi(Path.Combine(directory, "first-turn"), quit: false, width: 1920, height: 1080);
                File.WriteAllText(Path.Combine(directory, "result.txt"),
                    $"PASS\nseats={count}\npreparation=PASS\nbot_readiness=PASS\nprivate_hands=PASS\nbot_character_actions=PASS\nfirst_turn=PASS\ninput=programmatic_UI\nvisual=offscreen_UI_1920x1080\n");
                exit = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                File.WriteAllText(Path.Combine(directory, "result.txt"), "FAIL\n" + error);
            }
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }
    }
}
