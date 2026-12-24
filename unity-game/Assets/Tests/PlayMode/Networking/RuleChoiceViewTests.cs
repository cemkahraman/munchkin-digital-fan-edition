using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Tabletop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class RuleChoiceViewTests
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
        public IEnumerator RuleChoiceModalsSendPaymentAndRevisionOnlyForTheEligibleViewer()
        {
            var obj = new GameObject("Rule choice UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>(); document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var commands = new Commands();
                var a = new PlayerId(1); var b = new PlayerId(2); var c = new PlayerId(3);
                var cost = new VisibleCard(new CardInstanceId(11), "cost", a, CardZone.InHand, CardDeckType.Door);
                var top = new VisibleCard(new CardInstanceId(12), "top", null, CardZone.InDiscard, CardDeckType.Treasure);
                var curse = new VisibleCard(new CardInstanceId(13), "curse", b, CardZone.Resolving, CardDeckType.Door);
                var definitions = new Dictionary<string, CardDefinition> {
                    ["cost"] = new CardDefinition("cost", "base_game", CardDeckType.Door, CardCategory.Class, titleTr: "Ödeme"),
                    ["top"] = new CardDefinition("top", "base_game", CardDeckType.Treasure, CardCategory.Equipment, titleTr: "Diriltilecek"),
                    ["curse"] = new CardDefinition("curse", "base_game", CardDeckType.Door, CardCategory.Curse, titleTr: "Lanet")
                };
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), commands,
                    commands, new DomainEventBus(), card => definitions[card.CardId], () => { });
                void Render(PlayerId viewer, PendingTreasureDrawState treasure = null, PendingOrcCurseState orc = null)
                {
                    var cards = viewer == a ? new[] { cost } : Array.Empty<VisibleCard>();
                    var projection = new ClientViewState(viewer, cards,
                        new Dictionary<PlayerId, int> { [a] = 1, [b] = 0, [c] = 0 }, Array.Empty<VisibleCard>());
                    var seats = new[] { a, b, c }.Select(id => new ClientSeatState(id, "Seat " + id.Value, false,
                        1, true, 3, 0, false, 0));
                    view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, a, 1, 0, 0,
                        pendingTreasureDraw: treasure, pendingOrcCurse: orc));
                }
                var pending = new PendingTreasureDrawState(a, 2, true, 73, top);
                Render(a, treasure: pending);
                Click(root, "cleric-pay-11");
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.ResolveTreasureDraw));
                Assert.That(commands.Last.Card, Is.EqualTo(cost.Id));
                Assert.That(commands.Last.Value, Is.EqualTo(73));
                view.Reset(); Render(b, treasure: pending);
                Assert.That(root.Q<Button>("cleric-pay-11"), Is.Null);
                Assert.That(root.Q<Button>("cleric-normal-treasure"), Is.Null);
                var orc = new PendingOrcCurseState(b, a, curse, default, 19, true);
                view.Reset(); Render(b, orc: orc);
                Assert.That(root.Q<Button>("orc-curse-pay"), Is.Null);
                view.Reset(); Render(a, orc: orc);
                Click(root, "orc-curse-pay");
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.ResolveOrcCurse));
                Assert.That(commands.Last.Value, Is.EqualTo(1));
                Assert.That(commands.Last.Seed, Is.EqualTo(19));
            }
            finally { UnityEngine.Object.Destroy(obj); UnityEngine.Object.Destroy(panel); }
            yield return null;
        }
    }
}
