using System;
using UnityEngine;

namespace Munchkin.Presentation.Artwork
{
    public static class GameSettings
    {
        public static readonly (int Width, int Height, string Label)[] Resolutions =
        {
            (1920, 1080, "1920 x 1080"),
            (1600, 900, "1600 x 900"),
            (1280, 720, "1280 x 720")
        };

        public static readonly int[] FpsOptions = { 60, 120, 0 };

        public static event Action Changed;

        private const string KeyMasterVol = "mpc_master_vol";
        private const string KeyMasterMute = "mpc_muted";
        private const string KeyMusicVol = "mpc_music_vol";
        private const string KeyMusicMute = "mpc_music_muted";
        private const string KeyAmbientVol = "mpc_ambient_vol";
        private const string KeyAmbientMute = "mpc_ambient_muted";
        private const string KeySfxVol = "mpc_sfx_vol";
        private const string KeySfxMute = "mpc_sfx_muted";

        private const string KeyWindowed = "mpc_windowed";
        private const string KeyFullScreenLegacy = "mpc_fullscreen";
        private const string KeyVSync = "mpc_vsync";
        private const string KeyQualityIdx = "mpc_quality_idx";
        private const string KeyResIdx = "mpc_res_idx";
        private const string KeyFps = "mpc_fps";

        private const string KeyShowHoverPreview = "mpc_show_hover_preview";
        private const string KeyShowHints = "mpc_show_hints";
        private const string KeyFastAnimations = "mpc_fast_animations";
        private const string KeyConfirmActions = "mpc_confirm_actions";

        // --- Audio (4 channels + per-channel mute) ---
        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, 0.55f));
            set => PlayerPrefs.SetFloat(KeyMasterVol, Mathf.Clamp01(value));
        }

        public static bool MasterMuted
        {
            get => PlayerPrefs.GetInt(KeyMasterMute, 0) != 0;
            set => PlayerPrefs.SetInt(KeyMasterMute, value ? 1 : 0);
        }

        public static bool Muted
        {
            get => MasterMuted;
            set => MasterMuted = value;
        }

        public static float MusicVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.25f));
            set => PlayerPrefs.SetFloat(KeyMusicVol, Mathf.Clamp01(value));
        }

        public static bool MusicMuted
        {
            get => PlayerPrefs.GetInt(KeyMusicMute, 0) != 0;
            set => PlayerPrefs.SetInt(KeyMusicMute, value ? 1 : 0);
        }

        public static float AmbientVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbientVol, 0.25f));
            set => PlayerPrefs.SetFloat(KeyAmbientVol, Mathf.Clamp01(value));
        }

        public static bool AmbientMuted
        {
            get => PlayerPrefs.GetInt(KeyAmbientMute, 0) != 0;
            set => PlayerPrefs.SetInt(KeyAmbientMute, value ? 1 : 0);
        }

        public static float SfxVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, 0.25f));
            set => PlayerPrefs.SetFloat(KeySfxVol, Mathf.Clamp01(value));
        }

        public static bool SfxMuted
        {
            get => PlayerPrefs.GetInt(KeySfxMute, 0) != 0;
            set => PlayerPrefs.SetInt(KeySfxMute, value ? 1 : 0);
        }

        public static float EffectiveMasterVolume => MasterMuted ? 0f : MasterVolume;
        public static float EffectiveMusicVolume => (MasterMuted || MusicMuted) ? 0f : MasterVolume * MusicVolume;
        public static float EffectiveAmbientVolume => (MasterMuted || AmbientMuted) ? 0f : MasterVolume * AmbientVolume;
        public static float EffectiveSfxVolume => (MasterMuted || SfxMuted) ? 0f : MasterVolume * SfxVolume;

        // --- Video ---
        public static bool Windowed
        {
            get
            {
                if (PlayerPrefs.HasKey(KeyWindowed))
                    return PlayerPrefs.GetInt(KeyWindowed, 0) != 0;
                return PlayerPrefs.GetInt(KeyFullScreenLegacy, 1) == 0;
            }
            set
            {
                PlayerPrefs.SetInt(KeyWindowed, value ? 1 : 0);
                PlayerPrefs.SetInt(KeyFullScreenLegacy, value ? 0 : 1);
            }
        }

        public static bool FullScreen
        {
            get => !Windowed;
            set => Windowed = !value;
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(KeyVSync, 1) != 0;
            set => PlayerPrefs.SetInt(KeyVSync, value ? 1 : 0);
        }

        public static int QualityIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyQualityIdx, 2), 0, 3);
            set => PlayerPrefs.SetInt(KeyQualityIdx, Mathf.Clamp(value, 0, 3));
        }

        public static int ResolutionIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(KeyResIdx, 0), 0, Resolutions.Length - 1);
            set => PlayerPrefs.SetInt(KeyResIdx, Mathf.Clamp(value, 0, Resolutions.Length - 1));
        }

        public static int FpsLimit
        {
            get => PlayerPrefs.GetInt(KeyFps, 60);
            set => PlayerPrefs.SetInt(KeyFps, value);
        }

        // --- General & Gameplay ---
        public static bool ShowHoverPreview
        {
            get => PlayerPrefs.GetInt(KeyShowHoverPreview, 1) != 0;
            set => PlayerPrefs.SetInt(KeyShowHoverPreview, value ? 1 : 0);
        }

        public static bool ShowHints
        {
            get => PlayerPrefs.GetInt(KeyShowHints, 1) != 0;
            set => PlayerPrefs.SetInt(KeyShowHints, value ? 1 : 0);
        }

        public static bool FastAnimations
        {
            get => PlayerPrefs.GetInt(KeyFastAnimations, 0) != 0;
            set => PlayerPrefs.SetInt(KeyFastAnimations, value ? 1 : 0);
        }

        public static bool ConfirmActions
        {
            get => PlayerPrefs.GetInt(KeyConfirmActions, 1) != 0;
            set => PlayerPrefs.SetInt(KeyConfirmActions, value ? 1 : 0);
        }

        public static void ApplyAudio()
        {
            AudioListener.volume = EffectiveMasterVolume;
            GameAudio.SyncVolumes();
        }

        public static void ApplyVideo()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            if (QualitySettings.names != null && QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(QualityIndex, 0, QualitySettings.names.Length - 1), true);
            Application.targetFrameRate = FpsLimit > 0 ? FpsLimit : -1;
            var res = Resolutions[ResolutionIndex];
            var mode = Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            Screen.SetResolution(res.Width, res.Height, mode);
        }

        public static void SaveAndApply()
        {
            PlayerPrefs.Save();
            ApplyAudio();
            ApplyVideo();
            Changed?.Invoke();
        }

        public static void NotifyChanged()
        {
            Changed?.Invoke();
        }

        public static void ResetDefaults()
        {
            MasterVolume = 0.55f;
            MasterMuted = false;
            MusicVolume = 0.25f;
            MusicMuted = false;
            AmbientVolume = 0.25f;
            AmbientMuted = false;
            SfxVolume = 0.25f;
            SfxMuted = false;
            Windowed = false;
            VSync = true;
            QualityIndex = 2;
            ResolutionIndex = 0;
            FpsLimit = 60;
            ShowHoverPreview = true;
            ShowHints = true;
            FastAnimations = false;
            ConfirmActions = true;
            SaveAndApply();
        }
    }
}
