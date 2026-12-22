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
        private void CheckSeatLayout(VisualElement root, int count)
        {
            var seats = root.Q("seats").Query(className: "seat").ToList();
            Require(seats.Count == count, "Seat count");
            var own = root.Q("seat-" + _root.State.View.Viewer.Value);
            Require(own.ClassListContains("viewer-seat"), "Own seat at bottom");
            foreach (var seat in seats)
            {
                Require(seat.worldBound.width > 0 && seat.worldBound.height > 0, "Visible seat");
                if (seat != own)
                    Require(own.worldBound.center.y > seat.worldBound.center.y, "Viewer orientation");
                Require(!seats.Any(other => other != seat && other.worldBound.Overlaps(seat.worldBound)), "Distinct seats");
            }
            var view = _root.State.View;
            Require(!view.Cards.Any(c => c.Zone == CardZone.InDeck ||
                (c.Zone == CardZone.InHand && c.OwnerId != view.Viewer)), "Private state");
            Require(root.Q("hand").Query(className: "table-card").ToList().Count ==
                view.Cards.Count(c => c.Zone == CardZone.InHand), "Only own hand rendered");
        }

        private async Awaitable VerifyLocalGallery(string directory)
        {
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Home");
                Require(root.Q("home").Query<Button>().ToList().Count == 2, "Two play modes");
                await CaptureUi(Path.Combine(directory, "home"), false);
                Submit(root, "local_game");
                Require(root.Q("local-seats").childCount == 4, "Default four seats");
                Submit(root, "edit-seat-0");
                await CaptureUi(Path.Combine(directory, "portraits"), false);
                Submit(root, "avatar-5");
                await CaptureUi(Path.Combine(directory, "setup"), false);
                foreach (int count in new[] { 3, 6 })
                {
                    while (root.Q("local-seats").childCount != count)
                        Submit(root, root.Q("local-seats").childCount < count ? "add_seat" : "remove_seat");
                    Submit(root, "start_local");
                    await Until(() => _root.State?.TurnNumber > 0, "Local game started");
                    await CaptureUi(Path.Combine(directory, "table-" + count), false);
                    CheckSeatLayout(root, count);
                    Require(_root.State.Seats.Count(s => s.IsBot) == count - 1 &&
                        _root.State.Seats.Single(s => !s.IsBot).Avatar == 5, "Bots and selected portrait");
                    var card = _root.State.View.Cards.First(c => c.Zone == CardZone.InHand);
                    Submit(root, "inspect-" + card.Id.Value);
                    Require(root.Q("detail").Q<Image>().image.name.StartsWith("Card_", StringComparison.Ordinal),
                        "Detail uses catalog illustration");
                    Require(root.Q("detail").Query<Label>().ToList().Count(label =>
                        !string.IsNullOrWhiteSpace(label.text)) >= 2, "Title and card text");
                    await CaptureUi(Path.Combine(directory, "detail-" + count), false);
                    Submit(root, "inspect_close");
                    Submit(root, "leave-table");
                    await Until(() => !_root.IsBusy && root.Q("home") != null, "Return home");
                    Submit(root, "local_game");
                }
                File.WriteAllText(Path.Combine(directory, "local.txt"), "PASS\nseats=3,6\nselected_avatar=5\n");
                UnityEngine.Application.Quit(0);
            }
            catch (Exception error)
            {
                File.WriteAllText(Path.Combine(directory, "local.txt"), "FAIL\n" + error);
                UnityEngine.Application.Quit(1);
            }
        }

        private async Awaitable<string> VerifyPublicEquipment(string role, string[] args)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            string sync = Argument(args, "--mpc-sync");
            File.WriteAllText(Path.Combine(sync, role + ".ready"), "ready");
            await Until(() => Directory.GetFiles(sync, "*.ready").Length == 4, "All four opening hands checked");
            Require(_root.State.Seats.All(s => s.Avatar == s.Id.Value % ClientSeatState.AvatarCount), "Four profiles");
            if (_root.State.ActivePlayer == _root.State.View.Viewer)
            {
                var candidates = root.Q("hand").Query<Button>("table_equip").ToList()
                    .Select(button => button.parent.name).ToArray();
                foreach (string row in candidates)
                {
                    Submit(root.Q(row), "table_equip");
                    float deadline = Time.realtimeSinceStartup + 0.7f;
                    await Until(() => _root.State.View.Cards.Any(c => c.Zone == CardZone.Equipped) ||
                        Time.realtimeSinceStartup >= deadline, "Equipment response");
                    if (_root.State.View.Cards.Any(c => c.Zone == CardZone.Equipped)) break;
                }
            }
            await Until(() => _root.State.View.Cards.Any(c => c.Zone == CardZone.Equipped), "Public equipped card");
            var card = _root.State.View.Cards.First(c => c.Zone == CardZone.Equipped);
            var rack = root.Q("rack-" + card.OwnerId.Value.Value);
            var face = rack.Q("inspect-" + card.Id.Value);
            var illustration = face?.Q<Image>()?.image;
            Require(illustration != null && illustration.name.StartsWith("Card_", StringComparison.Ordinal),
                "Catalog illustration in owner's rack");
            string title = face.Q<Label>().text;
            Submit(root, "table_chat");
            Require(root.Q<TextField>(className: "unity-text-field") != null &&
                root.Q<ScrollView>(className: "messages").style.display.value == DisplayStyle.Flex, "Open table chat");
            Submit(root, "table_chat");
            Require(root.Q<ScrollView>(className: "messages").style.display.value == DisplayStyle.None, "Close table chat");
            await CaptureUi(Path.Combine(sync, role + "-table"), false);
            CheckSeatLayout(root, 4);
            Submit(rack, "inspect-" + card.Id.Value);
            Require(root.Q("detail").Query<Label>().ToList().Any(label => label.text == title), "Same card detail");
            File.WriteAllText(Path.Combine(sync, role + ".done"), card.Id.Value.ToString());
            await Until(() => Directory.GetFiles(sync, "*.done").Length == 4, "Four independent table views");
            return $"public_card={card.Id.Value}/{card.CardId}\nowner={card.OwnerId.Value.Value}\ntitle={title}\nillustration={illustration.name}\n";
        }
    }
}
