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
    public sealed class Paket2CharacterUiTests
    {
        private sealed class Commands : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key == "seat_stats" ? "Sv. {0} · +{1}" : key;
        }

        private static void Submit(Button button)
        {
            Assert.That(button, Is.Not.Null);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button;
            button.SendEvent(evt);
        }

        [UnityTest]
        public IEnumerator RestrictedCardTextLiveGenderAndCheatHandTargetsAreVisible()
        {
            var obj = new GameObject("P2 character UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var viewer = new PlayerId(1);
                var cheat = new CardDefinition("cheat", "base_game", CardDeckType.Door, CardCategory.Special,
                    titleTr: "Hile!", specialHandlerId: "cheat_attach_to_item");
                var item = new CardDefinition("item", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Büyücü başlığı", slot: CardSlot.Head,
                    restrictions: new CardRestrictions(allowedClasses: new[] { "wizard" },
                        forbiddenRaces: new[] { "dwarf" }, requiredGender: "female"));
                var definitions = new Dictionary<string, CardDefinition> { [cheat.CardId] = cheat, [item.CardId] = item };
                var cards = new[] {
                    new VisibleCard(new CardInstanceId(11), cheat.CardId, viewer, CardZone.InHand, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(12), item.CardId, viewer, CardZone.InHand, CardDeckType.Treasure),
                    new VisibleCard(new CardInstanceId(13), item.CardId, viewer, CardZone.InBackpack, CardDeckType.Treasure)
                };
                var viewState = new ClientViewState(viewer, cards,
                    new Dictionary<PlayerId, int> { [viewer] = 2, [new PlayerId(2)] = 8, [new PlayerId(3)] = 8 },
                    new VisibleCard[0]);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), card => definitions[card.CardId], () => { });
                ClientMatchState State(int gender) => new ClientMatchState(viewState,
                    new[] {
                        new ClientSeatState(viewer, "Ben", false, gender, false, 1, 0, false, 0),
                        new ClientSeatState(new PlayerId(2), "İki", false, 1, false, 1, 0, false, 0),
                        new ClientSeatState(new PlayerId(3), "Üç", false, 2, false, 1, 0, false, 0)
                    }, TurnPhase.CharacterPreparation, null, 1, 0, 0);
                view.Render(State(1));
                var restrictions = root.Q("card-12").Query<Label>(className: "card-restrictions").ToList();
                Assert.That(restrictions.Single().text, Does.Contain("Yalnız sınıf: Büyücü"));
                Assert.That(restrictions.Single().text, Does.Contain("Kullanamaz: Cüce"));
                Assert.That(restrictions.Single().text, Does.Contain("Yalnız Kadın"));
                Assert.That(root.Q<Label>("gender-1").text, Does.Contain("Kadın"));
                view.Render(State(2));
                Assert.That(root.Q<Label>("gender-1").text, Does.Contain("Erkek"), "Gender changes must invalidate the render fingerprint.");

                Submit(root.Q("card-11").Q<Button>("table_attach_cheat"));
                Assert.That(root.Q<Button>("item-target-12"), Is.Not.Null, "The target picker must include hand equipment.");
                Submit(root.Q("item-target-modal").Q<Button>("inspect_close"));
                Assert.That(gateway.Last, Is.Null, "Cancelling the picker must not spend a card.");
                Submit(root.Q("card-11").Q<Button>("table_attach_cheat"));
                Submit(root.Q<Button>("item-target-12"));
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.AttachCheat));
                Assert.That(gateway.Last.Card, Is.EqualTo(new CardInstanceId(11)));
                Assert.That(gateway.Last.OtherCard, Is.EqualTo(new CardInstanceId(12)));
                Submit(root.Q<Button>("inspect-13"));
                Assert.That(root.Q("detail").Q<Button>("table_pickup"), Is.Null);
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LargerOwnSheetAndTwentyCardHandStayApartAtSupportedSizes()
        {
            var obj = new GameObject("P2 responsive sheet UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var viewer = new PlayerId(1);
                var definition = new CardDefinition("card", "base_game", CardDeckType.Treasure,
                    CardCategory.Equipment, titleTr: "Eşya");
                var cards = Enumerable.Range(1, 20).Select(index => new VisibleCard(new CardInstanceId(index),
                    definition.CardId, viewer, CardZone.InHand, CardDeckType.Treasure)).ToArray();
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), card => definition, () => { });
                foreach (var width in new[] { 1280, 1600, 1920 })
                foreach (var count in new[] { 3, 6 })
                {
                    root.style.width = width;
                    root.style.height = width * 9f / 16f;
                    yield return null;
                    var seats = Enumerable.Range(1, count).Select(id => new ClientSeatState(new PlayerId(id),
                        "Oyuncu " + id, false, id % 2 + 1, false, 1, 0, false, 0)).ToArray();
                    var handCounts = seats.ToDictionary(seat => seat.Id, seat => seat.Id == viewer ? 20 : 8);
                    var projection = new ClientViewState(viewer, cards, handCounts, new VisibleCard[0]);
                    view.Render(new ClientMatchState(projection, seats, TurnPhase.CharacterPreparation, null,
                        count, 0, 0));
                    yield return null;
                    yield return null;
                    var own = root.Q("seat-1");
                    var other = root.Q("seat-2");
                    Assert.That(own.worldBound.width, Is.GreaterThan(other.worldBound.width * 1.3f), $"{width}px/{count} seats");
                    Assert.That(root.Q("card-1").worldBound.xMin, Is.GreaterThanOrEqualTo(own.worldBound.xMax - 2f),
                        $"The hand must not cover the larger own sheet: {width}px/{count} seats");
                }
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator InventoryModalStacksAttachedEnhancerCheatAndHirelingWithHost()
        {
            var obj = new GameObject("Attached stack UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var viewer = new PlayerId(1);
                var hostDef = new CardDefinition("host_item", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Uzuv Düşmanı Motorlu Testere", bonus: new CardBonus(baseBonus: 3), slot: CardSlot.Hand2);
                var enhDef = new CardDefinition("enh_item", "base_game", CardDeckType.Treasure, CardCategory.ItemEnhancer,
                    titleTr: "Kıyametin...", enhancerData: new CardEnhancerData(itemBonusDelta: 2));
                var cheatDef = new CardDefinition("cheat_card", "base_game", CardDeckType.Door, CardCategory.Special,
                    titleTr: "Hile!", specialHandlerId: "cheat_attach_to_item");
                var hirelingDef = new CardDefinition("hireling_card", "base_game", CardDeckType.Door, CardCategory.Special,
                    titleTr: "Hamal", specialHandlerId: "hireling");
                var soloDef = new CardDefinition("solo_item", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Tek Eşya", bonus: new CardBonus(baseBonus: 1), slot: CardSlot.Footwear);
                var defs = new Dictionary<string, CardDefinition>
                {
                    [hostDef.CardId] = hostDef,
                    [enhDef.CardId] = enhDef,
                    [cheatDef.CardId] = cheatDef,
                    [hirelingDef.CardId] = hirelingDef,
                    [soloDef.CardId] = soloDef
                };
                var hostId = new CardInstanceId(101);
                var enhId = new CardInstanceId(102);
                var cheatId = new CardInstanceId(103);
                var hirelingId = new CardInstanceId(104);
                var soloId = new CardInstanceId(105);
                var cards = new[] {
                    new VisibleCard(hostId, hostDef.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure, cheated: true, hirelingCarried: true),
                    new VisibleCard(enhId, enhDef.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure, attachedToCardId: hostId),
                    new VisibleCard(cheatId, cheatDef.CardId, viewer, CardZone.Equipped, CardDeckType.Door, attachedToCardId: hostId),
                    new VisibleCard(hirelingId, hirelingDef.CardId, viewer, CardZone.Equipped, CardDeckType.Door, attachedToCardId: hostId),
                    new VisibleCard(soloId, soloDef.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure)
                };
                var viewState = new ClientViewState(viewer, cards,
                    new Dictionary<PlayerId, int> { [viewer] = 0, [new PlayerId(2)] = 0 }, new VisibleCard[0]);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), card => defs[card.CardId], () => { });
                view.Render(new ClientMatchState(viewState,
                    new[] {
                        new ClientSeatState(viewer, "Ben", false, 1, true, 1, 5, false, 0),
                        new ClientSeatState(new PlayerId(2), "Rakip", false, 2, true, 1, 0, false, 0)
                    }, TurnPhase.StartOfTurnPrep, viewer, 1, 0, 0));
                yield return null;

                Submit(root.Q<Button>("inventory-gear-1"));
                yield return null;

                var detail = root.Q("detail");
                var stack = detail.Q("attached-stack-101");
                Assert.That(stack, Is.Not.Null, "Host and attached cards must be grouped inside an attached-card-stack container.");
                Assert.That(stack.Q<Label>(className: "attached-stack-header").text, Does.Contain("Eşya Geliştirici"));
                Assert.That(stack.Q<Label>(className: "attached-stack-header").text, Does.Contain("Hile!"));
                Assert.That(stack.Q<Label>(className: "attached-stack-header").text, Does.Contain("Hamal"));
                Assert.That(stack.Q("card-101"), Is.Not.Null);
                string hostSlotText = stack.Q("card-101").Q<Label>(className: "card-footer-left").text;
                Assert.That(hostSlotText, Does.Contain("Çift El"));
                Assert.That(hostSlotText, Does.Not.Contain("Tek El"));
                Assert.That(stack.Q("card-102").ClassListContains("attached-child-card"), Is.True);
                Assert.That(stack.Q("card-103").ClassListContains("attached-child-card"), Is.True);
                Assert.That(stack.Q("card-104").ClassListContains("attached-child-card"), Is.True);
                Assert.That(stack.Q("card-105"), Is.Null, "Unattached card must stay outside the stack.");
                Assert.That(detail.Q("card-105"), Is.Not.Null, "Unattached card must still render in the inventory modal.");
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }
    }
}
