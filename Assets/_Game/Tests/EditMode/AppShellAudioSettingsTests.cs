using NUnit.Framework;
using WinWithWords.Audio;
using WinWithWords.UI;

namespace WinWithWords.Tests.EditMode
{
    public sealed class AppShellAudioSettingsTests
    {
        [Test]
        public void SettingsManager_LoadsDefaultsAndPersistsChangesIndependently()
        {
            var store = new InMemorySettingsStore();
            var manager = new SettingsManager(store);

            Assert.IsTrue(manager.Current.MusicEnabled);
            Assert.IsTrue(manager.Current.SfxEnabled);
            Assert.Greater(manager.Current.EffectiveMusicVolume, 0f);
            Assert.Greater(manager.Current.EffectiveSfxVolume, 0f);

            int changeEvents = 0;
            manager.SettingsChanged += _ => changeEvents++;

            // Muting Music must NOT affect SFX
            manager.SetMusicEnabled(false);
            Assert.IsFalse(manager.Current.MusicEnabled);
            Assert.AreEqual(0f, manager.Current.EffectiveMusicVolume);
            Assert.IsTrue(manager.Current.SfxEnabled);
            Assert.Greater(manager.Current.EffectiveSfxVolume, 0f);
            Assert.AreEqual(1, store.SaveCount);
            Assert.AreEqual(1, changeEvents);

            // Adjusting SFX volume must NOT unmute Music
            manager.SetSfxVolume(0.4f);
            Assert.AreEqual(0.4f, manager.Current.SfxVolume, 0.001f);
            Assert.AreEqual(0.4f, manager.Current.EffectiveSfxVolume, 0.001f);
            Assert.IsFalse(manager.Current.MusicEnabled);
            Assert.AreEqual(0f, manager.Current.EffectiveMusicVolume);
            Assert.AreEqual(2, store.SaveCount);
        }

        [Test]
        public void SettingsData_ClampsOutOfRangeAndNaNVolumesSafely()
        {
            var low = new SettingsData(true, true, -0.75f, float.NaN);
            Assert.AreEqual(0f, low.MusicVolume);
            Assert.AreEqual(0f, low.SfxVolume);

            var high = new SettingsData(true, true, 2.5f, 1.8f);
            Assert.AreEqual(1f, high.MusicVolume);
            Assert.AreEqual(1f, high.SfxVolume);
        }

        [Test]
        public void SettingsManager_IgnoresRedundantUpdatesAndResetsToDefaults()
        {
            var store = new InMemorySettingsStore();
            var manager = new SettingsManager(store);

            manager.SetMusicEnabled(true); // Already true -> no redundant save
            Assert.AreEqual(0, store.SaveCount);

            manager.SetSfxEnabled(false);
            manager.SetMusicVolume(0.2f);
            Assert.AreEqual(2, store.SaveCount);

            manager.ResetToDefaults();
            Assert.IsTrue(manager.Current.MusicEnabled);
            Assert.IsTrue(manager.Current.SfxEnabled);
            Assert.AreEqual(0.75f, manager.Current.MusicVolume, 0.001f);
            Assert.AreEqual(0.85f, manager.Current.SfxVolume, 0.001f);
            Assert.AreEqual(3, store.SaveCount);
        }

        [Test]
        public void SettingsManager_RoundTripsThroughStoreAcrossInstances()
        {
            var store = new InMemorySettingsStore();
            var first = new SettingsManager(store);
            first.SetMusicEnabled(false);
            first.SetMusicVolume(0.35f);
            first.SetSfxEnabled(true);
            first.SetSfxVolume(0.60f);

            var reloaded = new SettingsManager(store);
            Assert.IsFalse(reloaded.Current.MusicEnabled);
            Assert.AreEqual(0.35f, reloaded.Current.MusicVolume, 0.001f);
            Assert.IsTrue(reloaded.Current.SfxEnabled);
            Assert.AreEqual(0.60f, reloaded.Current.SfxVolume, 0.001f);
        }

        [Test]
        public void AppNavigationHistory_SupportsMainMenuToSettingsToHowToPlayBackChain()
        {
            var nav = new AppNavigationHistory(AppScreenId.Splash);
            Assert.AreEqual(AppScreenId.Splash, nav.CurrentScreen);

            nav.ResetToRoot(AppScreenId.MainMenu);
            Assert.AreEqual(AppScreenId.MainMenu, nav.CurrentScreen);
            Assert.AreEqual(0, nav.BackStackCount);

            // MainMenu -> Settings -> HowToPlay
            nav.NavigateTo(AppScreenId.Settings, pushCurrentToBackStack: true);
            Assert.AreEqual(AppScreenId.Settings, nav.CurrentScreen);

            nav.NavigateTo(AppScreenId.HowToPlay, pushCurrentToBackStack: true);
            Assert.AreEqual(AppScreenId.HowToPlay, nav.CurrentScreen);
            Assert.AreEqual(2, nav.BackStackCount);

            // Back -> Settings
            Assert.IsTrue(nav.TryGoBack(out AppScreenId back1));
            Assert.AreEqual(AppScreenId.Settings, back1);
            Assert.AreEqual(AppScreenId.Settings, nav.CurrentScreen);

            // Back -> MainMenu
            Assert.IsTrue(nav.TryGoBack(out AppScreenId back2));
            Assert.AreEqual(AppScreenId.MainMenu, back2);
            Assert.AreEqual(AppScreenId.MainMenu, nav.CurrentScreen);

            // Back at root -> returns false safely
            Assert.IsFalse(nav.TryGoBack(out _));
        }

        [Test]
        public void SoundEffectCatalog_IncludesAllTwelveSection17RequiredEffects()
        {
            // Section 17 requires: button, correct/incorrect, timer warning, start, transition,
            // plane flight, firing, explosion, victory, defeat (+ answer lock).
            Assert.AreEqual(12, System.Enum.GetValues(typeof(SoundEffectId)).Length);
        }
    }
}
