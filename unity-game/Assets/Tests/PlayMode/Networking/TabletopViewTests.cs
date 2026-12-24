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
    public sealed class TabletopViewTests
    {
        [Test]
        public void EveryCatalogFaceUsesItsPrimaryUnmodifiedIllustrationAndTurkishText()
        {
            var catalog = new CardCatalogLoader(new CatalogFileProvider(Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            var illustrations = Resources.Load<CardIllustrations>("CardIllustrations");
            Assert.That(catalog.CardsById.Count, Is.EqualTo(249));
            foreach (CardDefinition card in catalog.CardsById.Values)
            {
                Assert.That(illustrations.Find(card.ArtAssetId), Is.Not.Null, card.CardId);
                Assert.That(illustrations.Find(card.ArtAssetId).name, Is.EqualTo(card.ArtAssetId));
                Assert.That(card.TitleTr, Is.Not.Empty, card.CardId);
                Assert.That(card.DescriptionTr, Is.Not.Empty, card.CardId);
            }
        }

        [UnityTest]
        public IEnumerator CombatButtonsCarryEncounterIntentAndFanFocusShowsFullText()
        {
            var obj = new GameObject("Combat panel test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                var definition = new CardDefinition("base_lame_goblin", "base_game", CardDeckType.Door, CardCategory.Monster,
                    artAssetId: "Card_LameGoblin", titleTr: "Topal Goblin", descriptionTr: "Kaçışa +1 verir. Yakalanma bir seviyeye mal olur.");
                var identity = new CardDefinition("base_half_breed", "base_game", CardDeckType.Door, CardCategory.Special,
                    specialHandlerId: "half_breed", titleTr: "Yarım Kan", descriptionTr: "Kimlik kartı");
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), card => card.Id.Value == 88 ? definition : identity, () => { });
                var cards = new[] { new VisibleCard(new CardInstanceId(88), definition.CardId, viewer, CardZone.InHand, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(89), identity.CardId, viewer, CardZone.Equipped, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(90), identity.CardId, viewer, CardZone.InHand, CardDeckType.Door) };
                var projection = new ClientViewState(viewer, cards, new Dictionary<PlayerId, int> { [viewer] = 2, [other] = 8 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(viewer, "Local", false, 1, true, 1, 0, false, 0),
                    new ClientSeatState(other, "Other", false, 2, true, 1, 0, false, 0) };
                view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, viewer, 1, 0, 0,
                    combat: new CombatState(42, viewer, new CardInstanceId(99), CombatStage.Decision, 1, 1, true, 1, 0, 1, 1)));
                var button = root.Q<Button>("combat_victory");
                Assert.That(button.enabledInHierarchy, Is.True);
                Assert.That(root.Q<Button>("combat_escape").enabledInHierarchy, Is.False);
                using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.ClaimCombatVictory));
                Assert.That(gateway.Last.Value, Is.EqualTo(42));
                Assert.That(root.Q("identity-1").Q("card-89"), Is.Not.Null);
                var row = root.Q("hand").Q("card-88");
                using (var hover = PointerEnterEvent.GetPooled()) { hover.target = row; row.SendEvent(hover); }
                Assert.That(row.ClassListContains("raised"), Is.True);
                Assert.That(root.Q("hover-card").Query<Label>().ToList().Any(label => label.text == definition.DescriptionTr), Is.True);
                view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, other, 1, 0, 0,
                    combat: new CombatState(42, other, new CardInstanceId(99), CombatStage.Decision, 1, 1, true, 1, 0, 1, 1)));
                Assert.That(root.Q<Button>("combat_victory"), Is.Null);
                view.Render(new ClientMatchState(projection, seats, TurnPhase.StartOfTurnPrep, viewer, 2, 0, 0));
                var playIdentity = root.Q("hand").Q("card-90").Q<Button>("table_identity");
                Assert.That(playIdentity, Is.Not.Null);
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PreparationLetsEverySeatBuildAndShowsReadyChangesWithoutOpeningADoor()
        {
            var obj = new GameObject("Preparation panel test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var commands = new Commands();
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                var def = new CardDefinition("prep-race", "base_game", CardDeckType.Door, CardCategory.Race,
                    titleTr: "Elf", specialHandlerId: "race_elf");
                var card = new VisibleCard(new CardInstanceId(91), def.CardId, viewer, CardZone.InHand, CardDeckType.Door);
                var projection = new ClientViewState(viewer, new[] { card },
                    new Dictionary<PlayerId, int> { [viewer] = 1, [other] = 8 }, new VisibleCard[0]);
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"),
                    commands, commands, new DomainEventBus(), c => def, () => { });
                void Render(bool ready)
                {
                    var seats = new[] {
                        new ClientSeatState(viewer, "Ben", false, 1, ready, 1, 0, false, 0),
                        new ClientSeatState(other, "Diğer", false, 2, false, 1, 0, false, 0)
                    };
                    view.Render(new ClientMatchState(projection, seats, TurnPhase.CharacterPreparation, null, 1, 0, 0));
                }
                Render(false);
                Assert.That(root.Q("hand").Q<Button>("table_identity"), Is.Not.Null);
                Assert.That(root.Q<Button>("kick_door"), Is.Null);
                Assert.That(root.Q<Button>("end_turn"), Is.Null);
                Assert.That(root.Q<Label>("preparation-seat-2"), Is.Not.Null);
                Assert.That(root.Q("turn-stone").style.display.value, Is.EqualTo(DisplayStyle.None));
                var button = root.Q<Button>("preparation-ready");
                Assert.That(button, Is.Not.Null);
                using (var evt = NavigationSubmitEvent.GetPooled())
                {
                    evt.target = button; button.SendEvent(evt);
                }
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.SetReady));
                Assert.That(commands.Last.Value, Is.EqualTo(1));
                Render(true);
                button = root.Q<Button>("preparation-ready");
                using (var evt = NavigationSubmitEvent.GetPooled())
                {
                    evt.target = button; button.SendEvent(evt);
                }
                Assert.That(commands.Last.Value, Is.EqualTo(0), "Readiness changes must invalidate the render fingerprint.");
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        private sealed class Commands : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key switch
            {
                "monster_level_badge" => "Seviye {0}",
                "combat_buff_fmt" => "+{0}",
                "dice_roll_success" => "Kaçış Zarı: {0}{1} = {2} (5+ Başarılı!)",
                "dice_roll_fail" => "Kaçış Zarı: {0}{1} = {2} (5+ Gerekli — Yakalandın!)",
                "garage_sale_picks_label" => "Iskartadan seç (≤ {0} Altın):",
                "garage_sale_confirm" => "Onayla ({0}/2)",
                "gual_discard_choice_title" => "{0} — Seçim",
                "gual_choice_two" => "+2 Seviye al ({0} kart at)",
                "cleric_resurrect_title" => "Keşiş Diriliş — Iskartadan: {0}",
                "combat_play_mommy" => "Ana Yüreği (+{0})",
                "combat_play_mate" => "Eküri (Kopya +{0})",
                "combat_debuff_fmt" => "{0}",
                _ => key
            };
        }

        [UnityTest]
        public IEnumerator ActiveSeatGetsRealActionsAndCombatDoesNotCompleteItself()
        {
            var obj = new GameObject("Table panel test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"),
                    gateway, gateway, new DomainEventBus(), c => null, () => { });
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                var cards = new[] { new VisibleCard(new CardInstanceId(88), "local", viewer,
                    CardZone.InHand, CardDeckType.Door) };
                var projection = new ClientViewState(viewer, cards,
                    new Dictionary<PlayerId,int> { [viewer] = 1, [other] = 3 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(viewer,"Local",false,1,true,1,0,false,0),
                    new ClientSeatState(other,"Guest",false,2,true,1,0,false,0) };
                var piles = new[]
                {
                    new PublicPileState(CardDeckType.Door, 50, 0, null, 0),
                    new PublicPileState(CardDeckType.Treasure, 50, 0, null, 0)
                };
                void Render(TurnPhase phase, PlayerId active) =>
                    view.Render(new ClientMatchState(projection, seats, phase, active, 1, 0, 0, piles: piles));
                Render(TurnPhase.StartOfTurnPrep, other);
                Assert.That(root.Q<Button>("kick_door"), Is.Null);
                Assert.That(root.Q("hand").Q("card-88"), Is.Not.Null);
                Render(TurnPhase.StartOfTurnPrep, viewer);
                var kick = root.Q<Button>("kick_door");
                using (var evt = NavigationSubmitEvent.GetPooled())
                {
                    evt.target = kick;
                    kick.SendEvent(evt);
                }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.KickDoor));
                Render(TurnPhase.CombatSubflow, viewer);
                Assert.That(root.Q("turn-actions").childCount, Is.Zero);
                Assert.That(root.Q<Label>("phase").text, Does.Contain("phase_combatsubflow"));
                view.Reset();
                Assert.That(root.Q("hand").Q("card-88"), Is.Null);
            }
            finally
            {
                Object.Destroy(obj);
                Object.Destroy(panel);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AuthenticCardFramesCombatModifiersAndAvatarsRenderCleanly()
        {
            var obj = new GameObject("Visual combat panel test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var viewer = new PlayerId(1);
                var other = new PlayerId(2);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    artAssetId: "Card_DroolingSlime", titleTr: "Salya Sümük",
                    descriptionTr: "Elflere karşı +4.",
                    monsterData: new CardMonsterData(1, 1, 1, 0, false, null, null, false, default));
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), card => monsterDef, () => { });
                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var handCard = new VisibleCard(new CardInstanceId(88), monsterDef.CardId, viewer, CardZone.InHand, CardDeckType.Door);
                var projection = new ClientViewState(viewer, new[] { monsterCard, handCard },
                    new Dictionary<PlayerId, int> { [viewer] = 1, [other] = 0 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(viewer, "ElfOyuncu", false, 1, true, 1, 3, false, 0),
                    new ClientSeatState(other, "Rakip", false, 2, true, 1, 0, false, 0) };
                view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, viewer, 1, 0, 0,
                    combat: new CombatState(7, viewer, monsterCard.Id, CombatStage.Decision, 4, 5, false, 1, 0, 1, 1)));

                Assert.That(root.Q<Label>("combat-player-power").text, Is.EqualTo("4"));
                Assert.That(root.Q<Label>("combat-monster-power").text, Is.EqualTo("5"));
                Assert.That(root.Q<Label>("combat-monster-level").text, Does.Contain("1"));
                Assert.That(root.Q<Label>("combat-monster-mod").text, Is.EqualTo("+4"));
                Assert.That(root.Q<Label>("combat-player-mod").text, Is.EqualTo("+3"));
                Assert.That(TableArt.AvatarTexture(0), Is.Not.Null);
                Assert.That(TableArt.CardBackTexture(CardDeckType.Door), Is.Not.Null);
                Assert.That(TableArt.CardBackTexture(CardDeckType.Treasure), Is.Not.Null);
                var face = root.Q("hand").Q("card-88").Q<Button>(className: "card-face");
                Assert.That(face.resolvedStyle.backgroundImage.texture, Is.Not.Null);
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SettingsModalOpensAndClosesFromTabletopHeader()
        {
            var obj = new GameObject("Settings modal test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => null, () => { });

                var settingsBtn = root.Q<Button>("table-settings");
                Assert.That(settingsBtn, Is.Not.Null);
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = settingsBtn;
                    settingsBtn.SendEvent(submit);
                }
                var openSettingsBtn = root.Q<Button>("table-open-settings");
                Assert.That(openSettingsBtn, Is.Not.Null);
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = openSettingsBtn;
                    openSettingsBtn.SendEvent(submit);
                }

                var overlay = root.Q("settings-overlay");
                Assert.That(overlay, Is.Not.Null);
                var tabGeneral = root.Q<Button>("settings-tab-general");
                var tabGameplay = root.Q<Button>("settings-tab-gameplay");
                var tabVideo = root.Q<Button>("settings-tab-video");
                var tabAudio = root.Q<Button>("settings-tab-audio");
                Assert.That(tabGeneral, Is.Not.Null);
                Assert.That(tabGameplay, Is.Not.Null);
                Assert.That(tabVideo, Is.Not.Null);
                Assert.That(tabAudio, Is.Not.Null);

                // Audio tab (default)
                Assert.That(root.Q<Slider>("settings-master-vol"), Is.Not.Null);
                Assert.That(root.Q<Slider>("settings-music-vol"), Is.Not.Null);
                Assert.That(root.Q<Slider>("settings-ambient-vol"), Is.Not.Null);
                Assert.That(root.Q<Slider>("settings-sfx-vol"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-master-mute"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-music-mute"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-ambient-mute"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-sfx-mute"), Is.Not.Null);

                // Video tab
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = tabVideo; tabVideo.SendEvent(s); }
                Assert.That(root.Q<Toggle>("settings-windowed"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-vsync"), Is.Not.Null);
                Assert.That(root.Q<DropdownField>("settings-quality"), Is.Not.Null);
                Assert.That(root.Q<DropdownField>("settings-resolution"), Is.Not.Null);

                // Gameplay tab
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = tabGameplay; tabGameplay.SendEvent(s); }
                Assert.That(root.Q<Toggle>("settings-fast-anim"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-confirm-actions"), Is.Not.Null);
                Assert.That(root.Q<DropdownField>("settings-fps"), Is.Not.Null);

                // General tab
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = tabGeneral; tabGeneral.SendEvent(s); }
                Assert.That(root.Q<Toggle>("settings-hover-preview"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("settings-show-hints"), Is.Not.Null);

                var closeBtn = root.Q<Button>("settings-close");
                Assert.That(closeBtn, Is.Not.Null);
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = closeBtn;
                    closeBtn.SendEvent(submit);
                }
                Assert.That(root.Q("settings-host").style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(root.Q("settings-overlay"), Is.Null);
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AudioManagerInitializesLoadsClipsAndRespectsChannelVolumes()
        {
            float prevMusic = GameSettings.MusicVolume;
            bool prevMusicMute = GameSettings.MusicMuted;
            try
            {
                GameAudio.EnsureStarted();
                yield return null;
                Assert.That(GameAudio.IsInitialized, Is.True);
                Assert.That(GameAudio.HasAudioListener, Is.True);
                Assert.That(GameAudio.LoadedClipCount, Is.EqualTo(13));

                GameSettings.MusicVolume = 0.4f;
                GameSettings.MusicMuted = false;
                GameSettings.ApplyAudio();
                Assert.That(GameAudio.MusicVolumeApplied, Is.EqualTo(0.4f).Within(0.01f));

                GameSettings.MusicMuted = true;
                GameSettings.ApplyAudio();
                Assert.That(GameAudio.MusicVolumeApplied, Is.EqualTo(0f).Within(0.001f));

                GameAudio.Play(SoundEffect.DoorKick);
                GameAudio.Play(SoundEffect.Victory);
            }
            finally
            {
                GameSettings.MusicVolume = prevMusic;
                GameSettings.MusicMuted = prevMusicMute;
                GameSettings.ApplyAudio();
            }
        }

        [UnityTest]
        public IEnumerator CombatHandShowsPotionAndEnhancerActionsForActiveAndOpponent()
        {
            var obj = new GameObject("Combat card actions test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var fighter = new PlayerId(1);
                var opponent = new PlayerId(2);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Salya Sümük", monsterData: new CardMonsterData(1, 1, 1, 0, false, null, null, false, default));
                var potionDef = new CardDefinition("base_magic_missile", "base_game", CardDeckType.Treasure, CardCategory.OneShot,
                    timingWindow: CardTimingWindow.AnyCombat, bonus: new CardBonus(5), titleTr: "Okkalı Füze");
                var enhancerDef = new CardDefinition("base_enraged", "base_game", CardDeckType.Door, CardCategory.Enhancer,
                    timingWindow: CardTimingWindow.AnyCombat, enhancerData: new CardEnhancerData(5, 1), titleTr: "Öfkeli");

                CardDefinition Lookup(VisibleCard c) => c.CardId == potionDef.CardId ? potionDef :
                    c.CardId == enhancerDef.CardId ? enhancerDef : monsterDef;

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), Lookup, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var potionCard = new VisibleCard(new CardInstanceId(101), potionDef.CardId, opponent, CardZone.InHand, CardDeckType.Treasure);
                var enhancerCard = new VisibleCard(new CardInstanceId(102), enhancerDef.CardId, opponent, CardZone.InHand, CardDeckType.Door);
                var projection = new ClientViewState(opponent, new[] { monsterCard, potionCard, enhancerCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0, [opponent] = 2 }, new VisibleCard[0]);
                var seats = new[]
                {
                    new ClientSeatState(fighter, "Savaşçı", false, 1, true, 2, 0, false, 0),
                    new ClientSeatState(opponent, "Rakip", false, 2, true, 1, 0, false, 0)
                };
                view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, fighter, 1, 4500, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.VictoryWindow, 2, 1, false, 0, 0, 1, 1)));

                var boostPlayer = root.Q("card-101").Q<Button>("combat-boost-player");
                var boostMonster = root.Q("card-101").Q<Button>("combat-boost-monster");
                var enhanceMonster = root.Q("card-102").Q<Button>("combat-enhance-monster");
                Assert.That(boostPlayer, Is.Not.Null);
                Assert.That(boostMonster, Is.Not.Null);
                Assert.That(enhanceMonster, Is.Not.Null);

                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = boostMonster; boostMonster.SendEvent(s); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayCombatCard));
                Assert.That(gateway.Last.Card, Is.EqualTo(potionCard.Id));
                Assert.That(gateway.Last.Value, Is.EqualTo(1));

                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = enhanceMonster; enhanceMonster.SendEvent(s); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayCombatCard));
                Assert.That(gateway.Last.Card, Is.EqualTo(enhancerCard.Id));
                Assert.That(gateway.Last.Value, Is.EqualTo(1));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CombatHelpControlsAppearForFighterAndInvitedHelper()
        {
            var obj = new GameObject("Combat help UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var fighter = new PlayerId(1);
                var helper = new PlayerId(2);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Salya Sümük", monsterData: new CardMonsterData(4, 2, 1, 0, false, null, null, false, default));
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => monsterDef, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var seats = new[]
                {
                    new ClientSeatState(fighter, "Savaşçı", false, 1, true, 1, 0, false, 0),
                    new ClientSeatState(helper, "Yardımcı", false, 2, true, 2, 2, false, 0)
                };

                // Fighter view: open "Yardım iste" button (no pre-selected dropdowns)
                var fighterProj = new ClientViewState(fighter, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0, [helper] = 0 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(fighterProj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.Decision, 1, 4, false, 0, 0, 1, 2)));
                var askBtn = root.Q<Button>("combat-ask-help");
                Assert.That(askBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = askBtn; askBtn.SendEvent(s); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.OfferCombatHelp));
                Assert.That(gateway.Last.Target.HasValue, Is.False);

                // Other player sees bidding controls when HelpRequested == true
                var helperProj = new ClientViewState(helper, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0, [helper] = 0 }, new VisibleCard[0]);
                view.Render(new ClientMatchState(helperProj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.Decision, 1, 4, false, 0, 0, 1, 2,
                        helpRequested: true)));
                Assert.That(root.Q<DropdownField>("help-bid-treasures"), Is.Not.Null);
                var bidBtn = root.Q<Button>("combat-send-bid");
                Assert.That(bidBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = bidBtn; bidBtn.SendEvent(s); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.OfferCombatHelp));
                Assert.That(gateway.Last.Target, Is.EqualTo(fighter));

                // Fighter sees incoming bid and can accept it
                view.Render(new ClientMatchState(fighterProj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.Decision, 1, 4, false, 0, 0, 1, 2,
                        helpRequested: true, helpOffers: new[] { new CombatHelpOffer(helper, 1) })));
                var acceptBid = root.Q<Button>("accept-bid-" + helper.Value);
                Assert.That(acceptBid, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = acceptBid; acceptBid.SendEvent(s); }
                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.RespondCombatHelp));
                Assert.That(gateway.Last.Target, Is.EqualTo(helper));
                Assert.That(gateway.Last.Value, Is.EqualTo(1));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator EscapeDicePanelShowsDieTextureAndModifierBreakdown()
        {
            var obj = new GameObject("Dice panel UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var fighter = new PlayerId(1);
                var monsterDef = new CardDefinition("base_drooling_slime", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Salya Sümük", monsterData: new CardMonsterData(12, 2, 1, 1, false, null, null, false, default));
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => monsterDef, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(99), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var seats = new[] { new ClientSeatState(fighter, "Savaşçı", false, 1, true, 1, 0, false, 0) };
                var proj = new ClientViewState(fighter, new[] { monsterCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0 }, new VisibleCard[0]);

                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 8000,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.EscapeWindow, 1, 12, false, 1, 4, 2, 3)));

                var dicePanel = root.Q("dice-panel");
                Assert.That(dicePanel, Is.Not.Null);
                Assert.That(dicePanel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                var diceIcon = dicePanel.Q<Image>("dice-icon");
                Assert.That(diceIcon, Is.Not.Null);
                Assert.That(diceIcon.image, Is.Not.Null);
                var diceResult = dicePanel.Q<Label>("dice-result");
                Assert.That(diceResult, Is.Not.Null);
                Assert.That(diceResult.text, Does.Contain("4"));
                Assert.That(diceResult.text, Does.Contain("5"));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GarageSaleButtonOpensModalAndSendsSelectedSacrificeAndDiscardPicks()
        {
            var obj = new GameObject("Garage sale UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var player = new PlayerId(1);
                var garageDef = new CardDefinition("db_garage_sale", "unnatural_axe", CardDeckType.Treasure, CardCategory.Special,
                    titleTr: "Bit Pazarı", specialHandlerId: "garage_sale");
                var sacDef = new CardDefinition("base_big_sword", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Kılıç", goldValue: 500, slot: CardSlot.Hand1);
                var cheapDef = new CardDefinition("base_boots", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Çizme", goldValue: 300, slot: CardSlot.Footwear);
                var priceyDef = new CardDefinition("base_crown", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Taç", goldValue: 900, slot: CardSlot.Head);

                CardDefinition Lookup(VisibleCard c) => c.CardId switch
                {
                    "db_garage_sale" => garageDef,
                    "base_big_sword" => sacDef,
                    "base_boots" => cheapDef,
                    _ => priceyDef
                };

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), Lookup, () => { });

                var garageCard = new VisibleCard(new CardInstanceId(201), garageDef.CardId, player, CardZone.InHand, CardDeckType.Treasure);
                var sacCard = new VisibleCard(new CardInstanceId(202), sacDef.CardId, player, CardZone.InHand, CardDeckType.Treasure);
                var cheapDiscard = new VisibleCard(new CardInstanceId(203), cheapDef.CardId, null, CardZone.InDiscard, CardDeckType.Treasure);
                var priceyDiscard = new VisibleCard(new CardInstanceId(204), priceyDef.CardId, null, CardZone.InDiscard, CardDeckType.Treasure);
                var proj = new ClientViewState(player, new[] { garageCard, sacCard, cheapDiscard, priceyDiscard },
                    new Dictionary<PlayerId, int> { [player] = 2 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(player, "Sen", false, 1, true, 1, 0, false, 0) };

                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, player, 1, 0, 0));

                var playBtn = root.Q("card-201").Q<Button>("table_play_garage_sale");
                Assert.That(playBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = playBtn; playBtn.SendEvent(s); }

                var modal = root.Q("garage-sale-modal");
                Assert.That(modal, Is.Not.Null);
                var cheapPick = modal.Q<Button>("garage-pick-203");
                Assert.That(cheapPick, Is.Not.Null);
                Assert.That(modal.Q<Button>("garage-pick-204"), Is.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = cheapPick; cheapPick.SendEvent(s); }

                var confirmBtn = modal.Q<Button>("garage-sale-confirm");
                Assert.That(confirmBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = confirmBtn; confirmBtn.SendEvent(s); }

                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayGarageSale));
                Assert.That(gateway.Last.Card, Is.EqualTo(garageCard.Id));
                Assert.That(gateway.Last.OtherCard, Is.EqualTo(sacCard.Id));
                Assert.That(gateway.Last.Cards.Count, Is.EqualTo(1));
                Assert.That(gateway.Last.Cards[0].Card, Is.EqualTo(cheapDiscard.Id));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DiscardPileCardRendersAtFullCardDimensionsAndOpensDiscardList()
        {
            var obj = new GameObject("Discard pile fullsize UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var player = new PlayerId(1);
                var curseDef = new CardDefinition("base_curse_lose_level", "base_game", CardDeckType.Door, CardCategory.Curse,
                    titleTr: "Lanet! Seviye Kaybet", descriptionTr: "Bir seviye kaybedersin.");
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), _ => curseDef, () => { });

                var topDiscard = new VisibleCard(new CardInstanceId(301), curseDef.CardId, null, CardZone.InDiscard, CardDeckType.Door);
                var proj = new ClientViewState(player, new[] { topDiscard },
                    new Dictionary<PlayerId, int> { [player] = 0 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(player, "Sen", false, 1, true, 1, 0, false, 0) };
                var piles = new[] { new PublicPileState(CardDeckType.Door, 50, 1, topDiscard, 0) };

                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, player, 1, 0, 0, piles: piles));

                var discardSlot = root.Q("door-discard");
                Assert.That(discardSlot, Is.Not.Null);
                Assert.That(discardSlot.ClassListContains("discard-pile-slot"), Is.True);
                Assert.That(discardSlot.Q(className: "pile-card"), Is.Not.Null);

                var browseBtn = discardSlot.Q<Button>("door-discard-browse");
                Assert.That(browseBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = browseBtn; browseBtn.SendEvent(s); }

                var detail = root.Q("detail");
                Assert.That(detail.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(detail.Q(className: "inventory-detail"), Is.Not.Null);
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GualOrDiscardHandFor2OpensChoiceModalAndSendsMode2()
        {
            var obj = new GameObject("GUAL choice modal UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var player = new PlayerId(1);
                var gualDef = new CardDefinition("base_boil_an_anthill", "base_game", CardDeckType.Treasure, CardCategory.GoUpLevel,
                    titleTr: "Göbüş Deliğine Odaklan", specialHandlerId: "gual_or_discard_hand_for_2");
                var fillerDef = new CardDefinition("base_boots", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Çizme", slot: CardSlot.Footwear);

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), c => c.CardId == gualDef.CardId ? gualDef : fillerDef, () => { });

                var cards = new[]
                {
                    new VisibleCard(new CardInstanceId(401), gualDef.CardId, player, CardZone.InHand, CardDeckType.Treasure),
                    new VisibleCard(new CardInstanceId(402), fillerDef.CardId, player, CardZone.InHand, CardDeckType.Treasure),
                    new VisibleCard(new CardInstanceId(403), fillerDef.CardId, player, CardZone.InHand, CardDeckType.Treasure),
                    new VisibleCard(new CardInstanceId(404), fillerDef.CardId, player, CardZone.InHand, CardDeckType.Treasure)
                };
                var proj = new ClientViewState(player, cards, new Dictionary<PlayerId, int> { [player] = 4 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(player, "Sen", false, 1, true, 1, 0, false, 0) };

                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, player, 1, 0, 0));

                var playBtn = root.Q("card-401").Q<Button>("table_go_up_level");
                Assert.That(playBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = playBtn; playBtn.SendEvent(s); }

                var modal = root.Q("gual-discard-modal");
                Assert.That(modal, Is.Not.Null);
                var twoBtn = modal.Q<Button>("gual-choice-2");
                Assert.That(twoBtn, Is.Not.Null);
                Assert.That(twoBtn.enabledSelf, Is.True);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = twoBtn; twoBtn.SendEvent(s); }

                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayGoUpLevel));
                Assert.That(gateway.Last.Card, Is.EqualTo(new CardInstanceId(401)));
                Assert.That(gateway.Last.Value, Is.EqualTo(2));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClericResurrectButtonOpensModalAndSendsSelectedHandDiscard()
        {
            var obj = new GameObject("Cleric resurrect UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var player = new PlayerId(1);
                var clericDef = new CardDefinition("base_cleric", "base_game", CardDeckType.Door, CardCategory.Class,
                    titleTr: "Keşiş", specialHandlerId: "class_cleric");
                var fillerDef = new CardDefinition("base_boots", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Çizme", slot: CardSlot.Footwear);
                var doorDiscardDef = new CardDefinition("base_dwarf", "base_game", CardDeckType.Door, CardCategory.Race,
                    titleTr: "Cüce", specialHandlerId: "race_dwarf");

                CardDefinition Lookup(VisibleCard c) => c.CardId switch
                {
                    "base_cleric" => clericDef,
                    "base_dwarf" => doorDiscardDef,
                    _ => fillerDef
                };

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), Lookup, () => { });

                var clericCard = new VisibleCard(new CardInstanceId(501), clericDef.CardId, player, CardZone.Equipped, CardDeckType.Door);
                var handCard = new VisibleCard(new CardInstanceId(502), fillerDef.CardId, player, CardZone.InHand, CardDeckType.Treasure);
                var topDiscard = new VisibleCard(new CardInstanceId(503), doorDiscardDef.CardId, null, CardZone.InDiscard, CardDeckType.Door);
                var proj = new ClientViewState(player, new[] { clericCard, handCard, topDiscard },
                    new Dictionary<PlayerId, int> { [player] = 1 }, new VisibleCard[0]);
                var seats = new[] { new ClientSeatState(player, "Sen", false, 1, true, 1, 0, false, 0) };
                var piles = new[] { new PublicPileState(CardDeckType.Door, 40, 1, topDiscard, 0) };

                view.Render(new ClientMatchState(proj, seats, TurnPhase.StartOfTurnPrep, player, 1, 0, 0, piles: piles));

                var resurrectBtn = root.Q<Button>("cleric-resurrect");
                Assert.That(resurrectBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = resurrectBtn; resurrectBtn.SendEvent(s); }

                var modal = root.Q("cleric-resurrect-modal");
                Assert.That(modal, Is.Not.Null);
                var pickBtn = modal.Q<Button>("resurrect-discard-502");
                Assert.That(pickBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = pickBtn; pickBtn.SendEvent(s); }

                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.ClericResurrect));
                Assert.That(gateway.Last.Card, Is.EqualTo(new CardInstanceId(502)));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator InterveneButtonOpensModalWithMommyAndPlaysCombatCard()
        {
            var obj = new GameObject("Intervene mommy UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var fighter = new PlayerId(1);
                var opponent = new PlayerId(2);
                var monsterDef = new CardDefinition("base_crab", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Yengeç", monsterData: new CardMonsterData(2, 1, 1, 0, false, null, null, false, default));
                var mommyDef = new CardDefinition("db_mommy", "unnatural_axe", CardDeckType.Door, CardCategory.Enhancer,
                    titleTr: "Ana Yüreği", timingWindow: CardTimingWindow.AnyCombat, specialHandlerId: "mommy_spawn_twin_plus_10");

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), c => c.CardId == "db_mommy" ? mommyDef : monsterDef, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(601), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var mommyCard = new VisibleCard(new CardInstanceId(602), mommyDef.CardId, opponent, CardZone.InHand, CardDeckType.Door);
                var proj = new ClientViewState(opponent, new[] { monsterCard, mommyCard },
                    new Dictionary<PlayerId, int> { [fighter] = 0, [opponent] = 1 }, new VisibleCard[0]);
                var seats = new[]
                {
                    new ClientSeatState(fighter, "Rakip", false, 1, true, 5, 0, false, 0),
                    new ClientSeatState(opponent, "Sen", false, 2, true, 1, 0, false, 0)
                };
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 5000, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.VictoryWindow, 5, 2, false, 0, 0, 1, 1)));

                var interveneBtn = root.Q<Button>("combat-intervene");
                Assert.That(interveneBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = interveneBtn; interveneBtn.SendEvent(s); }

                var modal = root.Q("intervene-modal");
                Assert.That(modal, Is.Not.Null);
                var mommyPick = modal.Q<Button>("intervene-card-602");
                Assert.That(mommyPick, Is.Not.Null);
                Assert.That(mommyPick.text, Does.Contain("12"));
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = mommyPick; mommyPick.SendEvent(s); }

                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayCombatCard));
                Assert.That(gateway.Last.Card, Is.EqualTo(mommyCard.Id));
                Assert.That(gateway.Last.Value, Is.EqualTo(1));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator HelpMeOutHereButtonOpensModalAndSendsStolenItemCommand()
        {
            var obj = new GameObject("HelpMeOutHere UI test");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var document = obj.AddComponent<UIDocument>();
                document.panelSettings = panel;
                yield return null;
                var root = document.rootVisualElement;
                var gateway = new Commands();
                var fighter = new PlayerId(1);
                var opponent = new PlayerId(2);
                var monsterDef = new CardDefinition("base_crab", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Yengeç", monsterData: new CardMonsterData(4, 1, 1, 0, false, null, null, false, default));
                var helpDef = new CardDefinition("base_help_me_out_here", "base_game", CardDeckType.Door, CardCategory.Special,
                    titleTr: "Bana Yardım Edin!", timingWindow: CardTimingWindow.AnyCombat, specialHandlerId: "help_me_out_here");
                var swordDef = new CardDefinition("base_sword", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                    titleTr: "Büyük Kılıç", bonus: new CardBonus(4), slot: CardSlot.Hand1);

                CardDefinition Lookup(VisibleCard c) => c.CardId switch
                {
                    "base_help_me_out_here" => helpDef,
                    "base_sword" => swordDef,
                    _ => monsterDef
                };

                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), gateway, gateway,
                    new DomainEventBus(), Lookup, () => { });

                var monsterCard = new VisibleCard(new CardInstanceId(701), monsterDef.CardId, null, CardZone.InCombat, CardDeckType.Door);
                var helpCard = new VisibleCard(new CardInstanceId(702), helpDef.CardId, fighter, CardZone.InHand, CardDeckType.Door);
                var opponentItem = new VisibleCard(new CardInstanceId(703), swordDef.CardId, opponent, CardZone.Equipped, CardDeckType.Treasure);
                var proj = new ClientViewState(fighter, new[] { monsterCard, helpCard, opponentItem },
                    new Dictionary<PlayerId, int> { [fighter] = 1, [opponent] = 0 }, new VisibleCard[0]);
                var seats = new[]
                {
                    new ClientSeatState(fighter, "Sen", false, 1, true, 1, 0, false, 0),
                    new ClientSeatState(opponent, "Rakip", false, 2, true, 1, 4, false, 0)
                };
                view.Render(new ClientMatchState(proj, seats, TurnPhase.CombatSubflow, fighter, 1, 0, 0,
                    combat: new CombatState(1, fighter, monsterCard.Id, CombatStage.Decision, 1, 4, false, 0, 0, 1, 1)));

                var helpBtn = root.Q("card-702").Q<Button>("combat-help-me-out");
                Assert.That(helpBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = helpBtn; helpBtn.SendEvent(s); }

                var modal = root.Q("help-me-out-modal");
                Assert.That(modal, Is.Not.Null);
                var pickBtn = modal.Q<Button>("help-me-pick-703");
                Assert.That(pickBtn, Is.Not.Null);
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = pickBtn; pickBtn.SendEvent(s); }

                Assert.That(gateway.Last.Kind, Is.EqualTo(MatchCommandKind.PlayCombatCard));
                Assert.That(gateway.Last.Card, Is.EqualTo(helpCard.Id));
                Assert.That(gateway.Last.OtherCard, Is.EqualTo(opponentItem.Id));
                Assert.That(gateway.Last.Value, Is.EqualTo(0));
            }
            finally { Object.Destroy(obj); Object.Destroy(panel); }
            yield return null;
        }
    }
}
