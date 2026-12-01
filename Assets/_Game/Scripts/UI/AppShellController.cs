using System;
using TMPro;
using UnityEngine;
using WinWithWords.Audio;

namespace WinWithWords.UI
{
    [Serializable]
    public sealed class AppLegalLinks
    {
        public string PrivacyPolicyUrl = string.Empty;
        public string TermsOfServiceUrl = string.Empty;
        public string SupportUrl = string.Empty;
    }

    /// <summary>
    /// Manages the 4 non-match application screens defined in Developer Specification Section 13:
    /// Splash / Loading, Main Menu, How to Play, and Settings (with independent Music & SFX controls).
    /// </summary>
    public sealed class AppShellController : MonoBehaviour
    {
        private GameObject _splashPanel;
        private TextMeshProUGUI _splashStatusText;
        private UnityEngine.UI.Image _splashProgressFill;
        private TextMeshProUGUI _splashSkillzBrandingText;

        private GameObject _mainMenuPanel;
        private UnityEngine.UI.Button _playButton;
        private UnityEngine.UI.Button _howToPlayButton;
        private UnityEngine.UI.Button _settingsButton;

        private GameObject _howToPlayPanel;
        private UnityEngine.UI.Button _howToPlayBackButton;

        private GameObject _settingsPanel;
        private UnityEngine.UI.Button _musicToggleButton;
        private TextMeshProUGUI _musicToggleLabel;
        private UnityEngine.UI.Slider _musicVolumeSlider;
        private TextMeshProUGUI _musicVolumeValueText;
        private UnityEngine.UI.Button _sfxToggleButton;
        private TextMeshProUGUI _sfxToggleLabel;
        private UnityEngine.UI.Slider _sfxVolumeSlider;
        private TextMeshProUGUI _sfxVolumeValueText;
        private UnityEngine.UI.Button _settingsHowToPlayButton;
        private UnityEngine.UI.Button _privacyPolicyButton;
        private UnityEngine.UI.Button _termsButton;
        private UnityEngine.UI.Button _supportButton;
        private TextMeshProUGUI _settingsLinkStatusText;
        private UnityEngine.UI.Button _settingsBackButton;

        private readonly AppNavigationHistory _navigation = new AppNavigationHistory(AppScreenId.Splash);
        private SettingsManager _settingsManager;
        private IAudioService _audioService;
        private AppLegalLinks _legalLinks = new AppLegalLinks();
        private bool _isUpdatingControls;

        public AppNavigationHistory Navigation => _navigation;

        public event Action PlayRequested;

        public void Bind(
            GameObject splashPanel,
            TextMeshProUGUI splashStatusText,
            UnityEngine.UI.Image splashProgressFill,
            TextMeshProUGUI splashSkillzBrandingText,
            GameObject mainMenuPanel,
            UnityEngine.UI.Button playButton,
            UnityEngine.UI.Button howToPlayButton,
            UnityEngine.UI.Button settingsButton,
            GameObject howToPlayPanel,
            UnityEngine.UI.Button howToPlayBackButton,
            GameObject settingsPanel,
            UnityEngine.UI.Button musicToggleButton,
            TextMeshProUGUI musicToggleLabel,
            UnityEngine.UI.Slider musicVolumeSlider,
            TextMeshProUGUI musicVolumeValueText,
            UnityEngine.UI.Button sfxToggleButton,
            TextMeshProUGUI sfxToggleLabel,
            UnityEngine.UI.Slider sfxVolumeSlider,
            TextMeshProUGUI sfxVolumeValueText,
            UnityEngine.UI.Button settingsHowToPlayButton,
            UnityEngine.UI.Button privacyPolicyButton,
            UnityEngine.UI.Button termsButton,
            UnityEngine.UI.Button supportButton,
            TextMeshProUGUI settingsLinkStatusText,
            UnityEngine.UI.Button settingsBackButton)
        {
            _splashPanel = splashPanel;
            _splashStatusText = splashStatusText;
            _splashProgressFill = splashProgressFill;
            _splashSkillzBrandingText = splashSkillzBrandingText;

            _mainMenuPanel = mainMenuPanel;
            _playButton = playButton;
            _howToPlayButton = howToPlayButton;
            _settingsButton = settingsButton;

            _howToPlayPanel = howToPlayPanel;
            _howToPlayBackButton = howToPlayBackButton;

            _settingsPanel = settingsPanel;
            _musicToggleButton = musicToggleButton;
            _musicToggleLabel = musicToggleLabel;
            _musicVolumeSlider = musicVolumeSlider;
            _musicVolumeValueText = musicVolumeValueText;
            _sfxToggleButton = sfxToggleButton;
            _sfxToggleLabel = sfxToggleLabel;
            _sfxVolumeSlider = sfxVolumeSlider;
            _sfxVolumeValueText = sfxVolumeValueText;
            _settingsHowToPlayButton = settingsHowToPlayButton;
            _privacyPolicyButton = privacyPolicyButton;
            _termsButton = termsButton;
            _supportButton = supportButton;
            _settingsLinkStatusText = settingsLinkStatusText;
            _settingsBackButton = settingsBackButton;

            _playButton?.onClick.AddListener(OnPlayClicked);
            _howToPlayButton?.onClick.AddListener(() => OpenOverlayScreen(AppScreenId.HowToPlay));
            _settingsButton?.onClick.AddListener(() => OpenOverlayScreen(AppScreenId.Settings));
            _howToPlayBackButton?.onClick.AddListener(OnBackClicked);
            _settingsBackButton?.onClick.AddListener(OnBackClicked);
            _settingsHowToPlayButton?.onClick.AddListener(() => OpenOverlayScreen(AppScreenId.HowToPlay));

            _musicToggleButton?.onClick.AddListener(OnMusicToggleClicked);
            _sfxToggleButton?.onClick.AddListener(OnSfxToggleClicked);
            _musicVolumeSlider?.onValueChanged.AddListener(OnMusicVolumeSliderChanged);
            _sfxVolumeSlider?.onValueChanged.AddListener(OnSfxVolumeSliderChanged);

            _privacyPolicyButton?.onClick.AddListener(() => OpenExternalLink("Privacy Policy", _legalLinks.PrivacyPolicyUrl));
            _termsButton?.onClick.AddListener(() => OpenExternalLink("Terms of Service", _legalLinks.TermsOfServiceUrl));
            _supportButton?.onClick.AddListener(() => OpenExternalLink("Support", _legalLinks.SupportUrl));

            _navigation.ScreenChanged += HandleScreenChanged;
            ApplyActiveShellPanels(AppScreenId.Splash);
        }

        public void AttachServices(
            SettingsManager settingsManager,
            IAudioService audioService,
            AppLegalLinks legalLinks = null)
        {
            DetachServices();

            _settingsManager = settingsManager;
            _audioService = audioService;
            _legalLinks = legalLinks ?? new AppLegalLinks();

            if (_settingsManager != null)
            {
                _settingsManager.SettingsChanged += RefreshSettingsUI;
                RefreshSettingsUI(_settingsManager.Current);
            }
        }

        public void UpdateSplashProgress(float normalizedProgress, string statusMessage, bool isMockSkillz)
        {
            if (_splashProgressFill != null)
                _splashProgressFill.fillAmount = Mathf.Clamp01(normalizedProgress);

            if (_splashStatusText != null && !string.IsNullOrEmpty(statusMessage))
                _splashStatusText.text = statusMessage;

            if (_splashSkillzBrandingText != null)
            {
                _splashSkillzBrandingText.text = isMockSkillz
                    ? "[MOCK SKILLZ] Official Skillz Branding Slot (Pending SDK)"
                    : "Powered by Skillz";
            }
        }

        public void ShowSplash()
        {
            _navigation.ResetToRoot(AppScreenId.Splash);
            ApplyActiveShellPanels(AppScreenId.Splash);
        }

        public void ShowMainMenu()
        {
            _navigation.ResetToRoot(AppScreenId.MainMenu);
            ApplyActiveShellPanels(AppScreenId.MainMenu);
            _audioService?.PlayMusic(MusicTrackId.MenuTheme);
            _audioService?.PlaySfx(SoundEffectId.ScreenTransition);
        }

        public void HideAllShellPanels()
        {
            SetActiveSafe(_splashPanel, false);
            SetActiveSafe(_mainMenuPanel, false);
            SetActiveSafe(_howToPlayPanel, false);
            SetActiveSafe(_settingsPanel, false);
        }

        private void OnDestroy()
        {
            _navigation.ScreenChanged -= HandleScreenChanged;
            DetachServices();
        }

        private void DetachServices()
        {
            if (_settingsManager != null)
            {
                _settingsManager.SettingsChanged -= RefreshSettingsUI;
                _settingsManager = null;
            }
            _audioService = null;
        }

        private void OnPlayClicked()
        {
            _audioService?.PlaySfx(SoundEffectId.ButtonClick);
            HideAllShellPanels();
            PlayRequested?.Invoke();
        }

        private void OpenOverlayScreen(AppScreenId screenId)
        {
            _audioService?.PlaySfx(SoundEffectId.ButtonClick);
            if (_settingsLinkStatusText != null)
                _settingsLinkStatusText.text = string.Empty;

            _navigation.NavigateTo(screenId, pushCurrentToBackStack: true);
        }

        private void OnBackClicked()
        {
            _audioService?.PlaySfx(SoundEffectId.ButtonClick);
            if (!_navigation.TryGoBack(out _))
                _navigation.ResetToRoot(AppScreenId.MainMenu);
        }

        private void OnMusicToggleClicked()
        {
            if (_settingsManager == null)
                return;

            _audioService?.PlaySfx(SoundEffectId.ButtonClick);
            _settingsManager.SetMusicEnabled(!_settingsManager.Current.MusicEnabled);
        }

        private void OnSfxToggleClicked()
        {
            if (_settingsManager == null)
                return;

            bool nextState = !_settingsManager.Current.SfxEnabled;
            _settingsManager.SetSfxEnabled(nextState);
            if (nextState)
                _audioService?.PlaySfx(SoundEffectId.ButtonClick);
        }

        private void OnMusicVolumeSliderChanged(float value)
        {
            if (_isUpdatingControls || _settingsManager == null)
                return;

            _settingsManager.SetMusicVolume(value);
        }

        private void OnSfxVolumeSliderChanged(float value)
        {
            if (_isUpdatingControls || _settingsManager == null)
                return;

            _settingsManager.SetSfxVolume(value);
        }

        private void OpenExternalLink(string linkTitle, string url)
        {
            _audioService?.PlaySfx(SoundEffectId.ButtonClick);

            if (string.IsNullOrWhiteSpace(url))
            {
                if (_settingsLinkStatusText != null)
                    _settingsLinkStatusText.text = $"{linkTitle}: Pending client URL configuration";
                return;
            }

            if (_settingsLinkStatusText != null)
                _settingsLinkStatusText.text = $"Opening {linkTitle}...";

            Application.OpenURL(url);
        }

        private void RefreshSettingsUI(SettingsData data)
        {
            if (data == null)
                return;

            _isUpdatingControls = true;
            try
            {
                if (_musicToggleLabel != null)
                    _musicToggleLabel.text = data.MusicEnabled ? "MUSIC: ON" : "MUSIC: OFF";

                if (_musicToggleButton != null && _musicToggleButton.targetGraphic is UnityEngine.UI.Image mImg)
                    mImg.color = data.MusicEnabled ? GreyboxUITheme.ButtonCorrect : GreyboxUITheme.ButtonMuted;

                if (_musicVolumeSlider != null)
                    _musicVolumeSlider.SetValueWithoutNotify(data.MusicVolume);

                if (_musicVolumeValueText != null)
                    _musicVolumeValueText.text = $"{Mathf.RoundToInt(data.MusicVolume * 100f)}%";

                if (_sfxToggleLabel != null)
                    _sfxToggleLabel.text = data.SfxEnabled ? "SFX: ON" : "SFX: OFF";

                if (_sfxToggleButton != null && _sfxToggleButton.targetGraphic is UnityEngine.UI.Image sImg)
                    sImg.color = data.SfxEnabled ? GreyboxUITheme.ButtonCorrect : GreyboxUITheme.ButtonMuted;

                if (_sfxVolumeSlider != null)
                    _sfxVolumeSlider.SetValueWithoutNotify(data.SfxVolume);

                if (_sfxVolumeValueText != null)
                    _sfxVolumeValueText.text = $"{Mathf.RoundToInt(data.SfxVolume * 100f)}%";
            }
            finally
            {
                _isUpdatingControls = false;
            }
        }

        private void HandleScreenChanged(AppScreenId from, AppScreenId to)
        {
            ApplyActiveShellPanels(to);
            _audioService?.PlaySfx(SoundEffectId.ScreenTransition);
        }

        private void ApplyActiveShellPanels(AppScreenId screen)
        {
            SetActiveSafe(_splashPanel, screen == AppScreenId.Splash);
            SetActiveSafe(_mainMenuPanel, screen == AppScreenId.MainMenu);
            SetActiveSafe(_howToPlayPanel, screen == AppScreenId.HowToPlay);
            SetActiveSafe(_settingsPanel, screen == AppScreenId.Settings);
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
                go.SetActive(active);
        }
    }
}
