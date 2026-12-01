using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace WinWithWords.Audio
{
    /// <summary>
    /// Decoupled audio contract so UI & Gameplay never depend directly on AudioSource components.
    /// </summary>
    public interface IAudioService
    {
        MusicTrackId CurrentMusicTrack { get; }
        SoundEffectId? LastPlayedSfx { get; }

        void PlayMusic(MusicTrackId track);
        void StopMusic();
        void PlaySfx(SoundEffectId effect);
    }

    /// <summary>
    /// Unity MonoBehaviour audio service supporting independent Music & SFX channels,
    /// optional AudioMixerGroups, and graceful silent operation before Phase 5 audio clips are imported.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour, IAudioService
    {
        [Serializable]
        public struct SfxClipEntry
        {
            public SoundEffectId Effect;
            public AudioClip Clip;
        }

        [Serializable]
        public struct MusicClipEntry
        {
            public MusicTrackId Track;
            public AudioClip Clip;
        }

        [Header("Optional AudioMixer Routing (Phase 5)")]
        [SerializeField] private AudioMixerGroup _musicMixerGroup = null;
        [SerializeField] private AudioMixerGroup _sfxMixerGroup = null;

        [Header("Optional Licensed / Original Clips (Phase 5)")]
        [SerializeField] private MusicClipEntry[] _musicClips = Array.Empty<MusicClipEntry>();
        [SerializeField] private SfxClipEntry[] _sfxClips = Array.Empty<SfxClipEntry>();

        private readonly Dictionary<MusicTrackId, AudioClip> _musicLookup = new Dictionary<MusicTrackId, AudioClip>();
        private readonly Dictionary<SoundEffectId, AudioClip> _sfxLookup = new Dictionary<SoundEffectId, AudioClip>();

        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private SettingsManager _settingsManager;

        public MusicTrackId CurrentMusicTrack { get; private set; }
        public SoundEffectId? LastPlayedSfx { get; private set; }

        public void Initialize(SettingsManager settingsManager)
        {
            DetachSettings();
            _settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));

            EnsureAudioSources();
            BuildClipLookups();

            _settingsManager.SettingsChanged += ApplySettings;
            ApplySettings(_settingsManager.Current);
        }

        public void PlayMusic(MusicTrackId track)
        {
            CurrentMusicTrack = track;
            if (track == MusicTrackId.None)
            {
                StopMusic();
                return;
            }

            EnsureAudioSources();
            if (_musicLookup.TryGetValue(track, out AudioClip clip) && clip != null)
            {
                if (_musicSource.clip != clip)
                {
                    _musicSource.clip = clip;
                    _musicSource.Play();
                }
                else if (!_musicSource.isPlaying)
                {
                    _musicSource.Play();
                }
            }
        }

        public void StopMusic()
        {
            CurrentMusicTrack = MusicTrackId.None;
            if (_musicSource != null && _musicSource.isPlaying)
                _musicSource.Stop();
        }

        public void PlaySfx(SoundEffectId effect)
        {
            LastPlayedSfx = effect;

            if (_settingsManager != null && !_settingsManager.Current.SfxEnabled)
                return;

            EnsureAudioSources();
            float vol = _settingsManager != null ? _settingsManager.Current.EffectiveSfxVolume : 0.85f;
            if (vol <= 0f)
                return;

            if (_sfxLookup.TryGetValue(effect, out AudioClip clip) && clip != null)
            {
                _sfxSource.PlayOneShot(clip, vol);
            }
        }

        private void OnDestroy()
        {
            DetachSettings();
        }

        private void DetachSettings()
        {
            if (_settingsManager != null)
            {
                _settingsManager.SettingsChanged -= ApplySettings;
                _settingsManager = null;
            }
        }

        private void ApplySettings(SettingsData data)
        {
            if (data == null)
                return;

            EnsureAudioSources();
            _musicSource.mute = !data.MusicEnabled;
            _musicSource.volume = data.EffectiveMusicVolume;
            _sfxSource.mute = !data.SfxEnabled;
            _sfxSource.volume = data.EffectiveSfxVolume;
        }

        private void EnsureAudioSources()
        {
            if (_musicSource == null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.playOnAwake = false;
                _musicSource.loop = true;
                _musicSource.outputAudioMixerGroup = _musicMixerGroup;
            }

            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.loop = false;
                _sfxSource.outputAudioMixerGroup = _sfxMixerGroup;
            }
        }

        private void BuildClipLookups()
        {
            _musicLookup.Clear();
            if (_musicClips != null)
            {
                for (int i = 0; i < _musicClips.Length; i++)
                {
                    if (_musicClips[i].Clip != null)
                        _musicLookup[_musicClips[i].Track] = _musicClips[i].Clip;
                }
            }

            _sfxLookup.Clear();
            if (_sfxClips != null)
            {
                for (int i = 0; i < _sfxClips.Length; i++)
                {
                    if (_sfxClips[i].Clip != null)
                        _sfxLookup[_sfxClips[i].Effect] = _sfxClips[i].Clip;
                }
            }
        }
    }
}
