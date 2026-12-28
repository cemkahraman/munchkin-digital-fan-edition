using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Presentation.Artwork;
using Munchkin.Presentation.Tabletop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class TabletopUiOverhaulTests
    {
        [UnityTest]
        public IEnumerator PlaymatLoadsAndRealCardsKeepUnmodifiedArtFrameAndVerbatimCatalogText()
        {
            Assert.That(TableArt.PlaymatEnvironment, Is.Not.Null, "PlaymatEnvironment must produce a valid tabletop texture.");
            Assert.That(TableArt.PlaymatEnvironment.width, Is.GreaterThanOrEqualTo(512));

            foreach (CardSlot slot in new[] { CardSlot.Head, CardSlot.Armor, CardSlot.Footwear, CardSlot.Hand1, CardSlot.Hand2 })
            {
                Assert.That(TableArt.SlotSilhouetteTexture(slot), Is.Not.Null, $"Missing original slot symbol for {slot}");
            }

            Assert.That(TableArt.SeatTexture("playerBase"), Is.Not.Null);
            Assert.That(TableArt.SeatTexture("levelBase_New"), Is.Not.Null);
            Assert.That(TableArt.CombatTexture("DismissalBell_01"), Is.Not.Null);
            Assert.That(TableArt.CombatTexture("timerFuse"), Is.Not.Null);

            var catalog = new CardCatalogLoader(new CatalogFileProvider(Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            CardDefinition deliBalta = catalog.CardsById["db_unnatural_axe"];
            Assert.That(deliBalta, Is.Not.Null);

            var obj = new GameObject("Authentic card fidelity test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                var gateway = new StubGateway();
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => deliBalta, () => { });

                var handAxe = new VisibleCard(new CardInstanceId(701), deliBalta.CardId, viewer, CardZone.InHand, CardDeckType.Treasure);
                var proj = new ClientViewState(viewer, new[] { handAxe },
                    new Dictionary<PlayerId, int> { [viewer] = 1, [other] = 0 }, new VisibleCard[0]);
                var seats = new[]
                {
                    new ClientSeatState(viewer, "Sen", false, 1, true, 1, 0, false, 0),
                    new ClientSeatState(other, "Rakip", false, 2, true, 1, 0, false, 0)
                };

                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, viewer, 1, 0, 0));
                yield return null;

                var cardEl = root.Q("hand").Q("card-701");
                Assert.That(cardEl, Is.Not.Null);
                var face = cardEl.Q<Button>(className: "card-face");
                Assert.That(face, Is.Not.Null);
                Assert.That(face.resolvedStyle.backgroundImage.texture, Is.EqualTo(TableArt.CardFrame(deliBalta)),
                    "Card must use the exact authentic physical parchment frame.");

                var artImg = cardEl.Q(className: "card-art-wrap")?.Q<Image>();
                Assert.That(artImg, Is.Not.Null);
                Assert.That(artImg.image, Is.Not.Null);
                Assert.That(artImg.image.name, Is.EqualTo("Card_UnnaturalAxe"),
                    "Card must display the exact unmodified Card_UnnaturalAxe illustration.");

                string allText = string.Join(" | ", cardEl.Query<Label>().ToList().Select(l => l.text));
                Assert.That(allText, Does.Contain("+5 BONUS"));
                Assert.That(allText, Does.Contain("DELİ BALTA"));
                Assert.That(allText, Does.Contain(deliBalta.DescriptionTr));
                Assert.That(allText, Does.Contain("Yalnız sınıf: Savaşçı"));
                Assert.That(allText, Does.Contain("Tek El · Büyük"));
                Assert.That(allText, Does.Contain("800 Altın"));
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PhaseRibbonDeckStackDepthAndPassBellReflectLiveMatchState()
        {
            var obj = new GameObject("Playmat HUD test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                var gateway = new StubGateway();
                var fighter = new PlayerId(1);
                var viewer = new PlayerId(2);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    artAssetId: "Card_DroolingSlime", titleTr: "Salya Sümük", descriptionTr: "Elflere karşı +4.",
                    monsterData: new CardMonsterData(1, 1, 1, 0, false, null, null, false, default));

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => monsterDef, () => { });

                Assert.That(root.Q("table-surface").resolvedStyle.backgroundImage.texture, Is.EqualTo(TableArt.PlaymatEnvironment));

                var seats = new[]
                {
                    new ClientSeatState(fighter, "Savaşçı", false, 1, true, 2, 0, false, 0),
                    new ClientSeatState(viewer, "Sen", false, 2, true, 1, 0, false, 0)
                };
                var fullPiles = new[]
                {
                    new PublicPileState(CardDeckType.Door, 80, 0, null, 0),
                    new PublicPileState(CardDeckType.Treasure, 60, 0, null, 0)
                };
                var proj = new ClientViewState(viewer, new VisibleCard[0],
                    new Dictionary<PlayerId, int> { [fighter] = 2, [viewer] = 2 }, new VisibleCard[0]);

                // 1. StartOfTurnPrep -> phase-step-prep active & 5 stack slabs for 80-card Door deck
                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, viewer, 1, 0, 0, piles: fullPiles));
                yield return null;

                Assert.That(root.Q("phase-ribbon"), Is.Not.Null);
                Assert.That(root.Q("phase-step-prep").ClassListContains("phase-step-active"), Is.True);
                Assert.That(root.Q("phase-step-loot").ClassListContains("phase-step-active"), Is.False);
                Assert.That(root.Q("door-deck").Query(className: "deck-stack-slab").ToList().Count, Is.EqualTo(5));
                Assert.That(root.Q<Button>("kick_door"), Is.Not.Null, "Clickable door deck shortcut must still exist.");

                // 2. Empty deck -> 0 stack slabs & LookForTroubleOrLootTheRoom -> phase-step-loot active
                var emptyPiles = new[]
                {
                    new PublicPileState(CardDeckType.Door, 0, 2, null, 0),
                    new PublicPileState(CardDeckType.Treasure, 0, 0, null, 0)
                };
                view.Render(new ClientMatchState(proj, seats, TurnPhase.LookForTroubleOrLootTheRoom, viewer, 1, 0, 0, piles: emptyPiles));
                yield return null;

                Assert.That(root.Q("phase-step-loot").ClassListContains("phase-step-active"), Is.True);
                Assert.That(root.Q("door-deck").Query(className: "deck-stack-slab").ToList().Count, Is.EqualTo(0));

                // 3. Combat VictoryWindow -> non-fighter sees brass Pass Bell & clicking it sends RespondCombatVictory(0)
                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var combatProj = new ClientViewState(viewer, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 2, [viewer] = 2 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(combatProj, seats, TurnPhase.CombatSubflow, fighter, 1, 5000, 0,
                    combat: new CombatState(7, fighter, monsterCard.Id, CombatStage.VictoryWindow, 2, 1, true, 0, 0, 1, 1),
                    piles: fullPiles));
                yield return null;

                Assert.That(root.Q("phase-step-kick").ClassListContains("phase-step-active"), Is.True);
                var bellBtn = root.Q<Button>("pass-bell-btn");
                Assert.That(bellBtn, Is.Not.Null);
                Assert.That(root.Q("pass-bell-wrap").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = bellBtn;
                    bellBtn.SendEvent(submit);
                }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.RespondCombatVictory));
                Assert.That(gateway.Last.Value, Is.EqualTo(0));
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PaperDollSlotsRenderRealPhysicalCardsHandleTwoHandedCheatedBackpackAnd720pClearance()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            CardDefinition deliBalta = catalog.CardsById["db_unnatural_axe"];
            CardDefinition dwarf = catalog.CardsById["base_dwarf"];
            CardDefinition twoHanded = catalog.CardsById.Values.First(c =>
                c.Category == CardCategory.Equipment && c.Slot == CardSlot.Hand2);
            CardDefinition boots = catalog.CardsById.Values.First(c =>
                c.Category == CardCategory.Equipment && c.Slot == CardSlot.Footwear);

            var defs = new Dictionary<string, CardDefinition>
            {
                [deliBalta.CardId] = deliBalta,
                [dwarf.CardId] = dwarf,
                [twoHanded.CardId] = twoHanded,
                [boots.CardId] = boots
            };

            var obj = new GameObject("Paper-doll character sheet test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                root.style.width = 1280;
                root.style.height = 720;
                yield return null;

                var gateway = new StubGateway();
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                var third = new PlayerId(3);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), c => defs.TryGetValue(c.CardId, out var d) ? d : boots, () => { });

                var seats = new[]
                {
                    new ClientSeatState(viewer, "DemirSakal", false, 2, true, 7, 5, false, 0),
                    new ClientSeatState(other, "RakipA", false, 1, true, 4, 2, false, 0),
                    new ClientSeatState(third, "RakipB", false, 2, true, 3, 0, false, 0)
                };

                // 1. Empty slots render original silhouette symbols
                var emptyProj = new ClientViewState(viewer, new VisibleCard[0],
                    new Dictionary<PlayerId, int> { [viewer] = 0, [other] = 3, [third] = 4 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(emptyProj, seats, TurnPhase.StartOfTurnPrep, viewer, 1, 0, 0));
                yield return null;

                foreach (string slotKey in new[] { "head", "armor", "foot", "hand1", "hand2" })
                {
                    var slotEl = root.Q($"slot-{slotKey}-1");
                    Assert.That(slotEl, Is.Not.Null, $"Missing paper-doll slot-{slotKey}-1");
                    Assert.That(slotEl.ClassListContains("slot-empty"), Is.True);
                }
                Assert.That(root.Q<Label>("level-crest-val-1")?.text, Does.Contain("7"));
                Assert.That(root.Q<Label>("power-crest-val-1")?.text, Is.EqualTo("12"));

                // 2. Equip Deli Balta (Hand1, Big) + Dwarf Race + Boots in 90-degree Backpack -> 100% real physical cards
                var equippedCards = new[]
                {
                    new VisibleCard(new CardInstanceId(710), deliBalta.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure),
                    new VisibleCard(new CardInstanceId(711), dwarf.CardId, viewer, CardZone.Equipped, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(712), boots.CardId, viewer, CardZone.InBackpack, CardDeckType.Treasure)
                };
                var eqProj = new ClientViewState(viewer, equippedCards,
                    new Dictionary<PlayerId, int> { [viewer] = 0, [other] = 3, [third] = 4 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(eqProj, seats, TurnPhase.StartOfTurnPrep, viewer, 2, 0, 0));
                yield return null;

                var hand1Slot = root.Q("slot-hand1-1");
                Assert.That(hand1Slot.ClassListContains("slot-occupied"), Is.True);
                var axeInSheet = hand1Slot.Q("card-710");
                Assert.That(axeInSheet, Is.Not.Null, "Equipped Deli Balta must live directly inside slot-hand1-1.");
                Assert.That(axeInSheet.Q<Button>(className: "card-face").resolvedStyle.backgroundImage.texture,
                    Is.EqualTo(TableArt.CardFrame(deliBalta)), "Equipped card in Character Sheet must use real physical card frame.");
                Assert.That(axeInSheet.Q(className: "card-art-wrap")?.Q<Image>()?.image?.name, Is.EqualTo("Card_UnnaturalAxe"));
                string sheetAxeText = string.Join(" | ", axeInSheet.Query<Label>().ToList().Select(l => l.text));
                Assert.That(sheetAxeText, Does.Contain("+5 BONUS"));
                Assert.That(sheetAxeText, Does.Contain("DELİ BALTA"));
                Assert.That(sheetAxeText, Does.Contain(deliBalta.DescriptionTr));
                Assert.That(sheetAxeText, Does.Contain("Yalnız sınıf: Savaşçı"));
                Assert.That(sheetAxeText, Does.Contain("Tek El · Büyük"));
                Assert.That(sheetAxeText, Does.Contain("800 Altın"));

                var dwarfInSheet = root.Q("identity-1").Q("card-711");
                Assert.That(dwarfInSheet, Is.Not.Null);
                Assert.That(dwarfInSheet.Q<Button>(className: "card-face").resolvedStyle.backgroundImage.texture,
                    Is.EqualTo(TableArt.CardFrame(dwarf)), "Race card in Identity slot must be the real physical card.");
                Assert.That(root.Q<Label>("big-item-badge-1")?.text, Does.Contain("∞"));

                var bootsInBag = root.Q("bag-1").Q("card-712");
                Assert.That(bootsInBag, Is.Not.Null);
                Assert.That(bootsInBag.ClassListContains("backpack-sideways"), Is.True);
                Assert.That(bootsInBag.Q<Button>(className: "card-face").resolvedStyle.backgroundImage.texture,
                    Is.EqualTo(TableArt.CardFrame(boots)), "90-degree backpack card must be the real physical card.");

                // 3. Two-handed weapon links both hand slots unless Cheated, and 20-card hand stays clear at 1280x720
                var twoHandAnd20Fan = Enumerable.Range(1, 20)
                    .Select(i => new VisibleCard(new CardInstanceId(i), boots.CardId, viewer, CardZone.InHand, CardDeckType.Treasure))
                    .Append(new VisibleCard(new CardInstanceId(720), twoHanded.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure, cheated: false))
                    .ToArray();
                var twoHandProj = new ClientViewState(viewer, twoHandAnd20Fan,
                    new Dictionary<PlayerId, int> { [viewer] = 20, [other] = 3, [third] = 4 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(twoHandProj, seats, TurnPhase.StartOfTurnPrep, viewer, 3, 0, 0));
                yield return null;
                yield return null;

                Assert.That(root.Q("slot-hand1-1").ClassListContains("slot-occupied"), Is.True);
                Assert.That(root.Q("slot-hand2-1").ClassListContains("slot-two-handed-linked"), Is.True);

                var own = root.Q("seat-1");
                var opp = root.Q("seat-2");
                Assert.That(own.worldBound.width, Is.GreaterThan(opp.worldBound.width * 1.3f));
                Assert.That(root.Q("card-1").worldBound.xMin, Is.GreaterThanOrEqualTo(own.worldBound.xMax - 2f));

                // When cheated, Hand2 weapon must NOT lock slot-hand2-1
                var cheatedTwoHand = new[]
                {
                    new VisibleCard(new CardInstanceId(721), twoHanded.CardId, viewer, CardZone.Equipped, CardDeckType.Treasure, cheated: true)
                };
                var cheatedProj = new ClientViewState(viewer, cheatedTwoHand,
                    new Dictionary<PlayerId, int> { [viewer] = 0, [other] = 3, [third] = 4 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(cheatedProj, seats, TurnPhase.StartOfTurnPrep, viewer, 4, 0, 0));
                yield return null;
                Assert.That(root.Q("slot-hand2-1").ClassListContains("slot-two-handed-linked"), Is.False);
                Assert.That(root.Q("slot-hand2-1").ClassListContains("slot-empty"), Is.True);
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OpponentPodShowsSlotOccupancyPipsRealCardsAndLevel9DangerCrown()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            CardDefinition helmet = catalog.CardsById.Values.First(c =>
                c.Category == CardCategory.Equipment && c.Slot == CardSlot.Head);

            var obj = new GameObject("Opponent pod and Lv9 crown test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                var gateway = new StubGateway();
                var viewer = new PlayerId(1);
                var rival = new PlayerId(2);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => helmet, () => { });

                var rivalHelmet = new VisibleCard(new CardInstanceId(730), helmet.CardId, rival, CardZone.Equipped, CardDeckType.Treasure);
                var proj = new ClientViewState(viewer, new[] { rivalHelmet },
                    new Dictionary<PlayerId, int> { [viewer] = 2, [rival] = 4 }, new VisibleCard[0]);

                // 1. Level 4 opponent -> head pip filled, armor pip empty, no Lv.9 danger crown
                var normalSeats = new[]
                {
                    new ClientSeatState(viewer, "Sen", false, 1, true, 3, 0, false, 0),
                    new ClientSeatState(rival, "Geceİzi", false, 1, true, 4, 2, false, 0)
                };
                view.Render(new ClientMatchState(proj, normalSeats, TurnPhase.StartOfTurnPrep, viewer, 1, 0, 0));
                yield return null;

                var seat2 = root.Q("seat-2");
                Assert.That(seat2.ClassListContains("level-9-danger"), Is.False);
                Assert.That(seat2.Q("lv9-crown-2"), Is.Null);
                Assert.That(seat2.Q("opp-pip-head-2")?.ClassListContains("pip-filled"), Is.True);
                Assert.That(seat2.Q("opp-pip-armor-2")?.ClassListContains("pip-empty"), Is.True);
                Assert.That(seat2.Q("gear-2").Q("card-730").Q<Button>(className: "card-face").resolvedStyle.backgroundImage.texture,
                    Is.EqualTo(TableArt.CardFrame(helmet)), "Opponent visible gear card must also be the real physical card.");

                // 2. Level 9 opponent -> pulsing danger border + explicit Lv.9! crown banner
                var dangerSeats = new[]
                {
                    new ClientSeatState(viewer, "Sen", false, 1, true, 3, 0, false, 0),
                    new ClientSeatState(rival, "Geceİzi", false, 1, true, 9, 8, false, 0)
                };
                view.Render(new ClientMatchState(proj, dangerSeats, TurnPhase.StartOfTurnPrep, rival, 2, 0, 0));
                yield return null;

                seat2 = root.Q("seat-2");
                Assert.That(seat2.ClassListContains("level-9-danger"), Is.True);
                var crown = seat2.Q<Label>("lv9-crown-2");
                Assert.That(crown, Is.Not.Null);
                Assert.That(crown.text, Does.Contain("9"));
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CombatFuseBarScalesWithRemainingTimeAndShowsPassedPlayerPips()
        {
            var obj = new GameObject("Combat fuse bar test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                var gateway = new StubGateway();
                var fighter = new PlayerId(1);
                var passedRival = new PlayerId(2);
                var waitingViewer = new PlayerId(3);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    artAssetId: "Card_DroolingSlime", titleTr: "Salya Sümük", descriptionTr: "Elflere karşı +4.",
                    monsterData: new CardMonsterData(1, 1, 1, 0, false, null, null, false, default));

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => monsterDef, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var seats = new[]
                {
                    new ClientSeatState(fighter, "Savaşçı", false, 1, true, 3, 2, false, 0),
                    new ClientSeatState(passedRival, "PasGeçen", false, 2, true, 2, 0, false, 0),
                    new ClientSeatState(waitingViewer, "Bekleyen", false, 1, true, 2, 1, false, 0)
                };
                var proj = new ClientViewState(waitingViewer, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 1, [passedRival] = 2, [waitingViewer] = 3 }, new VisibleCard[0]);

                // Seat index 1 (passedRival) has bit 1 set -> mask = (1 << 1) = 2.
                // Authoritative VictoryWindow is 20,000 ms (PostCombatWindowArbiter.DefaultWindowMs):
                // 15,000 ms -> 0.75 scale & "15.0 sn"; 10,000 ms -> 0.50 scale & "10.0 sn".
                var combat = new CombatState(11, fighter, monsterCard.Id, CombatStage.VictoryWindow, 5, 1, true, 0, 0, 1, 1,
                    victoryPassedMask: 1 << 1);
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 15000, 0, combat: combat));
                yield return null;

                var fuseWrap = root.Q("combat-fuse-wrap");
                Assert.That(fuseWrap, Is.Not.Null);
                Assert.That(fuseWrap.style.display.value, Is.EqualTo(DisplayStyle.Flex));

                var fuseFill = root.Q("combat-fuse-fill");
                Assert.That(fuseFill, Is.Not.Null);
                Assert.That(fuseFill.style.scale.value.value.x, Is.EqualTo(0.75f).Within(0.05f));
                Assert.That(root.Q<Label>("combat-fuse-time")?.text, Does.Contain("15.0 sn"));

                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 10000, 0, combat: combat));
                yield return null;
                Assert.That(fuseFill.style.scale.value.value.x, Is.EqualTo(0.5f).Within(0.05f));
                Assert.That(root.Q<Label>("combat-fuse-time")?.text, Does.Contain("10.0 sn"));

                // EscapeWindow is 10,000 ms: 5,000 ms -> 0.50 scale & "5.0 sn"
                var escapeCombat = new CombatState(11, fighter, monsterCard.Id, CombatStage.EscapeWindow, 1, 5, false, 0, 5, 1, 1);
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 5000, combat: escapeCombat));
                yield return null;
                Assert.That(fuseFill.style.scale.value.value.x, Is.EqualTo(0.5f).Within(0.05f));
                Assert.That(root.Q<Label>("combat-fuse-time")?.text, Does.Contain("5.0 sn"));

                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 10000, 0, combat: combat));
                yield return null;
                Assert.That(root.Q("pass-pip-2")?.ClassListContains("pip-passed"), Is.True);
                Assert.That(root.Q("pass-pip-3")?.ClassListContains("pip-waiting"), Is.True);

                // When countdown reaches 0, fuse bar hides cleanly
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 0, combat: combat));
                yield return null;
                Assert.That(fuseWrap.style.display.value, Is.EqualTo(DisplayStyle.None));
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [Test]
        public void All36NaturalToServerFacePairsLandStrictlyUpward()
        {
            Assert.That(DiceCubeSymmetry.GroupRotations.Length, Is.EqualTo(24));

            for (int naturalTop = 1; naturalTop <= 6; naturalTop++)
            {
                Quaternion endRot = DiceCubeSymmetry.RotationBringingFaceUp(naturalTop);
                Assert.That(Vector3.Dot(endRot * DiceCubeSymmetry.GetFaceNormal(naturalTop), Vector3.up),
                    Is.GreaterThan(0.999f));

                for (int serverFace = 1; serverFace <= 6; serverFace++)
                {
                    Quaternion meshOffset = DiceCubeSymmetry.ResolveMeshOffset(naturalTop, serverFace);
                    Vector3 finalWorldNormal = (endRot * meshOffset) * DiceCubeSymmetry.GetFaceNormal(serverFace);
                    Assert.That(Vector3.Dot(finalWorldNormal, Vector3.up), Is.GreaterThan(0.999f),
                        $"Failed symmetry mapping naturalTop={naturalTop} -> serverFace={serverFace}");
                }
            }
        }

        [UnityTest]
        public IEnumerator Sculta3DDiceMeshLoadsCenteredAndDicePanelDisplaysTray()
        {
            var diePrefab = Resources.Load<GameObject>("Dice/MunchkinDie3D");
            Assert.That(diePrefab, Is.Not.Null, "Sculta 3D die OBJ must be imported at Resources/Dice/MunchkinDie3D.");
            var mf = diePrefab.GetComponentInChildren<MeshFilter>();
            Assert.That(mf, Is.Not.Null);
            Assert.That(mf.sharedMesh, Is.Not.Null);
            Assert.That(mf.sharedMesh.bounds.center.magnitude, Is.LessThan(0.02f), "Die mesh pivot must be centered.");
            int triCount = (int)mf.sharedMesh.GetIndexCount(0) / 3;
            Assert.That(triCount, Is.InRange(100, 4000), "Die mesh triangle count must stay within lightweight tabletop budget.");

            var obj = new GameObject("3D Dice tray UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var root = document.rootVisualElement;
                var gateway = new StubGateway();
                var fighter = new PlayerId(1);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    artAssetId: "Card_DroolingSlime", titleTr: "Salya Sümük", descriptionTr: "Elflere karşı +4.",
                    monsterData: new CardMonsterData(12, 2, 1, 0, false, null, null, false, default));

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => monsterDef, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var seats = new[] { new ClientSeatState(fighter, "Savaşçı", false, 1, true, 1, 0, false, 0) };
                var proj = new ClientViewState(fighter, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0 }, new VisibleCard[0]);

                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 8000,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.EscapeWindow, 1, 12, true, 0, 5, 1, 2)));
                yield return null;

                var dicePanel = root.Q("dice-panel");
                Assert.That(dicePanel, Is.Not.Null);
                Assert.That(dicePanel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(dicePanel.Q("dice-tray-3d"), Is.Not.Null, "Octagonal 3D dice tray frame must render inside dice-panel.");
                var iconBeforeTick = dicePanel.Q<Image>("dice-icon");
                Assert.That(iconBeforeTick, Is.Not.Null, "Legacy dice-icon contract must remain intact.");
                Assert.That(dicePanel.Q<Label>("dice-result")?.text, Does.Contain("5"));

                // 100ms wire countdown tick with unchanged roll must NOT rebuild DOM or detach dice-icon
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 7900,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.EscapeWindow, 1, 12, true, 0, 5, 1, 2)));
                yield return null;
                Assert.That(ReferenceEquals(dicePanel.Q<Image>("dice-icon"), iconBeforeTick), Is.True,
                    "UpdateDicePanel must preserve DOM across 100ms countdown ticks so active roll animation never snaps.");

                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    using var renderer = new DiceTray3DRenderer();
                    Assert.That(renderer.EnsureInitialized(), Is.True);
                    renderer.PrepareRoll(5, 12345u);
                    renderer.SampleAndRender(0.14f); // peak first bounce
                    var rig = GameObject.Find("MunchkinDiceTray3DRig");
                    Assert.That(rig, Is.Not.Null);
                    var cam = rig.GetComponentInChildren<Camera>();
                    var shadow = rig.transform.Find("DiceContactShadow")?.GetComponent<Renderer>();
                    var pivot = rig.transform.Find("DiceTrajectoryPivot");
                    Assert.That(shadow?.sharedMaterial?.mainTexture, Is.Not.Null,
                        "Contact shadow must use a soft radial alpha disc texture rather than an opaque square.");
                    Vector3 topViewport = cam.WorldToViewportPoint(pivot.position + Vector3.up * 0.55f);
                    Assert.That(topViewport.y, Is.LessThan(0.97f),
                        "Peak die bounce must stay inside the 3D dice tray camera frustum.");
                }

                view.Reset();
                Assert.That(dicePanel.style.display.value, Is.EqualTo(DisplayStyle.None));
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SixSeatAcceptanceLayout720pAnd1080pHaveZeroCollisionsVisibleMiniArtFoilOrderAndLegalBigPips()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            CardDefinition[] equipment = catalog.CardsById.Values.Where(c => c.Category == CardCategory.Equipment).ToArray();
            CardDefinition[] identities = catalog.CardsById.Values.Where(c => c.Category is CardCategory.Race or CardCategory.Class).ToArray();
            CardDefinition monsterDef = catalog.CardsById["base_lame_goblin"];
            CardDefinition oneShotDef = catalog.CardsById.Values.First(c => c.Category == CardCategory.OneShot);
            CardDefinition freeBigDef = new CardDefinition(
                "test_free_big", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                artAssetId: equipment[0].ArtAssetId, titleTr: "Özgür Dev Eşya", descriptionTr: "Büyük sınırına sayılmaz.",
                slot: CardSlot.Armor, isBig: true, countsTowardBigLimit: false);
            CardDefinition helmetDef = equipment.First(c => c.Slot == CardSlot.Head);

            CardDefinition ResolveDef(VisibleCard vc)
            {
                if (vc.CardId == freeBigDef.CardId) return freeBigDef;
                return catalog.CardsById.TryGetValue(vc.CardId, out var found) ? found : equipment[0];
            }

            var obj = new GameObject("Six-seat 720p/1080p layout & rules fidelity test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;

                var docRoot = document.rootVisualElement;
                var root = new VisualElement { name = "test-viewport" };
                root.style.position = Position.Absolute;
                root.style.left = 0;
                root.style.top = 0;
                root.style.width = 1920;
                root.style.height = 1080;
                docRoot.Add(root);
                var gateway = new StubGateway();
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), ResolveDef, () => { });

                var seats = Enumerable.Range(1, 6)
                    .Select(i => new ClientSeatState(new PlayerId(i), $"Oyuncu{i}", false, (i % 2) + 1, true, i == 2 ? 9 : 4, 3, false, 0))
                    .ToArray();

                var cards = new List<VisibleCard>();
                int cid = 2000;
                foreach (var seat in seats)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        cards.Add(new VisibleCard(new CardInstanceId(cid++), identities[(seat.Id.Value + k) % identities.Length].CardId,
                            seat.Id, CardZone.Equipped, CardDeckType.Door));
                        // Seat 1 gets freeBigDef (IsBig=true, CountsTowardBigLimit=false); Seat 2 gets only Cheated helmet!
                        string eqId = (seat.Id.Value == 1 && k == 0) ? freeBigDef.CardId
                            : (seat.Id.Value == 2) ? helmetDef.CardId
                            : equipment[(seat.Id.Value * 3 + k) % equipment.Length].CardId;
                        bool cheated = seat.Id.Value == 2;
                        cards.Add(new VisibleCard(new CardInstanceId(cid++), eqId,
                            seat.Id, CardZone.Equipped, CardDeckType.Treasure, cheated: cheated));
                        cards.Add(new VisibleCard(new CardInstanceId(cid++), equipment[(seat.Id.Value * 5 + k + 2) % equipment.Length].CardId,
                            seat.Id, CardZone.InBackpack, CardDeckType.Treasure));
                    }
                }
                for (int h = 0; h < 8; h++)
                {
                    var def = equipment[h % equipment.Length];
                    cards.Add(new VisibleCard(new CardInstanceId(cid++), def.CardId, new PlayerId(1), CardZone.InHand, def.DeckType));
                }

                var combatMonster = new VisibleCard(new CardInstanceId(cid++), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var playerBonus = new VisibleCard(new CardInstanceId(cid++), oneShotDef.CardId, new PlayerId(2), CardZone.InCombat, oneShotDef.DeckType);
                var monsterBonus = new VisibleCard(new CardInstanceId(cid++), oneShotDef.CardId, null, CardZone.InCombat, oneShotDef.DeckType);
                var topDoorDiscard = new VisibleCard(new CardInstanceId(cid++), identities[0].CardId, null, CardZone.InDiscard, CardDeckType.Door);
                var topTrDiscard = new VisibleCard(new CardInstanceId(cid++), equipment[0].CardId, null, CardZone.InDiscard, CardDeckType.Treasure);
                cards.AddRange(new[] { combatMonster, playerBonus, monsterBonus, topDoorDiscard, topTrDiscard });

                var handCounts = seats.ToDictionary(s => s.Id, _ => 8);
                var doorCounts = seats.ToDictionary(s => s.Id, _ => 4);
                var trCounts = seats.ToDictionary(s => s.Id, _ => 4);
                var piles = new[]
                {
                    new PublicPileState(CardDeckType.Door, 71, 1, topDoorDiscard, 0),
                    new PublicPileState(CardDeckType.Treasure, 49, 1, topTrDiscard, 0)
                };

                // Viewer = Seat 1 (non-fighter) during EscapeWindow so Arena + Fuse + 3D Dice + Notice + Pass Bell are all active!
                var proj = new ClientViewState(new PlayerId(1), cards, handCounts, new VisibleCard[0], doorCounts, trCounts);
                var combat = new CombatState(3, new PlayerId(2), combatMonster.Id, CombatStage.EscapeWindow, 7, 10, false, 0, 5, 1, 1);
                var state = new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, new PlayerId(2), 4, 0, 6500, 0, combat, piles,
                    notice: "Kaçış müdahale penceresi açık!");

                foreach ((int w, int h) in new[] { (1920, 1080), (1280, 720) })
                {
                    root.style.width = w;
                    root.style.height = h;
                    yield return null;
                    view.Render(state);
                    yield return null;
                    yield return null;

                    string resTag = $"{w}x{h}";

                    // 1. Top bar & total vertical stack stay within screen bounds
                    var tableEl = root.Q(className: "table");
                    var tableHead = root.Q(className: "table-head");
                    var settingsBtn = root.Q("table-settings");
                    var handZone = root.Q(className: "hand-zone");
                    Assert.That(handZone.worldBound.yMax, Is.LessThanOrEqualTo(tableEl.worldBound.yMax + 1.5f),
                        $"Vertical layout overflows screen height at {resTag}");
                    Assert.That(settingsBtn.worldBound.xMax, Is.LessThanOrEqualTo(tableHead.worldBound.xMax + 1.5f),
                        $"Phase ribbon overflows table-head at {resTag}");

                    // 2. NetworkSessionProbe.TabletopAcceptance contract: 3 inventory-groups, 9 table-cards, exact angular coordinates
                    Rect board = root.Q("seats").worldBound;
                    var seatEls = root.Q("seats").Query(className: "seat").ToList();
                    Assert.That(seatEls.Count, Is.EqualTo(6));
                    for (int offset = 0; offset < 6; offset++)
                    {
                        var seatEl = root.Q("seat-" + (offset + 1));
                        Assert.That(seatEl.Query(className: "inventory-group").ToList().Count, Is.EqualTo(3),
                            $"Seat {seatEl.name} must expose 3 inventory-group sections at {resTag}");
                        Assert.That(seatEl.Q("rack-" + (offset + 1)).Query(className: "table-card").ToList().Count, Is.EqualTo(9),
                            $"Seat {seatEl.name} must retain all 9 public table-card elements at {resTag}");

                        double angle = 2 * System.Math.PI * offset / 6.0;
                        float expectedX = offset == 0 ? 0.1375f : (float)(0.5 - 0.38 * System.Math.Sin(angle));
                        float expectedY = offset == 0 ? 1.04f : (float)(0.44 + 0.33 * System.Math.Cos(angle));
                        Vector2 center = seatEl.worldBound.center;
                        Assert.That(center.x, Is.EqualTo(board.x + board.width * expectedX).Within(1.2f),
                            $"Seat {seatEl.name} X anchor mismatch at {resTag}");
                        Assert.That(center.y, Is.EqualTo(board.y + board.height * expectedY).Within(1.2f),
                            $"Seat {seatEl.name} Y anchor mismatch at {resTag}");
                    }

                    // 3. Zero seat-vs-seat, seat-vs-pile, combat-vs-pile, and combat-info-vs-encounter overlaps
                    var doorPair = root.Q("door-pair");
                    var treasurePair = root.Q("treasure-pair");
                    var encounter = root.Q(className: "encounter");
                    var dicePanel = root.Q("dice-panel");
                    var combatNotice = root.Q("combat-notice");

                    foreach (var sA in seatEls)
                    {
                        foreach (var sB in seatEls)
                        {
                            if (sA == sB) continue;
                            Assert.That(sA.worldBound.Overlaps(sB.worldBound), Is.False,
                                $"Seats {sA.name} and {sB.name} overlap at {resTag}: {sA.worldBound} vs {sB.worldBound}");
                        }
                        Assert.That(sA.worldBound.Overlaps(doorPair.worldBound), Is.False,
                            $"Seat {sA.name} overlaps door-pair at {resTag}: {sA.worldBound} vs {doorPair.worldBound}");
                        Assert.That(sA.worldBound.Overlaps(treasurePair.worldBound), Is.False,
                            $"Seat {sA.name} overlaps treasure-pair at {resTag}: {sA.worldBound} vs {treasurePair.worldBound}");
                        Assert.That(sA.worldBound.Overlaps(encounter.worldBound), Is.False,
                            $"Seat {sA.name} overlaps combat encounter at {resTag}: {sA.worldBound} vs {encounter.worldBound}");
                    }

                    Assert.That(encounter.worldBound.Overlaps(doorPair.worldBound), Is.False,
                        $"Combat encounter overlaps door-pair at {resTag}: {encounter.worldBound} vs {doorPair.worldBound}");
                    Assert.That(encounter.worldBound.Overlaps(treasurePair.worldBound), Is.False,
                        $"Combat encounter overlaps treasure-pair at {resTag}: {encounter.worldBound} vs {treasurePair.worldBound}");
                    Assert.That(dicePanel.worldBound.yMax, Is.LessThanOrEqualTo(encounter.worldBound.yMin + 1.5f),
                        $"3D dice panel overlaps combat encounter cards at {resTag}: dice={dicePanel.worldBound}, enc={encounter.worldBound}");
                    Assert.That(combatNotice.worldBound.yMax, Is.LessThanOrEqualTo(encounter.worldBound.yMin + 1.5f),
                        $"Combat notice overlaps combat encounter cards at {resTag}: notice={combatNotice.worldBound}, enc={encounter.worldBound}");

                    // 4. Hover card must not cover Pass Bell
                    var firstHandCard = root.Q("hand").Query(className: "fan-card").First();
                    using (var enter = PointerEnterEvent.GetPooled())
                    {
                        enter.target = firstHandCard;
                        firstHandCard.SendEvent(enter);
                    }
                    yield return null;

                    var hoverCard = root.Q("hover-card");
                    var passBell = root.Q("pass-bell-wrap");
                    Assert.That(hoverCard.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(passBell.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(passBell.worldBound.Overlaps(hoverCard.worldBound), Is.False,
                        $"Pass bell overlaps hover preview at {resTag}: bell={passBell.worldBound}, hover={hoverCard.worldBound}");
                    Assert.That(passBell.worldBound.Overlaps(treasurePair.worldBound), Is.False,
                        $"Pass bell overlaps treasure-pair at {resTag}");

                    using (var leave = PointerLeaveEvent.GetPooled())
                    {
                        leave.target = firstHandCard;
                        firstHandCard.SendEvent(leave);
                    }

                    // 5. Mini-cards inside Viewer Paper-Doll and Opponent Rack use scaled fonts & show visible real artwork
                    var viewerMini = root.Q("gear-1").Q(className: "sheet-mini-card");
                    Assert.That(viewerMini, Is.Not.Null);
                    var viewerMiniTitle = viewerMini.Q<Label>(className: "card-title");
                    var viewerMiniArt = viewerMini.Q(className: "card-art-wrap");
                    Assert.That(viewerMiniTitle.resolvedStyle.fontSize, Is.LessThanOrEqualTo(7f),
                        $"Viewer mini-card title font must scale down (not inline 10px) at {resTag}");
                    Assert.That(viewerMiniArt.worldBound.height, Is.GreaterThanOrEqualTo(11f),
                        $"Viewer mini-card illustration must have visible height at {resTag}");
                    Assert.That(viewerMini.worldBound.yMax, Is.LessThanOrEqualTo(root.Q("seat-1").worldBound.yMax + 1.5f),
                        $"Viewer mini-card clipped outside viewer-seat at {resTag}");

                    var oppMini = root.Q("gear-2").Q(className: "sheet-mini-card");
                    Assert.That(oppMini, Is.Not.Null);
                    Assert.That(oppMini.Q(className: "card-art-wrap").worldBound.height, Is.GreaterThanOrEqualTo(9f),
                        $"Opponent mini-card illustration must have visible height at {resTag}");
                }

                // 6. Foil sheen renders ABOVE opaque card-face in sibling order
                var fanVisual = root.Q("hand").Q(className: "fan-card-visual");
                var faceEl = fanVisual.Q(className: "card-face");
                var sheenEl = fanVisual.Q(className: "card-foil-sheen");
                Assert.That(sheenEl, Is.Not.Null);
                Assert.That(fanVisual.IndexOf(sheenEl), Is.GreaterThan(fanVisual.IndexOf(faceEl)),
                    "card-foil-sheen must sit after card-face in sibling order so the opaque frame does not hide it.");

                // 7. Big item badge respects CountsTowardBigLimit=false, and opponent pips ignore Cheated items
                // Make seat 1 non-Dwarf to verify CountsTowardBigLimit=false gives 0/1
                var nonDwarfCards = cards.Where(c => !(c.OwnerId == new PlayerId(1) && ResolveDef(c).SpecialHandlerId == "race_dwarf")).ToArray();
                var nonDwarfProj = new ClientViewState(new PlayerId(1), nonDwarfCards, handCounts, new VisibleCard[0], doorCounts, trCounts);
                view.Render(new ClientMatchState(nonDwarfProj, seats, TurnPhase.StartOfTurnPrep, new PlayerId(1), 5, 0, 0, piles: piles));
                yield return null;

                // Seat 1 has freeBigDef (CountsTowardBigLimit=false) plus 2 random equipment items; compute expected authoritative big count
                int expectedBig = nonDwarfCards
                    .Where(c => c.OwnerId == new PlayerId(1) && c.Zone == CardZone.Equipped && !c.Cheated && !c.HirelingCarried)
                    .Select(ResolveDef)
                    .Count(d => d.IsBig && d.CountsTowardBigLimit);
                Assert.That(root.Q<Label>("big-item-badge-1")?.text, Is.EqualTo($"Büyük: {expectedBig}/1"));

                // Seat 2 only has Cheated helmet equipped -> head pip must remain pip-empty
                Assert.That(root.Q("opp-pip-head-2")?.ClassListContains("pip-empty"), Is.True,
                    "Cheated equipment must not mark opponent slot pip as filled.");
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        private sealed class StubGateway : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key switch
            {
                "seat_stats" => "Sv. {0} · +{1}",
                "dice_roll_success" => "Kaçış Zarı: {0}{1} = {2} (5+ Başarılı!)",
                "dice_roll_fail" => "Kaçış Zarı: {0}{1} = {2} (5+ Gerekli)",
                _ => key
            };
        }
    }
}
