using System;

namespace WinWithWords.Audio
{
    /// <summary>
    /// Pure C# settings manager providing independent Music & SFX controls with persistence and change events.
    /// </summary>
    public sealed class SettingsManager
    {
        private readonly ISettingsStore _store;

        public SettingsData Current { get; private set; }

        public event Action<SettingsData> SettingsChanged;

        public SettingsManager(ISettingsStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Current = _store.Load() ?? SettingsData.CreateDefaults();
        }

        public void SetMusicEnabled(bool enabled)
        {
            if (Current.MusicEnabled == enabled)
                return;

            ApplyAndSave(new SettingsData(enabled, Current.SfxEnabled, Current.MusicVolume, Current.SfxVolume));
        }

        public void SetSfxEnabled(bool enabled)
        {
            if (Current.SfxEnabled == enabled)
                return;

            ApplyAndSave(new SettingsData(Current.MusicEnabled, enabled, Current.MusicVolume, Current.SfxVolume));
        }

        public void SetMusicVolume(float volume)
        {
            var next = new SettingsData(Current.MusicEnabled, Current.SfxEnabled, volume, Current.SfxVolume);
            if (Math.Abs(Current.MusicVolume - next.MusicVolume) < 0.0001f)
                return;

            ApplyAndSave(next);
        }

        public void SetSfxVolume(float volume)
        {
            var next = new SettingsData(Current.MusicEnabled, Current.SfxEnabled, Current.MusicVolume, volume);
            if (Math.Abs(Current.SfxVolume - next.SfxVolume) < 0.0001f)
                return;

            ApplyAndSave(next);
        }

        public void ResetToDefaults()
        {
            ApplyAndSave(SettingsData.CreateDefaults());
        }

        private void ApplyAndSave(SettingsData next)
        {
            Current = next;
            _store.Save(Current);
            SettingsChanged?.Invoke(Current);
        }
    }
}
