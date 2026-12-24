using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Tabletop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class P6DeckViewTests
    {
        private sealed class Commands : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key;
        }
        private static void Click(VisualElement root, string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button; button.SendEvent(evt);
        }

        [UnityTest]
        public IEnumerator MapReordersPrivatelyAndDowsingBrowsesBothFullPilesWithoutSpendingOnCancel()
        {
            var obj = new GameObject("Deck UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>(); document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var commands = new Commands(); var a = new PlayerId(1); var b = new PlayerId(2); var c = new PlayerId(3);
                var definitions = new Dictionary<string, CardDefinition>
                {
                    ["map"] = new CardDefinition("map", "unnatural_axe", CardDeckType.Door, CardCategory.Special,
                        specialHandlerId: "find_a_map_peek_reorder_3", titleTr: "Harita"),
                    ["wand"] = new CardDefinition("wand", "base_game", CardDeckType.Treasure, CardCategory.Special,
                        specialHandlerId: "retrieve_any_card_from_discard", titleTr: "Su Bulma"),
                    ["door"] = new CardDefinition("door", "base_game", CardDeckType.Door, CardCategory.Monster, titleTr: "Kapı"),
                    ["treasure"] = new CardDefinition("treasure", "base_game", CardDeckType.Treasure, CardCategory.Equipment, titleTr: "Hazine")
                };
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), commands,
                    commands, new DomainEventBus(), card => definitions[card.CardId], () => { });
                var map = new VisibleCard(new CardInstanceId(1), "map", a, CardZone.Resolving, CardDeckType.Door);
                var preview = Enumerable.Range(10, 3).Select(i => new VisibleCard(new CardInstanceId(i), "door", null, CardZone.InDeck, CardDeckType.Door)).ToArray();
                void Render(PlayerId viewer, VisibleCard[] cards, VisibleCard[] peek)
                {
                    var projection = new ClientViewState(viewer, cards,
                        new Dictionary<PlayerId, int> { [a] = 1, [b] = 0, [c] = 0 }, peek);
                    view.Render(new ClientMatchState(projection, new[] { a, b, c }.Select(id => new ClientSeatState(id, "Seat " + id.Value,
                        false, 1, true, 1, 0, false, 0)), TurnPhase.StartOfTurnPrep, a, 1, 0, 0));
                }
                Render(a, new[] { map }, preview);
                Click(root, "map-down-10"); Click(root, "map-confirm");
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.ApplyMapOrder));
                Assert.That(commands.Last.Cards.Select(s => s.Card.Value), Is.EqualTo(new[] { 11, 10, 12 }));
                view.Reset(); Render(b, new[] { map }, Array.Empty<VisibleCard>());
                Assert.That(root.Q<Button>("map-confirm"), Is.Null);

                var wand = new VisibleCard(new CardInstanceId(2), "wand", a, CardZone.InHand, CardDeckType.Treasure);
                var discards = Enumerable.Range(100, 50).Select(i => new VisibleCard(new CardInstanceId(i), i < 125 ? "door" : "treasure", null,
                    CardZone.InDiscard, i < 125 ? CardDeckType.Door : CardDeckType.Treasure)).ToArray();
                view.Reset(); Render(a, new[] { wand }.Concat(discards).ToArray(), Array.Empty<VisibleCard>());
                void OpenWand() => typeof(TabletopView).GetMethod("OpenWandOfDowsingModal", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(view, new object[] { wand });
                OpenWand();
                Assert.That(root.Q<ScrollView>("dowsing-discard-scroll").Query<Button>().ToList().Count, Is.EqualTo(25));
                Assert.That(root.Q<Button>("wand-pick-124"), Is.Not.Null);
                commands.Last = null; Click(root, "dowsing-cancel");
                Assert.That(commands.Last, Is.Null);
                OpenWand(); Click(root, "dowsing-treasure-tab"); Click(root, "wand-pick-149");
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.PlaySpecialCard));
                Assert.That(commands.Last.Card, Is.EqualTo(wand.Id));
                Assert.That(commands.Last.OtherCard.Value, Is.EqualTo(149));
            }
            finally { UnityEngine.Object.Destroy(obj); UnityEngine.Object.Destroy(panel); }
            yield return null;
        }
    }
}
