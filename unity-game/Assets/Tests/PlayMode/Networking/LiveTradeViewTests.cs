using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Tabletop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class LiveTradeViewTests
    {
        private sealed class Commands : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key;
        }
        private static void Submit(Button button)
        {
            Assert.That(button, Is.Not.Null);
            using var evt = NavigationSubmitEvent.GetPooled(); evt.target = button; button.SendEvent(evt);
        }

        [UnityTest]
        public IEnumerator IncomingNegotiationOpensBothSidedScreenAndOnlyOwnAvailableCardsCanBeSelected()
        {
            var obj = new GameObject("Live trade UI test"); var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>(); document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement; var commands = new Commands();
                var a = new PlayerId(1); var b = new PlayerId(2); var c = new PlayerId(3);
                var cls = new CardDefinition("trade-class", "base_game", CardDeckType.Door, CardCategory.Class,
                    titleTr: "Sınıf", descriptionTr: "Sınıf kartı", specialHandlerId: "class_warrior");
                var curse = new CardDefinition("trade-curse", "base_game", CardDeckType.Door, CardCategory.Curse,
                    titleTr: "Lanet", descriptionTr: "Lanet kartı");
                var race = new CardDefinition("trade-race", "base_game", CardDeckType.Door, CardCategory.Race,
                    titleTr: "Irk", descriptionTr: "Irk kartı", specialHandlerId: "race_elf");
                var gear = new CardDefinition("trade-gear", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Eşya", descriptionTr: "Eşya kartı");
                var definitions = new[] { cls, curse, race, gear }.ToDictionary(d => d.CardId);
                var ownClass = new VisibleCard(new CardInstanceId(1), cls.CardId, a, CardZone.InHand, CardDeckType.Door);
                var ownCurse = new VisibleCard(new CardInstanceId(2), curse.CardId, a, CardZone.InHand, CardDeckType.Door);
                var equippedRace = new VisibleCard(new CardInstanceId(3), race.CardId, a, CardZone.Equipped, CardDeckType.Door);
                var ownGear = new VisibleCard(new CardInstanceId(4), gear.CardId, a, CardZone.InBackpack, CardDeckType.Treasure);
                var remoteOffered = new VisibleCard(new CardInstanceId(9), gear.CardId, c, CardZone.InHand, CardDeckType.Treasure);
                var seats = new[] {
                    new ClientSeatState(a,"A",false,1,true,1,0,false,0),
                    new ClientSeatState(b,"B",false,2,true,1,0,false,0),
                    new ClientSeatState(c,"C",false,2,true,1,0,false,0)
                };
                var projection = new ClientViewState(a, new[] { ownClass, ownCurse, equippedRace, ownGear },
                    new Dictionary<PlayerId, int> { [a] = 2, [b] = 8, [c] = 8 }, Array.Empty<VisibleCard>());
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), commands,
                    commands, new DomainEventBus(), card => definitions[card.CardId], () => { });
                var session = new TradeSessionState(10, 2, a, c, Array.Empty<VisibleCard>(), new[] { remoteOffered }, false, false);
                view.Render(new ClientMatchState(projection, seats, TurnPhase.StartOfTurnPrep, a, 1, 0, 0, tradeSession: session));
                var overlay = root.Q("live-trade-overlay");
                Assert.That(overlay.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(overlay.Q<Toggle>("trade-pick-1"), Is.Not.Null, "Class cards in hand are tradeable.");
                Assert.That(overlay.Q<Toggle>("trade-pick-2"), Is.Not.Null, "Curses in hand are tradeable.");
                Assert.That(overlay.Q<Toggle>("trade-pick-3"), Is.Null, "Equipped identity is not tradeable.");
                Assert.That(overlay.Q<Toggle>("trade-pick-4"), Is.Not.Null);
                Assert.That(overlay.Q("trade-card-9"), Is.Not.Null, "Only offered remote hand cards are shown.");
                Assert.That(overlay.Q<Toggle>("trade-pick-9"), Is.Null);

                overlay.Q<Toggle>("trade-pick-1").value = true;
                overlay = root.Q("live-trade-overlay");
                Assert.That(overlay.Q<Button>("trade-confirm").enabledSelf, Is.False, "Draft is not the agreed revision.");
                Submit(overlay.Q<Button>("trade-update-offer"));
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.UpdateTradeOffer));
                Assert.That(commands.Last.Value, Is.EqualTo(2));
                Assert.That(commands.Last.Cards.Select(selection => selection.Card), Is.EquivalentTo(new[] { ownClass.Id }));

                session = new TradeSessionState(10, 3, a, c, new[] { ownClass }, new[] { remoteOffered }, false, false);
                view.Render(new ClientMatchState(projection, seats, TurnPhase.StartOfTurnPrep, a, 1, 0, 0, tradeSession: session));
                Submit(root.Q("live-trade-overlay").Q<Button>("trade-confirm"));
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.ConfirmTrade));
                Assert.That(commands.Last.Value, Is.EqualTo(3));
                view.Reset();
                Assert.That(root.Q("live-trade-overlay"), Is.Null, "Leaving the table must remove private negotiation state.");
            }
            finally { UnityEngine.Object.Destroy(obj); UnityEngine.Object.Destroy(panel); }
            yield return null;
        }
    }
}
