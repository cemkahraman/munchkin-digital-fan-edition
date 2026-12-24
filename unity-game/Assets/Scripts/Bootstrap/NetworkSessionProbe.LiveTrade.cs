using System;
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
        private ulong QuietTradeSeed()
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
                bool quiet = true;
                for (int turn = 0; turn < 2; turn++)
                {
                    var actor = server.ActiveTurnPlayer.Value;
                    if (!server.TryKickOpenTheDoor(actor)) { quiet = false; break; }
                    var view = server.CreateClientState(actor);
                    var door = view.View.Cards.FirstOrDefault(card => card.Zone == CardZone.RevealedOnTable);
                    if (door.Id.Value == 0 || catalog.CardsById[door.CardId].Category is not
                        (CardCategory.Race or CardCategory.Class or CardCategory.Enhancer) ||
                        !server.TryResolveRevealedDoor(actor) || !server.TryLootTheRoom(actor) || !server.TryEndTurn(actor))
                    { quiet = false; break; }
                    var charity = server.CreateClientState(actor);
                    if (charity.CharityExcess > 0 && !server.TryApplyCommand(actor,
                        new MatchCommand(MatchCommandKind.Charity, cards: charity.View.Cards
                            .Where(card => card.OwnerId == actor && card.Zone == CardZone.InHand)
                            .Take(charity.CharityExcess).Select(card => new MatchCardSelection(card.Id)))))
                    { quiet = false; break; }
                    if (!server.TryAdvanceTurn()) { quiet = false; break; }
                }
                if (quiet) return seed;
            }
            throw new InvalidOperationException("No deterministic two-turn trade fixture seed.");
        }

        private async Awaitable RunPackage234Network(string[] args)
        {
            string directory = Argument(args, "--mpc-p234-network");
            string role = Argument(args, "--mpc-role");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "Trade network home");
                ushort port = ushort.Parse(Argument(args, "--mpc-port"));
                Require(role == "host" ? _root.StartHostDirectIp("127.0.0.1", port) :
                    _root.StartClientDirectIp("127.0.0.1", port), "Trade transport startup");
                await Until(() => _root.State != null, "Trade initial seat");
                var me = _root.State.View.Viewer;
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetProfile, text: "Takas " + me.Value, value: 1)), "Trade profile");
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: 1)), "Trade lobby ready");
                await Until(() => _root.State.Seats.Count == 3 && _root.State.Seats.All(seat => seat.Ready), "Trade three ready humans");
                ulong seed = QuietTradeSeed();
                if (role == "host") Require(_root.TrySend(new MatchCommand(MatchCommandKind.StartMatch, seed: seed)), "Trade start");
                await Until(() => _root.State.TurnNumber == 1, "Trade initial deal");
                await CompleteInitialPreparation(root);
                var order = _root.State.Seats.Select(seat => seat.Id).ToArray();
                var a = _root.State.ActivePlayer.Value;
                int index = Array.IndexOf(order, a);
                var b = order[(index + 1) % 3];
                var c = order[(index + 2) % 3];
                if (me == a)
                {
                    Submit(root, "action-trade");
                    Submit(root, "trade-invite-" + c.Value);
                }
                if (me == a || me == c)
                {
                    await Until(() => _root.State.TradeSession != null, "Bilateral negotiation replication");
                    if (me == c) await Until(() => _root.State.TradeSession.FromCards.Count == 1, "First side offer");
                    var card = _root.State.View.Cards.First(card => card.OwnerId == me && card.Zone == CardZone.InHand);
                    var toggle = root.Q<Toggle>("trade-pick-" + card.Id.Value);
                    Require(toggle != null, "Own hand card offered by normal toggle");
                    toggle.value = true;
                    Submit(root, "trade-update-offer");
                    await Until(() => _root.State.TradeSession != null && _root.State.TradeSession.FromCards.Count == 1 &&
                        _root.State.TradeSession.ToCards.Count == 1, "Two revised offers replicated");
                    await CaptureUi(Path.Combine(directory, role + "-trade"), false, 1920, 1080);
                    File.WriteAllText(Path.Combine(directory, role + ".shot.flag"), "ready");
                    await Until(() => Directory.GetFiles(directory, "*.shot.flag").Length == 2, "Both real participant screens");
                    if (me == c) await Until(() => _root.State.TradeSession.FromConfirmed, "First participant consent");
                    Submit(root, "trade-confirm");
                    await Until(() => _root.State.TradeSession == null && _root.State.TradeDeliveries.Count == 2, "Agreement settles");
                    Require(_root.State.TradeDeliveries.Count(receipt => receipt.Status == TradeDeliveryStatus.Delivered) == 1 &&
                        _root.State.TradeDeliveries.Count(receipt => receipt.Status == TradeDeliveryStatus.Pending) == 1,
                        "Active side now, other side deferred");
                    File.WriteAllText(Path.Combine(directory, role + ".agreed.flag"), "ready");
                }
                await Until(() => Directory.GetFiles(directory, "*.agreed.flag").Length == 2, "Agreement observed by both");
                if (me == b)
                    Require(_root.State.TradeSession == null && _root.State.TradeDeliveries.Count == 0,
                        "Third participant sees no private offer or receipt");
                CheckPrivateState(_root.State);
                for (int turn = 0; turn < 2; turn++)
                {
                    string sync = Path.Combine(directory, "turn-" + turn);
                    Directory.CreateDirectory(sync);
                    await PlayNonCombatTurn(role, new[] { "--mpc-sync", sync });
                }
                Require(_root.State.TurnNumber == 3 && _root.State.ActivePlayer == c &&
                    _root.State.Phase == TurnPhase.StartOfTurnPrep, "Deferred side starts before its Door");
                if (me == a || me == c)
                {
                    Require(_root.State.TradeDeliveries.Count == 2 && _root.State.TradeDeliveries.All(receipt =>
                        receipt.Status == TradeDeliveryStatus.Delivered), "Both promised cards delivered exactly once");
                    var incoming = _root.State.TradeDeliveries.Single(receipt => receipt.To == me);
                    Require(_root.State.View.Cards.Any(card => card.Id == incoming.Card.Id && card.OwnerId == me && card.Zone == CardZone.InHand),
                        "The actual incoming card reached its own private hand");
                }
                CheckPrivateState(_root.State);
                File.WriteAllText(Path.Combine(directory, role + ".verified.flag"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.verified.flag").Length == 3, "Three independent final observations");
                File.WriteAllText(Path.Combine(directory, role + ".txt"),
                    $"PASS\nrole={role}\nseed={seed}\na={a.Value}\nb={b.Value}\nc={c.Value}\nturn=3\n" +
                    "live_offer_UI=PASS\nrevision_and_two_consents=PASS\ndelayed_delivery_before_door=PASS\nprivacy=PASS\ninput=programmatic_UI\n");
                exit = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                File.WriteAllText(Path.Combine(directory, role + ".txt"), "FAIL\n" + error);
            }
            _root.Disconnect();
            UnityEngine.Application.Quit(exit);
        }
    }
}
