using System;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Lobby
{
    public static class AvatarPickerModal
    {
        private static readonly Color[] Palette =
        {
            new Color(0.22f, 0.44f, 0.72f), // 0 Bree - deep tavern blue
            new Color(0.48f, 0.24f, 0.62f), // 1 Pandolf - amethyst
            new Color(0.18f, 0.52f, 0.34f), // 2 Morwen - emerald forest
            new Color(0.62f, 0.32f, 0.16f), // 3 Otto - burnt amber
            new Color(0.68f, 0.22f, 0.18f), // 4 Fred - crimson
            new Color(0.18f, 0.52f, 0.58f), // 5 Sally - dungeon teal
            new Color(0.72f, 0.48f, 0.16f), // 6 Brunhilde - royal gold
            new Color(0.30f, 0.42f, 0.68f), // 7 Valorie - cobalt
            new Color(0.34f, 0.56f, 0.22f), // 8 Goblin - moss green
            new Color(0.56f, 0.38f, 0.22f), // 9 Grom - warm bronze
            new Color(0.64f, 0.24f, 0.38f), // 10 Kasha - berry crimson
            new Color(0.36f, 0.30f, 0.66f), // 11 Wizbang - mystic indigo
            new Color(0.38f, 0.42f, 0.46f), // 12 MrBones - crypt slate
            new Color(0.20f, 0.56f, 0.28f), // 13 Plutonium Dragon - acid emerald
            new Color(0.58f, 0.18f, 0.14f), // 14 Bullrog - magma red
            new Color(0.74f, 0.44f, 0.14f), // 15 Angry Chicken - fiery ochre
            new Color(0.44f, 0.18f, 0.36f), // 16 Wannabee Vampire - plum
            new Color(0.24f, 0.34f, 0.48f), // 17 Carol Catsuit - midnight steel
            new Color(0.28f, 0.54f, 0.48f), // 18 Dr Funkystein - alchemy jade
            new Color(0.52f, 0.36f, 0.64f), // 19 Poof Dragon - arcane lavender
        };

        public static Color MedallionTint(int avatarIndex)
        {
            int idx = ((avatarIndex % Palette.Length) + Palette.Length) % Palette.Length;
            return Palette[idx];
        }

        public static void ApplyNineSlice(VisualElement el, string menuTexName, int sliceLeft, int sliceRight, int sliceTop, int sliceBottom)
        {
            var tex = TableArt.MenuTexture(menuTexName);
            if (tex == null) return;
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.unitySliceLeft = sliceLeft;
            el.style.unitySliceRight = sliceRight;
            el.style.unitySliceTop = sliceTop;
            el.style.unitySliceBottom = sliceBottom;
        }

        public static void ApplyMainPromptFrame(VisualElement el) =>
            ApplyNineSlice(el, "Frame_MainPrompt", 48, 48, 48, 48);

        public static void ApplyNameBannerFrame(VisualElement el)
        {
            ApplyNineSlice(el, "Frame_WaitingforPlayerBanner", 44, 44, 28, 28);
            el.style.unityBackgroundImageTintColor = new Color(0.92f, 0.72f, 0.46f);
        }

        public static void ApplyHeaderDefaultFrame(VisualElement el)
        {
            var tex = TableArt.MenuTexture("Frame_header_Default");
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
        }

        public static void ApplySubHeaderFrame(VisualElement el)
        {
            var tex = TableArt.MenuTexture("Frame_header_Sub");
            if (tex != null) el.style.backgroundImage = new StyleBackground(tex);
        }

        public static VisualElement Build(ILocalizationService text, int currentAvatar, Action<int> onSelect, Action onClose)
        {
            var overlay = new VisualElement { name = "avatar-picker-overlay" };
            overlay.AddToClassList("avatar-picker-overlay");

            var panel = new VisualElement();
            panel.AddToClassList("avatar-picker-panel");
            ApplyMainPromptFrame(panel);

            var tab = new VisualElement { pickingMode = PickingMode.Ignore };
            tab.AddToClassList("parchment-tab");
            ApplyHeaderDefaultFrame(tab);
            var tabLbl = new Label(text.Get("choose_avatar")) { pickingMode = PickingMode.Ignore };
            tabLbl.AddToClassList("parchment-tab-label");
            if (TableArt.TitleFont != null) tabLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            tab.Add(tabLbl);
            panel.Add(tab);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("avatar-picker-scroll");

            var grid = new VisualElement();
            grid.AddToClassList("avatar-picker-grid");

            var circleTex = TableArt.MenuTexture("Frame_IconCircleBase");
            var burstTex = TableArt.MenuTexture("icon_Starburst");

            for (int i = 0; i < ClientSeatState.AvatarCount; i++)
            {
                int avatar = i;
                bool selected = avatar == currentAvatar;

                var option = new Button(() =>
                {
                    GameAudio.Play(SoundEffect.UiClick);
                    onSelect?.Invoke(avatar);
                }) { name = "avatar-" + avatar };
                option.AddToClassList("avatar-picker-card");
                option.EnableInClassList("selected-avatar", selected);

                var stage = new VisualElement { pickingMode = PickingMode.Ignore };
                stage.AddToClassList("avatar-picker-stage");

                if (selected && burstTex != null)
                {
                    var burst = new VisualElement { pickingMode = PickingMode.Ignore };
                    burst.AddToClassList("avatar-picker-starburst");
                    burst.style.backgroundImage = new StyleBackground(burstTex);
                    burst.style.unityBackgroundImageTintColor = new Color(1f, 0.78f, 0.16f);
                    stage.Add(burst);
                }

                var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
                medallion.AddToClassList("avatar-medallion");
                if (circleTex != null)
                {
                    medallion.style.backgroundImage = new StyleBackground(circleTex);
                    medallion.style.unityBackgroundImageTintColor = MedallionTint(avatar);
                }
                else
                {
                    medallion.style.backgroundColor = MedallionTint(avatar);
                }

                var portrait = TableArt.Avatar(avatar);
                portrait.AddToClassList("avatar-picker-img");
                medallion.Add(portrait);
                stage.Add(medallion);
                option.Add(stage);

                var plank = new VisualElement { pickingMode = PickingMode.Ignore };
                plank.AddToClassList("seat-name-plank");
                plank.AddToClassList("avatar-picker-plank");
                ApplyNameBannerFrame(plank);
                var nameLabel = new Label(text.Get("avatar_" + avatar)) { pickingMode = PickingMode.Ignore };
                nameLabel.AddToClassList("seat-name-label");
                if (TableArt.TitleFont != null) nameLabel.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                plank.Add(nameLabel);
                option.Add(plank);

                grid.Add(option);
            }

            scroll.Add(grid);
            panel.Add(scroll);

            var footer = new VisualElement();
            footer.AddToClassList("avatar-picker-footer");
            var closeBtn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                onClose?.Invoke();
            }) { name = "avatar-picker-close", text = text.Get("inspect_close") };
            closeBtn.AddToClassList("munchkin-btn");
            closeBtn.AddToClassList("munchkin-btn-light");
            closeBtn.AddToClassList("munchkin-btn-compact");
            closeBtn.style.maxWidth = 220;
            var redBg = TableArt.MenuTexture("btn_Default_Red");
            if (redBg != null) closeBtn.style.backgroundImage = new StyleBackground(redBg);
            if (TableArt.TitleFont != null) closeBtn.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            footer.Add(closeBtn);
            panel.Add(footer);

            overlay.Add(panel);
            return overlay;
        }
    }
}
