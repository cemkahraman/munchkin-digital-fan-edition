using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Artwork
{
    public static class SettingsModal
    {
        private static readonly Color SlateBg = new Color(0.333f, 0.431f, 0.439f);
        private static readonly Color SlateBorder = new Color(0.07f, 0.055f, 0.047f);
        private static readonly Color BannerTint = new Color(0.61f, 0.74f, 0.75f);
        private static readonly Color DarkInk = new Color(0.08f, 0.07f, 0.06f);
        private static readonly Color CreamText = new Color(0.99f, 0.94f, 0.84f);
        private static readonly Color ActiveTabTint = Color.white;
        private static readonly Color InactiveTabTint = new Color(0.74f, 0.66f, 0.58f);
        private static readonly Color OrangeFill = new Color(0.84f, 0.48f, 0.16f);

        private static void ApplyFont(TextElement el)
        {
            if (TableArt.TitleFont != null)
                el.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
        }

        private static VisualElement BrushBanner(string labelText, float minWidth = 280f, float height = 42f, float fontSize = 22f)
        {
            var banner = new VisualElement { pickingMode = PickingMode.Ignore };
            banner.style.minWidth = minWidth;
            banner.style.height = height;
            banner.style.paddingLeft = 22;
            banner.style.paddingRight = 22;
            banner.style.alignItems = Align.Center;
            banner.style.justifyContent = Justify.Center;
            var tex = TableArt.MenuTexture("Frame_SmallBanner");
            if (tex != null)
            {
                banner.style.backgroundImage = new StyleBackground(tex);
                banner.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                banner.style.unityBackgroundImageTintColor = BannerTint;
            }
            else
            {
                banner.style.backgroundColor = BannerTint;
            }
            var lbl = new Label(labelText) { pickingMode = PickingMode.Ignore };
            ApplyFont(lbl);
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = DarkInk;
            banner.Add(lbl);
            return banner;
        }

        private static Toggle HandCheckbox(string name, bool initial, Action<bool> onChanged)
        {
            var toggle = new Toggle { name = name, value = initial };
            toggle.style.width = 44;
            toggle.style.height = 44;
            toggle.style.flexShrink = 0;
            toggle.style.marginLeft = 0;
            toggle.style.marginRight = 8;
            toggle.style.alignItems = Align.Center;
            toggle.style.justifyContent = Justify.Center;

            // Hide default checkmark graphic cleanly inside UI Toolkit Toggle and layer hand-drawn sprites
            var visualBox = new VisualElement { pickingMode = PickingMode.Ignore };
            visualBox.style.position = Position.Absolute;
            visualBox.style.left = 0;
            visualBox.style.right = 0;
            visualBox.style.top = 0;
            visualBox.style.bottom = 0;
            visualBox.style.alignItems = Align.Center;
            visualBox.style.justifyContent = Justify.Center;
            var backerTex = TableArt.MenuTexture("Icon_Checkbox_Backer");
            if (backerTex != null)
            {
                visualBox.style.backgroundImage = new StyleBackground(backerTex);
                visualBox.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            else
            {
                visualBox.style.backgroundColor = new Color(0.22f, 0.28f, 0.29f);
                visualBox.style.borderTopWidth = 2;
                visualBox.style.borderBottomWidth = 2;
                visualBox.style.borderLeftWidth = 2;
                visualBox.style.borderRightWidth = 2;
                visualBox.style.borderTopColor = SlateBorder;
                visualBox.style.borderBottomColor = SlateBorder;
                visualBox.style.borderLeftColor = SlateBorder;
                visualBox.style.borderRightColor = SlateBorder;
            }

            var mark = new Image
            {
                image = TableArt.MenuTexture("Icon_Checkmark"),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            mark.style.width = 30;
            mark.style.height = 30;
            mark.style.display = initial ? DisplayStyle.Flex : DisplayStyle.None;
            visualBox.Add(mark);
            toggle.Add(visualBox);

            // Hide built-in input element visually while keeping click/keyboard accessibility
            var input = toggle.Q(className: "unity-toggle__input");
            if (input != null) input.style.opacity = 0f;

            toggle.RegisterValueChangedCallback(evt =>
            {
                mark.style.display = evt.newValue ? DisplayStyle.Flex : DisplayStyle.None;
                GameAudio.Play(SoundEffect.UiClick);
                onChanged?.Invoke(evt.newValue);
            });
            return toggle;
        }

        private static VisualElement AudioRow(
            string sliderName, string muteName, string labelText,
            float initialVol, bool initialMuted,
            Action<float> onVolChanged, Action<bool> onMuteChanged,
            out Slider outSlider, out Toggle outMute, out Action refreshVisual)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginTop = 10;
            row.style.marginBottom = 10;

            var muteToggle = HandCheckbox(muteName, initialMuted, onMuteChanged);
            row.Add(muteToggle);

            var muteIcon = new Image
            {
                image = TableArt.MenuTexture("Icon_Mute"),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            muteIcon.style.width = 62;
            muteIcon.style.height = 56;
            muteIcon.style.flexShrink = 0;
            muteIcon.style.marginRight = 14;
            row.Add(muteIcon);

            var centerCol = new VisualElement();
            centerCol.style.flexGrow = 1;
            centerCol.style.alignItems = Align.Center;
            centerCol.style.justifyContent = Justify.Center;
            centerCol.Add(BrushBanner(labelText, minWidth: 420f, height: 40f, fontSize: 21f));

            var sliderHost = new VisualElement();
            sliderHost.style.width = new Length(100, LengthUnit.Percent);
            sliderHost.style.height = 40;
            sliderHost.style.marginTop = 6;
            sliderHost.style.justifyContent = Justify.Center;

            // Track background
            var trackBg = new VisualElement { pickingMode = PickingMode.Ignore };
            trackBg.style.position = Position.Absolute;
            trackBg.style.left = 8;
            trackBg.style.right = 8;
            trackBg.style.height = 10;
            var trackTex = TableArt.MenuTexture("Slider_Slider");
            if (trackTex != null)
            {
                trackBg.style.backgroundImage = new StyleBackground(trackTex);
                trackBg.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            else
            {
                trackBg.style.backgroundColor = new Color(0.11f, 0.13f, 0.13f);
            }
            sliderHost.Add(trackBg);

            // Fill bar
            var fillBar = new VisualElement { pickingMode = PickingMode.Ignore };
            fillBar.style.position = Position.Absolute;
            fillBar.style.left = 8;
            fillBar.style.height = 10;
            fillBar.style.width = new Length(initialVol * 96f, LengthUnit.Percent);
            var fillTex = TableArt.MenuTexture("Slider_Slider_Fill");
            if (fillTex != null)
            {
                fillBar.style.backgroundImage = new StyleBackground(fillTex);
                fillBar.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                fillBar.style.unityBackgroundImageTintColor = OrangeFill;
            }
            else
            {
                fillBar.style.backgroundColor = OrangeFill;
            }
            sliderHost.Add(fillBar);

            // Native interactive Slider layered cleanly on top
            var slider = new Slider(0f, 100f) { name = sliderName, value = initialVol * 100f };
            slider.style.width = new Length(100, LengthUnit.Percent);
            slider.style.height = 38;
            slider.style.marginLeft = 0;
            slider.style.marginRight = 0;
            slider.style.marginTop = 0;
            slider.style.marginBottom = 0;
            var dragger = slider.Q(className: "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.width = 22;
                dragger.style.height = 38;
                dragger.style.marginTop = -19;
                dragger.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                dragger.style.borderTopWidth = 0;
                dragger.style.borderBottomWidth = 0;
                dragger.style.borderLeftWidth = 0;
                dragger.style.borderRightWidth = 0;
                var handleTex = TableArt.MenuTexture("Slider_Handle");
                if (handleTex != null)
                {
                    dragger.style.backgroundImage = new StyleBackground(handleTex);
                    dragger.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    dragger.style.unityBackgroundImageTintColor = OrangeFill;
                }
                else
                {
                    dragger.style.backgroundColor = OrangeFill;
                }
            }
            var tracker = slider.Q(className: "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.opacity = 0f;
            }

            Action syncFill = () =>
            {
                float ratio = Mathf.Clamp01(slider.value / 100f);
                fillBar.style.width = new Length(ratio * 96f, LengthUnit.Percent);
            };
            slider.RegisterValueChangedCallback(evt =>
            {
                syncFill();
                onVolChanged?.Invoke(evt.newValue / 100f);
            });

            sliderHost.Add(slider);
            centerCol.Add(sliderHost);
            row.Add(centerCol);

            var soundIcon = new Image
            {
                image = TableArt.MenuTexture("Icon_Help_Sound"),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            soundIcon.style.width = 66;
            soundIcon.style.height = 58;
            soundIcon.style.flexShrink = 0;
            soundIcon.style.marginLeft = 14;
            row.Add(soundIcon);

            outSlider = slider;
            outMute = muteToggle;
            refreshVisual = syncFill;
            return row;
        }

        private static VisualElement StyledDropdownBlock(string labelText, string name, List<string> choices, int index, Action<int> onChanged, out DropdownField outDropdown)
        {
            var block = new VisualElement();
            block.style.alignItems = Align.Center;
            block.style.marginTop = 18;
            block.style.marginBottom = 8;
            block.Add(BrushBanner(labelText, minWidth: 360f, height: 42f, fontSize: 22f));

            var frame = new VisualElement();
            frame.style.width = 360;
            frame.style.height = 54;
            frame.style.marginTop = 8;
            frame.style.paddingLeft = 14;
            frame.style.paddingRight = 14;
            frame.style.justifyContent = Justify.Center;
            var inputTex = TableArt.MenuTexture("Frame_Inputfield_Default");
            if (inputTex != null)
            {
                frame.style.backgroundImage = new StyleBackground(inputTex);
                frame.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                frame.style.unityBackgroundImageTintColor = new Color(0.28f, 0.34f, 0.35f);
            }
            else
            {
                frame.style.backgroundColor = new Color(0.22f, 0.27f, 0.28f);
                frame.style.borderTopWidth = 2;
                frame.style.borderBottomWidth = 2;
                frame.style.borderLeftWidth = 2;
                frame.style.borderRightWidth = 2;
                frame.style.borderTopColor = SlateBorder;
                frame.style.borderBottomColor = SlateBorder;
                frame.style.borderLeftColor = SlateBorder;
                frame.style.borderRightColor = SlateBorder;
            }

            var dd = new DropdownField(choices, Mathf.Clamp(index, 0, Math.Max(0, choices.Count - 1))) { name = name };
            dd.style.fontSize = 21;
            dd.style.marginTop = 0;
            dd.style.marginBottom = 0;
            dd.style.marginLeft = 0;
            dd.style.marginRight = 0;
            dd.style.width = new Length(100, LengthUnit.Percent);
            dd.RegisterValueChangedCallback(_ => onChanged?.Invoke(dd.index));
            frame.Add(dd);
            block.Add(frame);
            outDropdown = dd;
            return block;
        }

        private static VisualElement CheckboxBannerRow(string name, string labelText, bool initial, Action<bool> onChanged, out Toggle outToggle)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 10;
            row.style.marginBottom = 10;
            var toggle = HandCheckbox(name, initial, onChanged);
            row.Add(toggle);
            row.Add(BrushBanner(labelText, minWidth: 250f, height: 42f, fontSize: 21f));
            outToggle = toggle;
            return row;
        }

        private static Button TabButton(string name, string labelText, string texName, Action click)
        {
            var btn = new Button(click) { name = name, text = labelText };
            ApplyFont(btn);
            btn.style.flexGrow = 1;
            btn.style.height = 68;
            btn.style.marginLeft = 0;
            btn.style.marginRight = 0;
            btn.style.marginTop = 0;
            btn.style.marginBottom = -6;
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.fontSize = 28;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = CreamText;
            btn.style.textShadow = new TextShadow { offset = new Vector2(1, 2), blurRadius = 3, color = Color.black };
            btn.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            var tex = TableArt.MenuTexture(texName);
            if (tex != null)
            {
                btn.style.backgroundImage = new StyleBackground(tex);
                btn.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            return btn;
        }

        private static Button ModalButton(string name, string labelText, string bgTexName, bool lightText, Action click)
        {
            var btn = new Button(click) { name = name, text = labelText };
            ApplyFont(btn);
            btn.style.minWidth = 170;
            btn.style.minHeight = 52;
            btn.style.marginLeft = 8;
            btn.style.marginRight = 8;
            btn.style.paddingLeft = 18;
            btn.style.paddingRight = 18;
            btn.style.fontSize = 21;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.color = lightText ? new Color(1f, 0.965f, 0.886f) : DarkInk;
            btn.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            var bg = TableArt.MenuTexture(bgTexName);
            if (bg != null)
            {
                btn.style.backgroundImage = new StyleBackground(bg);
                btn.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            return btn;
        }

        public static VisualElement Build(ILocalizationService text, Action onClose, int initialTab = 3)
        {
            var overlay = new VisualElement { name = "settings-overlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.055f, 0.035f, 0.027f, 0.84f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;

            var shell = new VisualElement { name = "settings-panel" };
            shell.style.width = 960;
            shell.style.maxWidth = new Length(94, LengthUnit.Percent);
            shell.style.flexDirection = FlexDirection.Column;
            shell.style.alignItems = Align.Stretch;

            var statusLabel = new Label { name = "settings-status" };
            statusLabel.style.fontSize = 16;
            statusLabel.style.color = new Color(0.95f, 0.98f, 0.65f);
            statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            statusLabel.style.minHeight = 22;
            statusLabel.style.marginTop = 8;

            // --- Tab Bar ---
            var tabBar = new VisualElement { name = "settings-tabs" };
            tabBar.style.flexDirection = FlexDirection.Row;
            tabBar.style.alignItems = Align.FlexEnd;
            tabBar.style.paddingLeft = 10;
            tabBar.style.paddingRight = 10;

            // --- Body Panel ---
            var body = new VisualElement { name = "settings-body" };
            body.style.backgroundColor = SlateBg;
            body.style.borderTopWidth = 4;
            body.style.borderBottomWidth = 4;
            body.style.borderLeftWidth = 4;
            body.style.borderRightWidth = 4;
            body.style.borderTopColor = SlateBorder;
            body.style.borderBottomColor = SlateBorder;
            body.style.borderLeftColor = SlateBorder;
            body.style.borderRightColor = SlateBorder;
            body.style.borderTopLeftRadius = 6;
            body.style.borderTopRightRadius = 6;
            body.style.borderBottomLeftRadius = 6;
            body.style.borderBottomRightRadius = 6;
            body.style.paddingTop = 28;
            body.style.paddingBottom = 22;
            body.style.paddingLeft = 42;
            body.style.paddingRight = 42;
            body.style.minHeight = 520;
            body.style.flexDirection = FlexDirection.Column;
            body.style.justifyContent = Justify.SpaceBetween;

            // --- 1. General Page ---
            var generalPage = new VisualElement { name = "settings-page-general" };
            generalPage.style.flexDirection = FlexDirection.Column;
            generalPage.style.alignItems = Align.Center;
            generalPage.style.paddingTop = 18;
            generalPage.Add(StyledDropdownBlock(
                text.Get("settings_language"), "settings-language",
                new List<string> { text.Get("settings_lang_tr") }, 0, _ => statusLabel.text = string.Empty, out _));
            generalPage.Add(CheckboxBannerRow("settings-hover-preview", text.Get("settings_hover_preview"), GameSettings.ShowHoverPreview, v =>
            {
                GameSettings.ShowHoverPreview = v;
                GameSettings.NotifyChanged();
                statusLabel.text = string.Empty;
            }, out var hoverToggle));
            generalPage.Add(CheckboxBannerRow("settings-show-hints", text.Get("settings_show_hints"), GameSettings.ShowHints, v =>
            {
                GameSettings.ShowHints = v;
                GameSettings.NotifyChanged();
                statusLabel.text = string.Empty;
            }, out var hintsToggle));

            // --- 2. Gameplay Page ---
            var gameplayPage = new VisualElement { name = "settings-page-gameplay" };
            gameplayPage.style.flexDirection = FlexDirection.Column;
            gameplayPage.style.alignItems = Align.Center;
            gameplayPage.style.paddingTop = 18;
            gameplayPage.Add(CheckboxBannerRow("settings-fast-anim", text.Get("settings_fast_anim"), GameSettings.FastAnimations, v =>
            {
                GameSettings.FastAnimations = v;
                GameSettings.NotifyChanged();
                statusLabel.text = string.Empty;
            }, out var fastAnimToggle));
            gameplayPage.Add(CheckboxBannerRow("settings-confirm-actions", text.Get("settings_confirm_actions"), GameSettings.ConfirmActions, v =>
            {
                GameSettings.ConfirmActions = v;
                GameSettings.NotifyChanged();
                statusLabel.text = string.Empty;
            }, out var confirmToggle));
            var fpsChoices = GameSettings.FpsOptions.Select(f => f > 0 ? f + " FPS" : text.Get("settings_fps_unlimited")).ToList();
            int fpsIdx = Array.IndexOf(GameSettings.FpsOptions, GameSettings.FpsLimit);
            if (fpsIdx < 0) fpsIdx = 0;
            gameplayPage.Add(StyledDropdownBlock(text.Get("settings_fps"), "settings-fps", fpsChoices, fpsIdx, _ => statusLabel.text = string.Empty, out var fpsDropdown));

            // --- 3. Video Page (matches screenshot #2) ---
            var videoPage = new VisualElement { name = "settings-page-video" };
            videoPage.style.flexDirection = FlexDirection.Column;
            videoPage.style.alignItems = Align.Center;
            videoPage.style.paddingTop = 24;

            var videoTopRow = new VisualElement();
            videoTopRow.style.flexDirection = FlexDirection.Row;
            videoTopRow.style.justifyContent = Justify.SpaceAround;
            videoTopRow.style.width = new Length(100, LengthUnit.Percent);
            videoTopRow.style.marginBottom = 18;
            videoTopRow.Add(CheckboxBannerRow("settings-windowed", text.Get("settings_windowed"), GameSettings.Windowed, _ => statusLabel.text = string.Empty, out var windowedToggle));
            videoTopRow.Add(CheckboxBannerRow("settings-vsync", text.Get("settings_vsync_short"), GameSettings.VSync, _ => statusLabel.text = string.Empty, out var vsyncToggle));
            videoPage.Add(videoTopRow);

            var qualityChoices = new List<string>
            {
                text.Get("settings_quality_low"),
                text.Get("settings_quality_medium"),
                text.Get("settings_quality_high"),
                text.Get("settings_quality_ultra")
            };
            videoPage.Add(StyledDropdownBlock(text.Get("settings_quality"), "settings-quality", qualityChoices, GameSettings.QualityIndex, _ => statusLabel.text = string.Empty, out var qualityDropdown));

            var resChoices = GameSettings.Resolutions.Select(r => r.Label).ToList();
            videoPage.Add(StyledDropdownBlock(text.Get("settings_resolution"), "settings-resolution", resChoices, GameSettings.ResolutionIndex, _ => statusLabel.text = string.Empty, out var resDropdown));

            // --- 4. Audio Page (matches screenshot #1) ---
            var audioPage = new VisualElement { name = "settings-page-audio" };
            audioPage.style.flexDirection = FlexDirection.Column;
            audioPage.style.justifyContent = Justify.Center;
            audioPage.style.paddingTop = 6;

            audioPage.Add(AudioRow("settings-master-vol", "settings-master-mute", text.Get("settings_master_vol"),
                GameSettings.MasterVolume, GameSettings.MasterMuted,
                v => { GameSettings.MasterVolume = v; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                m => { GameSettings.MasterMuted = m; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                out var masterSlider, out var masterMute, out var refreshMaster));

            audioPage.Add(AudioRow("settings-music-vol", "settings-music-mute", text.Get("settings_music_level"),
                GameSettings.MusicVolume, GameSettings.MusicMuted,
                v => { GameSettings.MusicVolume = v; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                m => { GameSettings.MusicMuted = m; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                out var musicSlider, out var musicMute, out var refreshMusic));

            audioPage.Add(AudioRow("settings-ambient-vol", "settings-ambient-mute", text.Get("settings_ambient_vol"),
                GameSettings.AmbientVolume, GameSettings.AmbientMuted,
                v => { GameSettings.AmbientVolume = v; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                m => { GameSettings.AmbientMuted = m; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                out var ambientSlider, out var ambientMute, out var refreshAmbient));

            audioPage.Add(AudioRow("settings-sfx-vol", "settings-sfx-mute", text.Get("settings_sfx_level"),
                GameSettings.SfxVolume, GameSettings.SfxMuted,
                v => { GameSettings.SfxVolume = v; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                m => { GameSettings.SfxMuted = m; GameSettings.ApplyAudio(); statusLabel.text = string.Empty; },
                out var sfxSlider, out var sfxMute, out var refreshSfx));

            var pages = new[] { generalPage, gameplayPage, videoPage, audioPage };
            Button[] tabButtons = new Button[4];

            void SelectTab(int activeIdx)
            {
                for (int i = 0; i < pages.Length; i++)
                {
                    bool active = i == activeIdx;
                    pages[i].style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                    tabButtons[i].style.unityBackgroundImageTintColor = active ? ActiveTabTint : InactiveTabTint;
                    tabButtons[i].style.translate = new Translate(0, active ? 3 : 0);
                }
            }

            tabButtons[0] = TabButton("settings-tab-general", text.Get("settings_tab_general"), "btn_MenuTab_01", () => { GameAudio.Play(SoundEffect.UiTab); SelectTab(0); });
            tabButtons[1] = TabButton("settings-tab-gameplay", text.Get("settings_tab_gameplay"), "btn_MenuTab_02", () => { GameAudio.Play(SoundEffect.UiTab); SelectTab(1); });
            tabButtons[2] = TabButton("settings-tab-video", text.Get("settings_tab_video"), "btn_MenuTab_03", () => { GameAudio.Play(SoundEffect.UiTab); SelectTab(2); });
            tabButtons[3] = TabButton("settings-tab-audio", text.Get("settings_tab_audio"), "btn_MenuTab_04", () => { GameAudio.Play(SoundEffect.UiTab); SelectTab(3); });
            foreach (var tb in tabButtons) tabBar.Add(tb);

            var contentWrap = new VisualElement();
            contentWrap.style.flexGrow = 1;
            foreach (var p in pages) contentWrap.Add(p);
            body.Add(contentWrap);

            // --- Footer ---
            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Column;
            footer.style.alignItems = Align.Center;
            footer.Add(statusLabel);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.Center;
            buttons.style.marginTop = 6;

            buttons.Add(ModalButton("settings-apply", text.Get("settings_apply"), "btn_Default_Green_Large", false, () =>
            {
                GameSettings.MasterVolume = masterSlider.value / 100f;
                GameSettings.MasterMuted = masterMute.value;
                GameSettings.MusicVolume = musicSlider.value / 100f;
                GameSettings.MusicMuted = musicMute.value;
                GameSettings.AmbientVolume = ambientSlider.value / 100f;
                GameSettings.AmbientMuted = ambientMute.value;
                GameSettings.SfxVolume = sfxSlider.value / 100f;
                GameSettings.SfxMuted = sfxMute.value;
                GameSettings.Windowed = windowedToggle.value;
                GameSettings.VSync = vsyncToggle.value;
                GameSettings.QualityIndex = qualityDropdown.index;
                GameSettings.ResolutionIndex = resDropdown.index;
                int selFps = Mathf.Clamp(fpsDropdown.index, 0, GameSettings.FpsOptions.Length - 1);
                GameSettings.FpsLimit = GameSettings.FpsOptions[selFps];
                GameSettings.ShowHoverPreview = hoverToggle.value;
                GameSettings.ShowHints = hintsToggle.value;
                GameSettings.FastAnimations = fastAnimToggle.value;
                GameSettings.ConfirmActions = confirmToggle.value;
                GameSettings.SaveAndApply();
                GameAudio.Play(SoundEffect.UiClick);
                statusLabel.text = text.Get("settings_saved");
            }));

            buttons.Add(ModalButton("settings-defaults", text.Get("settings_defaults"), "btn_Default_Gold_Large", false, () =>
            {
                GameSettings.ResetDefaults();
                GameAudio.Play(SoundEffect.UiClick);
                masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume * 100f); refreshMaster();
                masterMute.SetValueWithoutNotify(GameSettings.MasterMuted);
                musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume * 100f); refreshMusic();
                musicMute.SetValueWithoutNotify(GameSettings.MusicMuted);
                ambientSlider.SetValueWithoutNotify(GameSettings.AmbientVolume * 100f); refreshAmbient();
                ambientMute.SetValueWithoutNotify(GameSettings.AmbientMuted);
                sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume * 100f); refreshSfx();
                sfxMute.SetValueWithoutNotify(GameSettings.SfxMuted);
                windowedToggle.SetValueWithoutNotify(GameSettings.Windowed);
                vsyncToggle.SetValueWithoutNotify(GameSettings.VSync);
                qualityDropdown.index = GameSettings.QualityIndex;
                resDropdown.index = GameSettings.ResolutionIndex;
                fpsDropdown.index = 0;
                hoverToggle.SetValueWithoutNotify(GameSettings.ShowHoverPreview);
                hintsToggle.SetValueWithoutNotify(GameSettings.ShowHints);
                fastAnimToggle.SetValueWithoutNotify(GameSettings.FastAnimations);
                confirmToggle.SetValueWithoutNotify(GameSettings.ConfirmActions);
                statusLabel.text = text.Get("settings_saved");
            }));

            buttons.Add(ModalButton("settings-close", text.Get("inspect_close"), "btn_Default_Red", true, () =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                onClose?.Invoke();
            }));
            footer.Add(buttons);
            body.Add(footer);

            shell.Add(tabBar);
            shell.Add(body);
            overlay.Add(shell);

            SelectTab(Mathf.Clamp(initialTab, 0, pages.Length - 1));
            return overlay;
        }
    }
}
