using UnityEngine;

namespace WinWithWords.Audio
{
    /// <summary>
    /// Unity PlayerPrefs persistence for non-authoritative local audio preferences ONLY.
    /// Per Section 19, PlayerPrefs is NEVER used for competitive scores, timing, or match authority.
    /// </summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        private const string KeyMusicEnabled = "WWW_Settings_MusicEnabled";
        private const string KeySfxEnabled = "WWW_Settings_SfxEnabled";
        private const string KeyMusicVolume = "WWW_Settings_MusicVolume";
        private const string KeySfxVolume = "WWW_Settings_SfxVolume";

        public SettingsData Load()
        {
            SettingsData defaults = SettingsData.CreateDefaults();
            bool musicEnabled = PlayerPrefs.GetInt(KeyMusicEnabled, defaults.MusicEnabled ? 1 : 0) != 0;
            bool sfxEnabled = PlayerPrefs.GetInt(KeySfxEnabled, defaults.SfxEnabled ? 1 : 0) != 0;
            float musicVolume = PlayerPrefs.GetFloat(KeyMusicVolume, defaults.MusicVolume);
            float sfxVolume = PlayerPrefs.GetFloat(KeySfxVolume, defaults.SfxVolume);
            return new SettingsData(musicEnabled, sfxEnabled, musicVolume, sfxVolume);
        }

        public void Save(SettingsData data)
        {
            if (data == null)
                return;

            PlayerPrefs.SetInt(KeyMusicEnabled, data.MusicEnabled ? 1 : 0);
            PlayerPrefs.SetInt(KeySfxEnabled, data.SfxEnabled ? 1 : 0);
            PlayerPrefs.SetFloat(KeyMusicVolume, data.MusicVolume);
            PlayerPrefs.SetFloat(KeySfxVolume, data.SfxVolume);
            PlayerPrefs.Save();
        }
    }
}
