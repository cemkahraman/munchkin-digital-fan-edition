using System;
using System.Collections.Generic;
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
        private sealed class Probe567Catalog : ICardCatalogLoader
        {
            private readonly LoadedCardCatalog _catalog;
            public Probe567Catalog(LoadedCardCatalog catalog) => _catalog = catalog;
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> packages, bool verify) => _catalog;
        }

        private async Awaitable<ulong> FindDeckProbeSeed()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            var loader = new Probe567Catalog(catalog);
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            for (ulong seed = 1; seed <= 65536; seed++)
            {
                using var server = new MatchServer(seats[0], loader, new ServerClock(), new MonotonicClock(), new DomainEventBus());
                foreach (var seat in seats)
                {
                    if (seat != seats[0]) server.Lobby.TryJoin(seat);
                    server.Lobby.TrySetProfile(seat, "Deck fixture", LobbyGender.Female);
                }
                server.Lobby.TrySetRules(seats[0], new[] { "base_game", "unnatural_axe" }, false);
                foreach (var seat in seats) server.Lobby.TrySetReady(seat, true);
                if (!server.TryStart(seats[0], seed)) continue;
                foreach (var seat in seats) server.TrySetPreparationReady(seat, true);
                var actor = server.ActiveTurnPlayer.Value;
                var hand = server.CreateClientState(actor).View.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray();
                bool map = hand.Any(c => catalog.CardsById[c.CardId].SpecialHandlerId == "find_a_map_peek_reorder_3");
                bool level = hand.Any(c => catalog.CardsById[c.CardId].Category == CardCategory.GoUpLevel &&
                    string.IsNullOrEmpty(catalog.CardsById[c.CardId].SpecialHandlerId));
                if (map && level && seats.Any(seat => server.CreateClientState(seat).View.Cards.Any(c =>
                    c.OwnerId == seat && c.Zone == CardZone.InHand &&
                    catalog.CardsById[c.CardId].SpecialHandlerId == "retrieve_any_card_from_discard"))) return seed;
                if (seed % 64 == 0) await Awaitable.NextFrameAsync(_cancellation);
            }
            throw new InvalidOperationException("No deterministic Map/Wand/GUAL seed in probe range.");
        }

        private async Awaitable RunPackage567Network(string[] args)
        {
            string directory = Argument(args, "--mpc-p567-network");
            string role = Argument(args, "--mpc-role");
            Directory.CreateDirectory(directory);
            int exit = 1;
            try
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                await Until(() => root.Q("home") != null, "P567 home");
                // All roles derive the same actual deck; no server card injection or alternate rules.
                ulong seed = ulong.TryParse(Argument(args, "--mpc-seed"), out ulong configuredSeed)
                    ? configuredSeed : await FindDeckProbeSeed();
                Debug.Log("P567 deck probe seed=" + seed + " role=" + role);
                ushort port = ushort.Parse(Argument(args, "--mpc-port"));
                Require(role == "host" ? _root.StartHostDirectIp("127.0.0.1", port) :
                    _root.StartClientDirectIp("127.0.0.1", port), "P567 transport");
                await Until(() => _root.State != null, "P567 initial state");
                var me = _root.State.View.Viewer;
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetProfile, text: "Deste " + me.Value, value: 1)), "P567 profile");
                if (role == "host")
                {
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetRules, value: 1)), "P567 packages");
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: 1)), "P567 host rule acknowledgement");
                    await Until(() => _root.State.Seats.Any(s => s.Id == me && s.Ready), "P567 rules before readiness");
                    File.WriteAllText(Path.Combine(directory, "rules.ready.flag"), "ready");
                }
                await Until(() => File.Exists(Path.Combine(directory, "rules.ready.flag")), "P567 rules applied");
                // Host's rule update revokes previous lobby readiness; wait for a shared barrier first.
                File.WriteAllText(Path.Combine(directory, role + ".profile.flag"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.profile.flag").Length == 3, "P567 profiles");
                // Give reliable ordered RPC handling one frame, then each seat confirms readiness.
                await Awaitable.NextFrameAsync(_cancellation);
                Require(_root.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: 1)), "P567 ready");
                await Until(() => _root.State.Seats.Count == 3 && _root.State.Seats.All(s => s.Ready), "P567 ready seats");
                if (role == "host") Require(_root.TrySend(new MatchCommand(MatchCommandKind.StartMatch, seed: seed)), "P567 start");
                await Until(() => _root.State.TurnNumber == 1, "P567 deal");
                await CompleteInitialPreparation(root);
                var actor = _root.State.ActivePlayer.Value;
                if (me == actor)
                {
                    var map = _root.State.View.Cards.Single(c => c.OwnerId == me && c.Zone == CardZone.InHand &&
                        _root.ProbeCatalog.CardsById[c.CardId].SpecialHandlerId == "find_a_map_peek_reorder_3");
                    Submit(root, "inspect-" + map.Id.Value);
                    Submit(root, "special-find-map");
                }
                await Until(() => _root.State.View.Cards.Any(c => c.Zone == CardZone.Resolving &&
                    _root.ProbeCatalog.CardsById[c.CardId].SpecialHandlerId == "find_a_map_peek_reorder_3"), "P567 map resolving");
                CheckPrivateState(_root.State);
                if (me == actor)
                {
                    Require(_root.State.View.PrivateDoorPeek.Count == 3, "P567 owner private preview");
                    var ids = _root.State.View.PrivateDoorPeek.Select(c => c.Id.Value).ToArray();
                    File.WriteAllText(Path.Combine(directory, "map-order.txt"), string.Join(",", new[] { ids[1], ids[0], ids[2] }));
                    await CaptureUi(Path.Combine(directory, role + "-map"), false, 1920, 1080);
                    File.WriteAllText(Path.Combine(directory, role + ".preview.flag"), "owner=3");
                    await Until(() => Directory.GetFiles(directory, "*.preview.flag").Length == 3, "P567 three preview observations");
                    Submit(root, "map-down-" + ids[0]);
                    Submit(root, "map-confirm");
                }
                else
                {
                    Require(_root.State.View.PrivateDoorPeek.Count == 0, "P567 spectator has no map faces");
                    Require(root.Q<Button>("map-confirm") == null, "P567 spectator has no map controls");
                    File.WriteAllText(Path.Combine(directory, role + ".preview.flag"), "private_peek=0");
                }
                await Until(() => _root.State.View.Cards.Any(c => c.Zone == CardZone.InDiscard &&
                    _root.ProbeCatalog.CardsById[c.CardId].SpecialHandlerId == "find_a_map_peek_reorder_3"), "P567 map consumed");
                if (me == actor)
                {
                    var gual = _root.State.View.Cards.First(c => c.OwnerId == me && c.Zone == CardZone.InHand &&
                        _root.ProbeCatalog.CardsById[c.CardId].Category == CardCategory.GoUpLevel &&
                        string.IsNullOrEmpty(_root.ProbeCatalog.CardsById[c.CardId].SpecialHandlerId));
                    Require(_root.TrySend(new MatchCommand(MatchCommandKind.PlayGoUpLevel, gual.Id)), "P567 public Treasure discard");
                }
                await Until(() => _root.State.View.Cards.Any(c => c.Zone == CardZone.InDiscard && c.DeckType == CardDeckType.Treasure), "P567 Treasure discard replicated");
                var target = _root.State.View.Cards.First(c => c.Zone == CardZone.InDiscard && c.DeckType == CardDeckType.Treasure);
                var wand = _root.State.View.Cards.FirstOrDefault(c => c.OwnerId == me && c.Zone == CardZone.InHand &&
                    _root.ProbeCatalog.CardsById[c.CardId].SpecialHandlerId == "retrieve_any_card_from_discard");
                if (wand.Id.Value != 0)
                {
                    Submit(root, "inspect-" + wand.Id.Value);
                    Submit(root, "special-wand-dowsing");
                    Submit(root, "dowsing-cancel");
                    Require(_root.State.View.Cards.Any(c => c.Id == wand.Id && c.Zone == CardZone.InHand), "P567 cancel retains Wand");
                    Submit(root, "inspect-" + wand.Id.Value);
                    Submit(root, "special-wand-dowsing");
                    Submit(root, "dowsing-treasure-tab");
                    await CaptureUi(Path.Combine(directory, role + "-dowsing"), false, 1920, 1080);
                    Submit(root, "wand-pick-" + target.Id.Value);
                    await Until(() => _root.State.View.Cards.Any(c => c.Id == target.Id && c.OwnerId == me && c.Zone == CardZone.InHand), "P567 actual retrieved card");
                    Require(_root.State.View.Cards.Any(c => c.Id == wand.Id && c.Zone == CardZone.InDiscard), "P567 Wand spent");
                    File.WriteAllText(Path.Combine(directory, "dowsing.done.flag"), "actor=" + me.Value);
                }
                await Until(() => File.Exists(Path.Combine(directory, "dowsing.done.flag")), "P567 Dowsing completed");
                if (me == actor) Require(_root.TrySend(new MatchCommand(MatchCommandKind.KickDoor)), "P567 next Door");
                int firstDoor = int.Parse(File.ReadAllText(Path.Combine(directory, "map-order.txt")).Split(',')[0]);
                await Until(() => _root.State.View.Cards.Any(c => c.Id.Value == firstDoor &&
                    c.Zone is (CardZone.RevealedOnTable or CardZone.InCombat)), "P567 exact next reordered Door");
                CheckPrivateState(_root.State);
                File.WriteAllText(Path.Combine(directory, role + ".verified.flag"), "ready");
                await Until(() => Directory.GetFiles(directory, "*.verified.flag").Length == 3, "P567 final observations");
                File.WriteAllText(Path.Combine(directory, role + ".txt"),
                    $"PASS\nrole={role}\nseed={seed}\nactive={actor.Value}\nmap_owner_preview=3\nmap_spectator_privacy=PASS\n" +
                    "map_reorder_UI=PASS\nnext_reordered_door=PASS\ndowsing_cancel=PASS\ndowsing_treasure_select=PASS\nactual_network_commands=PASS\ninput=programmatic_UI\nvisual=offscreen_UI\n");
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
