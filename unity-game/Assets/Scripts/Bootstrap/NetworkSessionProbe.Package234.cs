using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    public sealed partial class NetworkSessionProbe
    {
        // Public catalog layout fixtures only: these never inspect another seat's actual hand.
        private async Awaitable RunPackage234Gallery(string[] args)
        {
            string directory = Argument(args, "--mpc-p234-gallery");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                foreach (int count in new[] { 3, 6 })
                {
                    await Until(() => root.Q("home") != null, "P234 home");
                    _root.LocalSeedOverride = 23;
                    Submit(root, "local_game");
                    while (root.Q("local-seats").childCount != count)
                        Submit(root, root.Q("local-seats").childCount < count ? "add_seat" : "remove_seat");
                    Submit(root, "start_local");
                    await Until(() => _root.State?.Phase == TurnPhase.CharacterPreparation, "P234 real table mounted");
                    _root.SuspendProbePresentation = true;
                    var source = MakePopulatedTable(_root.State, _root.State.View.Viewer.Value);
                    var viewer = source.View.Viewer;
                    var seats = source.Seats.Select(seat => new ClientSeatState(seat.Id, seat.Name, seat.IsBot,
                        seat.Id == viewer ? 2 : 1, true, seat.Id == viewer ? 5 : 3, 8, false, seat.Control, seat.Avatar)).ToArray();
                    var cards = source.View.Cards.Where(card => card.Zone != CardZone.InCombat &&
                        !(card.OwnerId == viewer && card.Zone == CardZone.InHand)).ToList();
                    var examples = new[] { "base_warrior", "base_dwarf", "db_knight_light", "base_cheat", "db_cursed_thingy", "db_tinfoil_hat" };
                    int id = 4000;
                    foreach (string key in examples)
                    {
                        var def = _root.ProbeCatalog.CardsById[key];
                        cards.Add(new VisibleCard(new CardInstanceId(id++), key, viewer, CardZone.InHand, def.DeckType));
                    }
                    var restricted = _root.ProbeCatalog.CardsById.Values.First(def => def.Category == CardCategory.Equipment &&
                        (def.Restrictions.AllowedClasses.Count > 0 || def.Restrictions.AllowedRaces.Count > 0));
                    var restrictedCard = new VisibleCard(new CardInstanceId(id++), restricted.CardId, viewer, CardZone.InHand, restricted.DeckType);
                    cards.Add(restrictedCard);
                    var cursed = cards.FindIndex(card => card.OwnerId == viewer && card.Zone == CardZone.Equipped &&
                        _root.ProbeCatalog.CardsById[card.CardId].Category == CardCategory.Equipment);
                    var cursedCard = cards[cursed];
                    cards[cursed] = new VisibleCard(cursedCard.Id, cursedCard.CardId, viewer, CardZone.Equipped,
                        cursedCard.DeckType, cursed: true);
                    var handCounts = source.View.HandCounts.ToDictionary(pair => pair.Key, pair => pair.Value);
                    handCounts[viewer] = examples.Length + 1;
                    var doorCounts = seats.ToDictionary(seat => seat.Id, seat => seat.Id == viewer
                        ? cards.Count(card => card.OwnerId == viewer && card.Zone == CardZone.InHand && card.DeckType == CardDeckType.Door) : 4);
                    var treasureCounts = seats.ToDictionary(seat => seat.Id, seat => seat.Id == viewer
                        ? handCounts[viewer] - doorCounts[viewer] : 4);
                    var view = new ClientViewState(viewer, cards, handCounts, Array.Empty<VisibleCard>(), doorCounts, treasureCounts);
                    var table = new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, viewer, 4, 0, 0, piles: source.Piles);
                    await ShowFixture(table);
                    await CaptureUi(Path.Combine(directory, "table-" + count + "-1080"), false, 1920, 1080);
                    await CaptureUi(Path.Combine(directory, "table-" + count + "-720"), false, 1280, 720);
                    Submit(root, "inspect-" + restrictedCard.Id.Value);
                    await CaptureUi(Path.Combine(directory, "restrictions-" + count), false, 1920, 1080);
                    Submit(root, "inspect_close");

                    var other = seats.First(seat => seat.Id != viewer).Id;
                    var ownOffer = cards.Where(card => card.OwnerId == viewer && card.Zone == CardZone.InHand).Take(3).ToArray();
                    var counterOffer = new[] {
                        new VisibleCard(new CardInstanceId(5000), "base_cleric", other, CardZone.InHand, CardDeckType.Door),
                        cards.First(card => card.OwnerId == other && card.Zone == CardZone.InBackpack)
                    };
                    var trade = new TradeSessionState(1, 3, viewer, other, ownOffer, counterOffer, true, false, "İki tarafın son teklifi");
                    var tradeTable = new ClientMatchState(view, seats, TurnPhase.StartOfTurnPrep, viewer, 4, 0, 0,
                        piles: source.Piles, tradeSession: trade);
                    await ShowFixture(tradeTable);
                    Require(root.Q<Button>("trade-confirm") != null, "Bilateral trade controls mounted");
                    await CaptureUi(Path.Combine(directory, "trade-" + count + "-1080"), false, 1920, 1080);
                    await CaptureUi(Path.Combine(directory, "trade-" + count + "-720"), false, 1280, 720);
                    _root.SuspendProbePresentation = false;
                    _root.Disconnect();
                    await Until(() => !_root.IsBusy, "P234 fixture cleanup");
                }
                File.WriteAllText(Path.Combine(directory, "result.txt"),
                    "PASS\nseats=3,6\nfixtures=public_catalog_layout\nvisual=offscreen_UI\nresolutions=1920x1080,1280x720\ninput=programmatic_UI\n");
                exit = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                File.WriteAllText(Path.Combine(directory, "result.txt"), "FAIL\n" + error);
            }
            _root.SuspendProbePresentation = false;
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }
    }
}
