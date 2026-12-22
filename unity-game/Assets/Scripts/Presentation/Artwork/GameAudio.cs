using System.Collections.Generic;
using UnityEngine;

namespace Munchkin.Presentation.Artwork
{
    public enum SoundEffect
    {
        UiClick,
        UiTab,
        CardHover,
        CardPlay,
        DoorKick,
        Equip,
        CombatStart,
        Victory,
        EscapeDice,
        BadStuff,
        TurnStart
    }

    public static class GameAudio
    {
        private static readonly Dictionary<SoundEffect, string> SfxPaths = new Dictionary<SoundEffect, string>
        {
            [SoundEffect.UiClick] = "Audio/sfx_ui_click",
            [SoundEffect.UiTab] = "Audio/sfx_ui_tab",
            [SoundEffect.CardHover] = "Audio/sfx_card_hover",
            [SoundEffect.CardPlay] = "Audio/sfx_card_play",
            [SoundEffect.DoorKick] = "Audio/sfx_door_kick",
            [SoundEffect.Equip] = "Audio/sfx_equip",
            [SoundEffect.CombatStart] = "Audio/sfx_combat_start",
            [SoundEffect.Victory] = "Audio/sfx_victory",
            [SoundEffect.EscapeDice] = "Audio/sfx_escape_dice",
            [SoundEffect.BadStuff] = "Audio/sfx_bad_stuff",
            [SoundEffect.TurnStart] = "Audio/sfx_turn_start"
        };

        private static GameObject _host;
        private static AudioSource _musicSource;
        private static AudioSource _ambientSource;
        private static AudioSource _sfxSource;
        private static AudioClip _musicClip;
        private static AudioClip _ambientClip;
        private static readonly Dictionary<SoundEffect, AudioClip> SfxClips = new Dictionary<SoundEffect, AudioClip>();
        private static float _lastHoverTime = -10f;

        public static bool IsInitialized => _host != null;
        public static bool HasAudioListener => Object.FindAnyObjectByType<AudioListener>() != null;
        public static int LoadedClipCount =>
            (_musicClip != null ? 1 : 0) + (_ambientClip != null ? 1 : 0) + SfxClips.Count;
        public static float MusicVolumeApplied => _musicSource != null ? _musicSource.volume : 0f;
        public static float AmbientVolumeApplied => _ambientSource != null ? _ambientSource.volume : 0f;

        public static void EnsureStarted()
        {
            if (!Application.isPlaying) return;
            if (_host == null)
            {
                _host = new GameObject("MunchkinAudioManager");
                Object.DontDestroyOnLoad(_host);

                if (Object.FindAnyObjectByType<AudioListener>() == null)
                    _host.AddComponent<AudioListener>();

                _musicSource = CreateSource(_host, loop: true);
                _ambientSource = CreateSource(_host, loop: true);
                _sfxSource = CreateSource(_host, loop: false);

                LoadClips();
                SyncVolumes();

                if (_musicClip != null)
                {
                    _musicSource.clip = _musicClip;
                    _musicSource.Play();
                }
                if (_ambientClip != null)
                {
                    _ambientSource.clip = _ambientClip;
                    _ambientSource.Play();
                }
            }
            else
            {
                if (Object.FindAnyObjectByType<AudioListener>() == null)
                    _host.AddComponent<AudioListener>();
                SyncVolumes();
            }
        }

        private static AudioSource CreateSource(GameObject host, bool loop)
        {
            var src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        private static void LoadClips()
        {
            _musicClip = Resources.Load<AudioClip>("Audio/bgm_tavern");
            _ambientClip = Resources.Load<AudioClip>("Audio/amb_tavern_hearth");
            SfxClips.Clear();
            foreach (var kv in SfxPaths)
            {
                var clip = Resources.Load<AudioClip>(kv.Value);
                if (clip != null) SfxClips[kv.Key] = clip;
            }
        }

        public static void SyncVolumes()
        {
            AudioListener.volume = GameSettings.EffectiveMasterVolume;
            if (_musicSource != null)
                _musicSource.volume = GameSettings.MusicMuted ? 0f : GameSettings.MusicVolume;
            if (_ambientSource != null)
                _ambientSource.volume = GameSettings.AmbientMuted ? 0f : GameSettings.AmbientVolume;
            if (_sfxSource != null)
                _sfxSource.volume = GameSettings.SfxMuted ? 0f : GameSettings.SfxVolume;
        }

        public static void Play(SoundEffect effect)
        {
            if (!Application.isPlaying) return;
            EnsureStarted();
            if (_sfxSource == null) return;
            if (GameSettings.MasterMuted || GameSettings.SfxMuted || GameSettings.SfxVolume <= 0.001f) return;

            if (effect == SoundEffect.CardHover)
            {
                float now = Time.unscaledTime;
                if (now - _lastHoverTime < 0.09f) return;
                _lastHoverTime = now;
            }

            if (SfxClips.TryGetValue(effect, out var clip) && clip != null)
                _sfxSource.PlayOneShot(clip, 1f);
        }
    }
}
