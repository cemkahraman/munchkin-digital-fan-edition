using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Lobby
{
    public sealed class FrontMenuView
    {
        private readonly VisualElement _root;
        private readonly ILocalizationService _text;
        private readonly Action _online;
        private readonly Func<string, int, int[], bool, BotDifficulty, int[], bool> _start;
        private readonly int[] _avatars = { 0, 1, 2, 3, 4, 5 };
        private readonly int[] _seatGenders = { 0, 1, 0, 1, 0, 1 };
        private int _count = 4;
        private string _name;
        private int _gender;
        private bool _includeDeliBalta;
        private BotDifficulty _botDifficulty = BotDifficulty.Medium;
        private VisualElement _infoOverlay;

        private static readonly (string Title, string Body, string[] ArtIds)[] Lessons =
        {
            (
                "1. Amaç ve Tur Akışı",
                "• Munchkin'de herkes Seviye 1 olarak başlar; amaç ilk önce Seviye 10'a ulaşmaktır.\n" +
                "• Kendi turunda sırasıyla: Hazırlık → Kapıyı Aç → (Canavar varsa) Savaş veya (yoksa) Odayı Yağmala → Bağış → Tur Devri adımları izlenir.\n" +
                "• Sıra sendeyken alttaki portren altın renkle parlar ve \"Sıra sende\" etiketi görünür.",
                new[] { "Card_LameGoblin", "Card_BowWithRibbons" }
            ),
            (
                "2. Kapı Açma ve Savaş",
                "• Kapıyı açtığında bir canavar çıkarsa merkezde karşılaşma başlar.\n" +
                "• Sol kalkan senin gücünü (Seviye + Ekipman + etkiler), sağ kalkan canavarın gücünü gösterir.\n" +
                "• Gücün büyükse (Savaşçı isen eşitlikte de) zaferi onaylayıp seviye ve hazine alırsın.\n" +
                "• Gücün yetmiyorsa kaçış zarı atarsın (5+ gerekir). Başarısız olursa Kötü Şey uygulanır.",
                new[] { "Card_LameGoblin", "Card_DroolingSlime" }
            ),
            (
                "3. Ekipman, Irk ve Sınıf",
                "• Hazırlık ve tur sonu aşamalarında elindeki ekipmanları kuşanabilir veya pasif olarak çantaya alabilirsin.\n" +
                "• Kuşanılmış kartlar kırmızı +bonus rozetiyle gücüne katılır; çantadaki kartlar pasif ve soluk görünür.\n" +
                "• Irk ve sınıf kartları kimlik alanında kare pul olarak gösterilir (ör. Cüce, Elf, Keşiş, Savaşçı).\n" +
                "• Herhangi bir kartın üzerine fareyle gelince sağda tam boy önizlemesi açılır.",
                new[] { "Card_Dwarf", "Card_Cleric", "Card_ChainsawOfBloodyDismemberment" }
            ),
            (
                "4. Bağış ve Tur Sonu",
                "• Tur sonunda elinde 5'ten fazla kart varsa fazlasını en düşük seviyeli oyuncuya (kendin en düşükse ıskartaya) bağışlaman gerekir.\n" +
                "• Dağıtım onaylandıktan sonra sıra saat yönünde bir sonraki koltuğa geçer.\n" +
                "• Tüm koltukların açık kartları (Kimlik / Kuşanılmış / Çanta) bölüm başlığına tıklanarak tam ızgarada incelenebilir.",
                new[] { "Card_BootsOfButtKicking", "Card_Boomdagger" }
            )
        };

        public FrontMenuView(VisualElement root, ILocalizationService text, Action online, Func<string, int, int[], bool, BotDifficulty, int[], bool> start)
        {
            _root = root;
            _text = text;
            _online = online;
            _start = start;
            _name = text.Get("local_self");
            root.AddToClassList("front");
            GameSettings.ApplyAudio();
            GameAudio.EnsureStarted();
            SetBackdrop("backdrop_Splash");
        }

        private void SetBackdrop(string menuTexName)
        {
            var tex = TableArt.MenuTexture(menuTexName) ?? TableArt.Environment;
            if (tex != null) _root.style.backgroundImage = new StyleBackground(tex);
        }

        private static void ApplyTitleFont(Label label)
        {
            if (TableArt.TitleFont != null)
                label.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
        }

        private Button HandDrawnButton(string key, Action click, string bgTexName, bool darkText = true)
        {
            var btn = new Button(() => { GameAudio.Play(SoundEffect.UiClick); click?.Invoke(); }) { name = key, text = _text.Get(key) };
            btn.AddToClassList("munchkin-btn");
            if (!darkText) btn.AddToClassList("munchkin-btn-light");
            var bg = TableArt.MenuTexture(bgTexName);
            if (bg != null) btn.style.backgroundImage = new StyleBackground(bg);
            if (TableArt.TitleFont != null) btn.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            return btn;
        }

        private Button WoodMenuButton(string key, Action click, string plankTexture, string arrowTexture, bool isQuit = false, string labelOverride = null)
        {
            var button = new Button(() => { GameAudio.Play(SoundEffect.UiClick); click?.Invoke(); }) { name = key };
            button.AddToClassList("wood-btn");
            if (isQuit) button.AddToClassList("wood-btn-quit");
            var plank = TableArt.MenuTexture(plankTexture);
            if (plank != null) button.style.backgroundImage = new StyleBackground(plank);
            var arrow = TableArt.MenuTexture(arrowTexture);
            if (arrow != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("wood-btn-arrow");
                if (isQuit) icon.AddToClassList("wood-btn-arrow-quit");
                icon.style.backgroundImage = new StyleBackground(arrow);
                button.Add(icon);
            }
            var label = new Label(labelOverride ?? _text.Get(key)) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("wood-btn-label");
            ApplyTitleFont(label);
            button.Add(label);
            return button;
        }

        private VisualElement TopRibbon(string text, float fontSize = 68f)
        {
            var banner = new VisualElement { pickingMode = PickingMode.Ignore };
            banner.AddToClassList("home-banner");
            var bannerTex = TableArt.MenuTexture("header_LandingPage");
            if (bannerTex != null) banner.style.backgroundImage = new StyleBackground(bannerTex);
            var title = new Label(text) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("home-title");
            title.style.fontSize = fontSize;
            ApplyTitleFont(title);
            banner.Add(title);
            return banner;
        }

        private Button CornerIconButton(string name, string iconName, Action click)
        {
            var button = new Button(() => { GameAudio.Play(SoundEffect.UiClick); click?.Invoke(); }) { name = name };
            button.AddToClassList("corner-icon-btn");
            var bg = TableArt.MenuTexture("button_Default_Icon");
            if (bg != null) button.style.backgroundImage = new StyleBackground(bg);
            var iconTex = TableArt.MenuTexture(iconName);
            if (iconTex != null)
            {
                var img = new Image
                {
                    image = iconTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                img.AddToClassList("corner-icon-img");
                button.Add(img);
            }
            return button;
        }

        private static VisualElement MenuSprite(string texName, string cssClass)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.AddToClassList(cssClass);
            var tex = TableArt.MenuTexture(texName);
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
            return el;
        }

        public void ShowHome()
        {
            SetBackdrop("backdrop_Splash");
            _root.Clear();
            var home = new VisualElement { name = "home" };
            home.AddToClassList("home");

            home.Add(MenuSprite("Frame_DoorCage_Hand", "cage-hand-left"));
            home.Add(MenuSprite("Frame_DoorCage_Hand", "cage-hand-right"));

            home.Add(MenuSprite("TorchBackGlow", "home-torch-glow"));
            var flameTex = TableArt.MenuTexture("TorchFlame");
            if (flameTex != null)
            {
                var flame = new Image
                {
                    image = flameTex,
                    uv = new Rect(0f, 2f / 3f, 1f / 3f, 1f / 3f),
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                flame.AddToClassList("home-torch-flame");
                home.Add(flame);
            }
            home.Add(MenuSprite("TorchBase_01", "home-torch-base"));

            var mascotTex = TableArt.MenuTexture("landingpage_Character_01");
            if (mascotTex != null)
            {
                var mascot = new Image
                {
                    image = mascotTex,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                mascot.AddToClassList("home-mascot");
                home.Add(mascot);
            }

            home.Add(TopRibbon("MUNCHKIN", 80f));

            var menu = new VisualElement();
            menu.AddToClassList("home-menu");
            menu.Add(WoodMenuButton("tutorial_game", () => ShowTutorial(0), "btn_LandingPage_01", "btn_Green_Arrow_Up"));
            menu.Add(WoodMenuButton("local_game", ShowSetup, "btn_LandingPage_02", "btn_Green_Arrow_Up"));
            menu.Add(WoodMenuButton("online_game", _online, "btn_LandingPage_03", "btn_Green_Arrow_Up"));
            menu.Add(WoodMenuButton("quit_game", () => Application.Quit(), "btn_LandingPage_04", "btn_Default_Back_Normal", isQuit: true));
            home.Add(menu);

            var corner = new VisualElement();
            corner.AddToClassList("home-corner-icons");
            corner.Add(CornerIconButton("home_settings", "icon_Settings", OpenSettings));
            corner.Add(CornerIconButton("home_rules", "Icon_Rules", () => ShowTutorial(0)));
            home.Add(corner);

            _infoOverlay = new VisualElement { name = "home-info-overlay" };
            _infoOverlay.AddToClassList("home-info-overlay");
            _infoOverlay.style.display = DisplayStyle.None;
            home.Add(_infoOverlay);

            _root.Add(home);
        }

        private void ShowTutorial(int activeIndex)
        {
            SetBackdrop("backdrop_SinglePlayer_Extended");
            _root.Clear();
            var screen = new VisualElement { name = "tutorial-screen" };
            screen.AddToClassList("sub-screen");
            screen.Add(TopRibbon("EĞİTİM", 68f));

            var layout = new VisualElement();
            layout.AddToClassList("tutorial-layout");

            var list = new VisualElement();
            list.AddToClassList("tutorial-list");
            for (int i = 0; i < Lessons.Length; i++)
            {
                int idx = i;
                string plank = i % 2 == 0 ? "btn_LandingPage_01" : "btn_LandingPage_02";
                var btn = WoodMenuButton("lesson-" + i, () => ShowTutorial(idx), plank, "btn_Green_Arrow_Up", labelOverride: Lessons[i].Title);
                btn.AddToClassList("tutorial-lesson-btn");
                if (i == activeIndex) btn.AddToClassList("tutorial-lesson-active");
                list.Add(btn);
            }
            list.Add(WoodMenuButton("back_home", ShowHome, "btn_LandingPage_04", "btn_Default_Back_Normal", isQuit: true));
            layout.Add(list);

            var lesson = Lessons[Mathf.Clamp(activeIndex, 0, Lessons.Length - 1)];
            var card = new VisualElement();
            card.AddToClassList("dungeon-panel");
            card.AddToClassList("tutorial-card");

            var banner = new VisualElement();
            banner.AddToClassList("tutorial-info-banner");
            var bTex = TableArt.MenuTexture("Frame_TutorialInfoBanner");
            if (bTex != null) banner.style.backgroundImage = new StyleBackground(bTex);
            var h = new Label(lesson.Title);
            h.AddToClassList("panel-banner-title");
            ApplyTitleFont(h);
            banner.Add(h);
            card.Add(banner);

            var body = new Label(lesson.Body);
            body.AddToClassList("home-info-text");
            card.Add(body);

            var artRow = new VisualElement();
            artRow.AddToClassList("tutorial-art-row");
            foreach (string artId in lesson.ArtIds)
            {
                var img = TableArt.Card(artId, 6);
                img.AddToClassList("tutorial-art-img");
                artRow.Add(img);
            }
            card.Add(artRow);

            layout.Add(card);
            screen.Add(layout);
            _root.Add(screen);
        }

        private void OpenSettings()
        {
            if (_infoOverlay == null) return;
            _infoOverlay.Clear();
            _infoOverlay.Add(SettingsModal.Build(_text, () =>
            {
                _infoOverlay.Clear();
                _infoOverlay.style.display = DisplayStyle.None;
            }));
            _infoOverlay.style.display = DisplayStyle.Flex;
        }

        private void ShowInfo(string heading, string body)
        {
            if (_infoOverlay == null) return;
            _infoOverlay.Clear();
            var box = new VisualElement();
            box.AddToClassList("dungeon-panel");
            box.AddToClassList("home-info-box");
            var header = new VisualElement();
            header.AddToClassList("panel-banner");
            var headerTex = TableArt.MenuTexture("Frame_TutorialInfoBanner") ?? TableArt.MenuTexture("Frame_header_Main");
            if (headerTex != null) header.style.backgroundImage = new StyleBackground(headerTex);
            var hLabel = new Label(heading);
            hLabel.AddToClassList("panel-banner-title");
            ApplyTitleFont(hLabel);
            header.Add(hLabel);
            box.Add(header);

            var desc = new Label(body);
            desc.AddToClassList("home-info-text");
            box.Add(desc);

            var close = HandDrawnButton("home_info_close", () => _infoOverlay.style.display = DisplayStyle.None, "btn_Default_Gold_Large", darkText: true);
            close.name = "home-info-close";
            close.AddToClassList("home-info-close-btn");
            box.Add(close);

            _infoOverlay.Add(box);
            _infoOverlay.style.display = DisplayStyle.Flex;
        }

        private string DiffLabel(BotDifficulty diff) => diff switch
        {
            BotDifficulty.Easy => _text.Get("ai_diff_easy"),
            BotDifficulty.Hard => _text.Get("ai_diff_hard"),
            _ => _text.Get("ai_diff_medium")
        };

        private VisualElement BuildSlatePanel(string tabKey, out VisualElement body)
        {
            var panel = new VisualElement();
            panel.AddToClassList("slate-panel");
            var tab = new VisualElement { pickingMode = PickingMode.Ignore };
            tab.AddToClassList("parchment-tab");
            var tabLbl = new Label(_text.Get(tabKey)) { pickingMode = PickingMode.Ignore };
            tabLbl.AddToClassList("parchment-tab-label");
            ApplyTitleFont(tabLbl);
            tab.Add(tabLbl);
            panel.Add(tab);
            body = new VisualElement();
            panel.Add(body);
            return panel;
        }

        private void ShowSetup()
        {
            SetBackdrop("backdrop_SinglePlayer_Extended");
            _root.Clear();
            var screen = new VisualElement();
            screen.AddToClassList("sub-screen");

            // Top-left back arrow + ribbon header (matches Munchkin Digital reference)
            var topBar = new VisualElement();
            topBar.AddToClassList("setup-top-bar");
            var back = new Button(() => { GameAudio.Play(SoundEffect.UiClick); ShowHome(); }) { name = "back_home" };
            back.AddToClassList("setup-back-arrow");
            var backTex = TableArt.MenuTexture("btn_Default_Back_Normal");
            if (backTex != null) back.style.backgroundImage = new StyleBackground(backTex);
            topBar.Add(back);
            var ribbon = new VisualElement { pickingMode = PickingMode.Ignore };
            ribbon.AddToClassList("setup-ribbon");
            var ribbonTex = TableArt.MenuTexture("header_LandingPage");
            if (ribbonTex != null) ribbon.style.backgroundImage = new StyleBackground(ribbonTex);
            var titleLbl = new Label(_text.Get("local_game")) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("home-title");
            titleLbl.style.fontSize = 48f;
            ApplyTitleFont(titleLbl);
            ribbon.Add(titleLbl);
            topBar.Add(ribbon);
            screen.Add(topBar);

            var grid = new VisualElement();
            grid.AddToClassList("setup-grid-root");

            // LEFT COLUMN: Players + Sets
            var leftCol = new VisualElement();
            leftCol.AddToClassList("setup-left-col");

            var playersPanel = BuildSlatePanel("setup_players_tab", out var playersBody);
            var nameRow = new VisualElement();
            nameRow.AddToClassList("row");
            nameRow.style.marginBottom = 8;
            var nameField = new TextField(_text.Get("player_name")) { value = _name, maxLength = 32 };
            nameField.style.flexGrow = 1;
            nameField.RegisterValueChangedCallback(e => _name = e.newValue);
            nameRow.Add(nameField);
            playersBody.Add(nameRow);

            var seats = new VisualElement { name = "local-seats" };
            seats.AddToClassList("munchkin-seats-grid");
            for (int i = 0; i < _count; i++)
            {
                int slot = i;
                var card = new VisualElement();
                card.AddToClassList("munchkin-seat-card");
                card.AddToClassList(i == 0 ? "human-seat" : "bot-seat");

                var topIcons = new VisualElement();
                topIcons.AddToClassList("seat-top-icons");
                int g = i == 0 ? _gender : _seatGenders[i];
                var genderBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    if (slot == 0) _gender = _gender == 0 ? 1 : 0;
                    else _seatGenders[slot] = _seatGenders[slot] == 0 ? 1 : 0;
                    ShowSetup();
                }) { name = "gender-seat-" + i, text = _text.Get(g == 0 ? "setup_gender_female_short" : "setup_gender_male_short") };
                genderBtn.AddToClassList("seat-mini-btn");
                topIcons.Add(genderBtn);

                var editBtn = new Button(() => { GameAudio.Play(SoundEffect.UiClick); ShowPicker(slot); })
                {
                    name = "edit-seat-" + i,
                    text = "✎"
                };
                editBtn.AddToClassList("seat-mini-btn");
                editBtn.tooltip = _text.Get("choose_avatar");
                topIcons.Add(editBtn);
                card.Add(topIcons);

                var portrait = TableArt.Avatar(_avatars[i]);
                portrait.AddToClassList("seat-portrait-img");
                card.Add(portrait);

                var plank = new VisualElement { pickingMode = PickingMode.Ignore };
                plank.AddToClassList("seat-name-plank");
                var roleLabel = new Label(i == 0 ? _text.Get("local_self") : _text.Get("local_bot") + " " + i) { pickingMode = PickingMode.Ignore };
                ApplyTitleFont(roleLabel);
                plank.Add(roleLabel);
                card.Add(plank);

                seats.Add(card);
            }
            playersBody.Add(seats);

            var seatControls = new VisualElement();
            seatControls.AddToClassList("setup-seat-controls");
            var remove = HandDrawnButton("remove_seat", () => { _count--; ShowSetup(); }, "btn_Default_Red", darkText: false);
            var add = HandDrawnButton("add_seat", () => { _count++; ShowSetup(); }, "btn_Default_Gold_Large", darkText: true);
            remove.SetEnabled(_count > 3);
            add.SetEnabled(_count < _avatars.Length);
            seatControls.Add(remove);
            seatControls.Add(add);
            playersBody.Add(seatControls);
            leftCol.Add(playersPanel);

            // Sets panel
            var setsPanel = BuildSlatePanel("setup_sets_tab", out var setsBody);
            var setsRow = new VisualElement();
            setsRow.AddToClassList("sets-row");

            var baseBox = new VisualElement { name = "set-base-game" };
            baseBox.AddToClassList("set-box-btn");
            baseBox.AddToClassList("set-box-active");
            baseBox.Add(TableArt.Card("Card_ChainsawOfBloodyDismemberment", 6));
            var baseTitle = new Label("1 · " + _text.Get("set_base_title"));
            baseTitle.AddToClassList("set-box-title");
            ApplyTitleFont(baseTitle);
            baseBox.Add(baseTitle);
            var baseSub = new Label(_text.Get("set_base_sub"));
            baseSub.AddToClassList("set-box-sub");
            baseBox.Add(baseSub);
            setsRow.Add(baseBox);

            var axeBox = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _includeDeliBalta = !_includeDeliBalta;
                ShowSetup();
            }) { name = "toggle-deli-balta" };
            axeBox.AddToClassList("set-box-btn");
            axeBox.EnableInClassList("set-box-active", _includeDeliBalta);
            axeBox.Add(TableArt.Card("Card_UnnaturalAxe", 6));
            var axeTitle = new Label("2 · " + _text.Get("set_deli_balta_title"));
            axeTitle.AddToClassList("set-box-title");
            ApplyTitleFont(axeTitle);
            axeBox.Add(axeTitle);
            var axeSub = new Label(_text.Get("set_deli_balta_sub"));
            axeSub.AddToClassList("set-box-sub");
            axeBox.Add(axeSub);
            setsRow.Add(axeBox);
            setsBody.Add(setsRow);
            leftCol.Add(setsPanel);
            grid.Add(leftCol);

            // RIGHT COLUMN: Settings (AI Difficulty ONLY — no Variants, no Timers) + Create Game
            var rightCol = new VisualElement();
            rightCol.AddToClassList("setup-right-col");

            var settingsPanel = BuildSlatePanel("setup_settings_tab", out var settingsBody);
            settingsPanel.style.flexGrow = 1;
            var diffHeading = new Label(string.Format(_text.Get("setup_ai_difficulty_fmt"), DiffLabel(_botDifficulty))) { name = "ai-diff-heading" };
            diffHeading.AddToClassList("ai-diff-heading");
            ApplyTitleFont(diffHeading);
            settingsBody.Add(diffHeading);

            var diffRow = new VisualElement();
            diffRow.AddToClassList("ai-diff-row");
            foreach (var d in new[] { BotDifficulty.Easy, BotDifficulty.Medium, BotDifficulty.Hard })
            {
                var chosen = d;
                string btnName = d == BotDifficulty.Easy ? "ai-diff-easy" : d == BotDifficulty.Medium ? "ai-diff-medium" : "ai-diff-hard";
                var dBtn = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    _botDifficulty = chosen;
                    ShowSetup();
                }) { name = btnName, text = DiffLabel(d) };
                dBtn.AddToClassList("ai-diff-btn");
                dBtn.EnableInClassList("ai-diff-active", _botDifficulty == d);
                if (TableArt.TitleFont != null) dBtn.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                diffRow.Add(dBtn);
            }
            settingsBody.Add(diffRow);
            rightCol.Add(settingsPanel);

            var error = new Label();
            error.AddToClassList("setup-error");
            rightCol.Add(error);

            var createBtn = HandDrawnButton("start_local", () =>
            {
                if (!_start(_name.Trim(), _gender + 1, _avatars.Take(_count).ToArray(), _includeDeliBalta, _botDifficulty, _seatGenders.Take(_count).Select((g, i) => i == 0 ? _gender + 1 : g + 1).ToArray()))
                    error.text = _text.Get("local_profile_error");
            }, "btn_Default_Green_Large", darkText: true);
            createBtn.text = _text.Get("setup_create_game");
            createBtn.AddToClassList("setup-create-btn");
            rightCol.Add(createBtn);

            grid.Add(rightCol);
            screen.Add(grid);
            _root.Add(screen);
        }

        private void ShowPicker(int slot)
        {
            SetBackdrop("backdrop_SinglePlayer_Extended");
            _root.Clear();
            var screen = new VisualElement();
            screen.AddToClassList("sub-screen");
            screen.Add(TopRibbon("PORTRE SEÇ", 62f));

            var panel = new VisualElement();
            panel.AddToClassList("dungeon-panel");
            panel.AddToClassList("sub-panel");

            var grid = new VisualElement();
            grid.AddToClassList("setup-seats");
            for (int i = 0; i < ClientSeatState.AvatarCount; i++)
            {
                int avatar = i;
                var option = new Button(() => { _avatars[slot] = avatar; ShowSetup(); }) { name = "avatar-" + avatar };
                option.AddToClassList("setup-seat");
                option.EnableInClassList("selected-avatar", avatar == _avatars[slot]);
                option.Add(TableArt.Avatar(avatar));
                var nameLabel = new Label(_text.Get("avatar_" + avatar));
                ApplyTitleFont(nameLabel);
                option.Add(nameLabel);
                grid.Add(option);
            }
            panel.Add(grid);
            screen.Add(panel);

            var back = WoodMenuButton("back_setup", ShowSetup, "btn_LandingPage_04", "btn_Default_Back_Normal", isQuit: true);
            back.AddToClassList("sub-back-btn");
            screen.Add(back);
            _root.Add(screen);
        }
    }
}
