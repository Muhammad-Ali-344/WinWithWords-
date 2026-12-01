using System;

namespace WinWithWords.Audio
{
    /// <summary>
    /// Persistent user audio preferences (Section 13 & 17: Music and SFX independently controllable).
    /// </summary>
    [Serializable]
    public sealed class SettingsData
    {
        public bool MusicEnabled { get; }
        public bool SfxEnabled { get; }
        public float MusicVolume { get; }
        public float SfxVolume { get; }

        public float EffectiveMusicVolume => MusicEnabled ? MusicVolume : 0f;
        public float EffectiveSfxVolume => SfxEnabled ? SfxVolume : 0f;

        public SettingsData(
            bool musicEnabled = true,
            bool sfxEnabled = true,
            float musicVolume = 0.75f,
            float sfxVolume = 0.85f)
        {
            MusicEnabled = musicEnabled;
            SfxEnabled = sfxEnabled;
            MusicVolume = Clamp01(musicVolume);
            SfxVolume = Clamp01(sfxVolume);
        }

        public static SettingsData CreateDefaults()
        {
            return new SettingsData();
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    public interface ISettingsStore
    {
        SettingsData Load();
        void Save(SettingsData data);
    }

    /// <summary>
    /// Deterministic in-memory store for EditMode/PlayMode automated tests (never pollutes PlayerPrefs).
    /// </summary>
    public sealed class InMemorySettingsStore : ISettingsStore
    {
        private SettingsData _stored;
        public int SaveCount { get; private set; }

        public InMemorySettingsStore(SettingsData initial = null)
        {
            _stored = initial ?? SettingsData.CreateDefaults();
        }

        public SettingsData Load()
        {
            return _stored ?? SettingsData.CreateDefaults();
        }

        public void Save(SettingsData data)
        {
            _stored = data ?? throw new ArgumentNullException(nameof(data));
            SaveCount++;
        }
    }
}
