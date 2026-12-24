using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    public sealed partial class NetworkSessionProbe
    {
        private async Awaitable RunLocalCombat(string[] args)
        {
            string directory = Argument(args, "--mpc-local-combat");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Local main menu");
                await CapturePlayerFrame(Path.Combine(directory, "home"));
                ulong seed = ulong.TryParse(Argument(args, "--mpc-seed"), out ulong selectedSeed) ? selectedSeed : 12;
                _root.LocalSeedOverride = seed;
                Submit(root, "local_game");
                while (root.Q("local-seats").childCount != 3) Submit(root, "remove_seat");
                await CapturePlayerFrame(Path.Combine(directory, "setup"));
                Submit(root, "start_local");
                await Until(() => _root.State?.TurnNumber > 0, "Local preparation");
                await CompleteInitialPreparation(root);
                await Until(() => _root.State?.Combat != null, "Local bot entered combat");
                CombatState battle = _root.State.Combat;
                Require(battle.Owner != _root.State.View.Viewer && battle.Stage != CombatStage.Unsupported, "Bot supported fight");
                CheckPrivateState(_root.State);
                await CapturePlayerFrame(Path.Combine(directory, "bot-combat"));
                await Until(() => _root.State.TurnNumber == 2, "Bot resolves fight, charity, handoff");
                CombatStage expected = Argument(args, "--mpc-case") == "escape" ? CombatStage.Escaped : CombatStage.Won;
                Require(_root.State.ActivePlayer.Value.Value == battle.Owner.Value % 3 + 1 && _root.State.Combat.Stage == expected,
                    "Bot resolves through authority and hands off clockwise");
                CheckPrivateState(_root.State);
                await CapturePlayerFrame(Path.Combine(directory, "human-turn"));
                File.WriteAllText(Path.Combine(directory, "local.txt"), $"PASS\nseed={seed}\nseats=3\nbot_owner={battle.Owner.Value}\n" +
                    $"outcome={_root.State.Combat.Stage}\nturn={_root.State.TurnNumber}\nactive={_root.State.ActivePlayer.Value.Value}\nprivacy=PASS\n" +
                    "input=programmatic_UI\nvisual_fixture=false\n");
                exit = 0;
            }
            catch (Exception error) { UnityEngine.Debug.LogException(error); File.WriteAllText(Path.Combine(directory, "local.txt"), "FAIL\n" + error); }
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }

        // Layout fixtures use public catalog definitions. They never read a bot or opponent's private hand.
        private ClientMatchState MakePopulatedTable(ClientMatchState source, int viewer, int handCount = 8)
        {
            var definitions = _root.ProbeCatalog.CardsById.Values.OrderBy(c => c.CardId, StringComparer.Ordinal).ToArray();
            var equipment = definitions.Where(c => c.Category == CardCategory.Equipment).ToArray();
            var identities = definitions.Where(c => c.Category is CardCategory.Race or CardCategory.Class).ToArray();
            var cards = new List<VisibleCard>();
            int id = 1000;
            foreach (ClientSeatState seat in source.Seats)
            {
                for (int index = 0; index < 3; index++)
                {
                    cards.Add(new VisibleCard(new CardInstanceId(id++), identities[(seat.Id.Value + index) % identities.Length].CardId,
                        seat.Id, CardZone.Equipped, CardDeckType.Door));
                    cards.Add(new VisibleCard(new CardInstanceId(id++), equipment[(seat.Id.Value * 3 + index) % equipment.Length].CardId,
                        seat.Id, CardZone.Equipped, CardDeckType.Treasure));
                    cards.Add(new VisibleCard(new CardInstanceId(id++), equipment[(seat.Id.Value * 5 + index + 4) % equipment.Length].CardId,
                        seat.Id, CardZone.InBackpack, CardDeckType.Treasure));
                }
            }
            for (int index = 0; index < handCount; index++)
            {
                CardDefinition definition = definitions[(index * 7 + viewer) % definitions.Length];
                cards.Add(new VisibleCard(new CardInstanceId(id++), definition.CardId, new PlayerId(viewer), CardZone.InHand, definition.DeckType));
            }
            var monster = new VisibleCard(new CardInstanceId(id++), "base_lame_goblin", null, CardZone.InCombat, CardDeckType.Door);
            cards.Add(monster);
            var discardedDoor = new VisibleCard(new CardInstanceId(id++), identities[0].CardId, null, CardZone.InDiscard, CardDeckType.Door);
            var discardedTreasure = new VisibleCard(new CardInstanceId(id++), equipment[0].CardId, null, CardZone.InDiscard, CardDeckType.Treasure);
            cards.Add(discardedDoor);
            cards.Add(discardedTreasure);
            var counts = source.Seats.ToDictionary(s => s.Id, s => s.Id.Value == viewer ? handCount : 8);
            var doorCounts = source.Seats.ToDictionary(s => s.Id, s =>
                s.Id.Value == viewer
                    ? cards.Count(c => c.Zone == CardZone.InHand && c.OwnerId == s.Id && c.DeckType == CardDeckType.Door)
                    : 4);
            var treasureCounts = source.Seats.ToDictionary(s => s.Id, s =>
                s.Id.Value == viewer
                    ? cards.Count(c => c.Zone == CardZone.InHand && c.OwnerId == s.Id && c.DeckType == CardDeckType.Treasure)
                    : 4);
            var view = new ClientViewState(new PlayerId(viewer), cards, counts, Array.Empty<VisibleCard>(), doorCounts, treasureCounts);
            return new ClientMatchState(view, source.Seats, TurnPhase.CombatSubflow, new PlayerId(2), 1, 0, 0, 0,
                new CombatState(1, new PlayerId(2), monster.Id, CombatStage.Decision, 4, 1, false, 1, 0, 1, 1),
                new[] { new PublicPileState(CardDeckType.Door, 71, 1, discardedDoor, 0),
                    new PublicPileState(CardDeckType.Treasure, 49, 1, discardedTreasure, 0) });
        }

        private async Awaitable ShowFixture(ClientMatchState fixture)
        {
            _root.Events.Publish(new ClientMatchStateChangedEvent(fixture));
            float settle = Time.realtimeSinceStartup + 0.65f;
            await Until(() => Time.realtimeSinceStartup >= settle, "Table layout and card motion settled");
        }

        private static void CheckHandActionBounds(VisualElement row)
        {
            foreach (Button button in row.Query<Button>().ToList().Where(button =>
                         button.name == "table_equip" || button.name == "table_stow" || button.name == "table_identity"))
            {
                Rect bounds = button.worldBound;
                Require(bounds.xMin >= 0 && bounds.yMin >= 0 && bounds.xMax <= Screen.width && bounds.yMax <= Screen.height,
                    "Hand action stays inside the player display " + button.name + " " + bounds);
            }
        }

        private void CheckPopulatedLayout(VisualElement root, ClientMatchState fixture)
        {
            var seats = root.Q("seats").Query(className: "seat").ToList();
            Require(seats.Count == fixture.Seats.Count, "Exact seat count");
            var own = root.Q("seat-" + fixture.View.Viewer.Value);
            Require(own.ClassListContains("viewer-seat"), "Viewer at bottom");
            Rect reference = seats.First(s => s != own).worldBound;
            foreach (VisualElement seat in seats)
            {
                if (seat == own)
                    Require(seat.worldBound.width >= reference.width - 1.1f && seat.worldBound.height >= reference.height - 1.1f,
                        "Viewer panel at least as large as opponents");
                else
                    Require(seat == own || (Math.Abs(seat.worldBound.width - reference.width) <= 1.1f && Math.Abs(seat.worldBound.height - reference.height) <= 1.1f),
                        "Equivalent public inventory area " + seat.name + "=" + seat.worldBound + " reference=" + reference);
                Require(!seats.Any(other => other != seat && other.worldBound.Overlaps(seat.worldBound)), "No seat overlaps");
                Require(seat.Q("rack-" + seat.name.Substring(5)).Query(className: "table-card").ToList().Count == 9,
                    "Equal filled inventory card capacity");
                Require(seat.Query(className: "inventory-group").ToList().Count == 3, "Three inventory sections");
                if (seat != own) Require(own.worldBound.center.y > seat.worldBound.center.y, "Bottom viewer orientation");
            }
            Require(root.Q("piles").Query(className: "pile-slot").ToList().Count == 4, "Four separate piles");
            Rect board = root.Q("seats").worldBound;
            int viewerIndex = fixture.Seats.ToList().FindIndex(seat => seat.Id == fixture.View.Viewer);
            for (int offset = 0; offset < fixture.Seats.Count; offset++)
            {
                PlayerId seat = fixture.Seats[(viewerIndex + offset) % fixture.Seats.Count].Id;
                double angle = 2 * Math.PI * offset / fixture.Seats.Count;
                float expectedX = offset == 0 ? 0.1375f : (float)(0.5 - 0.38 * Math.Sin(angle));
                float expectedY = offset == 0 ? 1.04f : (float)(0.44 + 33f / 100f * Math.Cos(angle));
                Vector2 center = root.Q("seat-" + seat.Value).worldBound.center;
                Require(Math.Abs(center.x - (board.x + board.width * expectedX)) <= 1.1 &&
                    Math.Abs(center.y - (board.y + board.height * expectedY)) <= 1.1,
                    "Equal angular spacing and clockwise order");
                Require(!root.Q("seat-" + seat.Value).worldBound.Overlaps(root.Q("public-cards").worldBound), "Encounter clear of seat areas");
            }
            Require(root.Q("hand").Query(className: "table-card").ToList().Count == fixture.View.HandCounts[fixture.View.Viewer], "Only own fan hand");
            CheckPrivateState(fixture);
        }

        private async Awaitable RunTabletopGallery(string[] args)
        {
            string directory = Argument(args, "--mpc-acceptance-gallery");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Gallery menu");
                foreach (int count in new[] { 3, 4, 5, 6 })
                {
                    Submit(root, "local_game");
                    while (root.Q("local-seats").childCount != count)
                        Submit(root, root.Q("local-seats").childCount < count ? "add_seat" : "remove_seat");
                    _root.LocalSeedOverride = 32;
                    Submit(root, "start_local");
                    await Until(() => _root.State?.TurnNumber > 0, "Gallery live table entry");
                    _root.SuspendProbePresentation = true;
                    ClientMatchState actual = _root.State;
                    foreach (int viewer in new[] { 1, 2 })
                    {
                        ClientMatchState fixture = MakePopulatedTable(actual, viewer);
                        await ShowFixture(fixture);
                        string prefix = Path.Combine(directory, "table-" + count + "-viewer-" + viewer);
                        File.WriteAllText(prefix + "-layout.txt", seatsGeometry(root, fixture));
                        await CapturePlayerFrame(prefix);
                        CheckPopulatedLayout(root, fixture);
                        var card = fixture.View.Cards.First(c => c.Zone == CardZone.InHand);
                        var row = root.Q("hand").Q("card-" + card.Id.Value);
                        using (var hover = PointerEnterEvent.GetPooled()) { hover.target = row; row.SendEvent(hover); }
                        Require(row.ClassListContains("raised"), "Fan pointer raises card");
                        string description = _root.ProbeCatalog.CardsById[card.CardId].DescriptionTr;
                        Require(root.Q("hover-card").Query<Label>().ToList().Any(l => l.text == description), "Full original Turkish description");
                        await CapturePlayerFrame(prefix + "-hover");
                        using (var hover = PointerLeaveEvent.GetPooled()) { hover.target = row; row.SendEvent(hover); }
                        Submit(root, "inventory-gear-1");
                        Require(root.Q("detail").Query(className: "table-card").ToList().Count == 3, "Full inventory expansion");
                        Submit(root, "inspect_close");
                        Submit(root, "inspect-" + card.Id.Value);
                        Require(root.Q("detail").Q<Image>().image.name == _root.ProbeCatalog.CardsById[card.CardId].ArtAssetId,
                            "Correct unmodified catalog art");
                        Submit(root, "inspect_close");
                        var geometry = seatsGeometry(root, fixture);
                        File.WriteAllText(prefix + "-layout.txt", geometry);
                    }
                    if (count == 4)
                    {
                        foreach (int cards in new[] { 1, 20 })
                        {
                            var fixture = MakePopulatedTable(actual, 1, cards);
                            var view = new ClientViewState(fixture.View.Viewer,
                                fixture.View.Cards.Where(card => card.Zone != CardZone.InCombat),
                                fixture.View.HandCounts.ToDictionary(pair => pair.Key, pair => pair.Value), Array.Empty<VisibleCard>(),
                                fixture.View.HandDoorCounts.ToDictionary(pair => pair.Key, pair => pair.Value),
                                fixture.View.HandTreasureCounts.ToDictionary(pair => pair.Key, pair => pair.Value));
                            fixture = new ClientMatchState(view, fixture.Seats, TurnPhase.StartOfTurnPrep,
                                fixture.View.Viewer, 1, 0, 0, piles: fixture.Piles);
                            await ShowFixture(fixture);
                            CheckPopulatedLayout(root, fixture);
                            await CapturePlayerFrame(Path.Combine(directory, "hand-" + cards));
                            if (cards == 20)
                            {
                                var item = fixture.View.Cards.Last(card => card.Zone == CardZone.InHand &&
                                    _root.ProbeCatalog.CardsById[card.CardId].Category == CardCategory.Equipment);
                                var row = root.Q("hand").Q("card-" + item.Id.Value);
                                using (var hover = PointerEnterEvent.GetPooled()) { hover.target = row; row.SendEvent(hover); }
                                float raised = Time.realtimeSinceStartup + 0.25f;
                                await Until(() => Time.realtimeSinceStartup >= raised, "Crowded hand action focus");
                                CheckHandActionBounds(row);
                                await CapturePlayerFrame(Path.Combine(directory, "hand-20-actions"));
                            }
                        }
                    }
                    _root.SuspendProbePresentation = false;
                    Submit(root, "leave-table");
                    await Until(() => root.Q("home") != null, "Gallery return home");
                }
                File.WriteAllText(Path.Combine(directory, "gallery.txt"), "PASS\nseats=3,4,5,6\nviewers=1,2\npublic_cards_per_seat=9\ninventory_groups=3\n" +
                    "hand_cases=1,8,20\nhover=programmatic_pointer_event\ninspection=programmatic_navigation_submit\nvisual_fixture=true\n" +
                    "fixture_source=public_catalog_definitions\nprivate_opponent_hand_read=false\nrender_texture=false\n");
                exit = 0;
            }
            catch (Exception error) { UnityEngine.Debug.LogException(error); File.WriteAllText(Path.Combine(directory, "gallery.txt"), "FAIL\n" + error); }
            _root.SuspendProbePresentation = false;
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }

        private static string seatsGeometry(VisualElement root, ClientMatchState fixture) =>
            "visual_fixture=true\nviewer=" + fixture.View.Viewer.Value + "\n" +
            string.Join("\n", root.Q("seats").Query(className: "seat").ToList().Select(s => s.name + "=" + s.worldBound)) +
            "\npublic_cards_per_seat=9\narea_rounding_tolerance_px=1.1\n";
    }
}
