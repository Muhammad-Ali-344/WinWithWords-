using System;
using TMPro;
using UnityEngine;
using WinWithWords.Audio;
using WinWithWords.Core;
using WinWithWords.Gameplay;
using WinWithWords.Skillz;

namespace WinWithWords.UI
{
    /// <summary>
    /// Drives the greybox Versus screen, synchronized Countdown, and 8-question Gameplay HUD.
    /// Depends ONLY on MatchManager & Skillz Contracts — zero knowledge of MockSkillzService.
    /// </summary>
    public sealed class GameplayUIController : MonoBehaviour
    {
        private static readonly string[] OptionPrefixes = { "A", "B", "C", "D" };

        private GameObject _mockLobbyPanel;
        private GameObject _versusPanel;
        private GameObject _gameplayPanel;

        private TextMeshProUGUI _mockBannerText;
        private TextMeshProUGUI _versusLocalNameText;
        private TextMeshProUGUI _versusOpponentNameText;
        private TextMeshProUGUI _versusCountdownText;

        private TextMeshProUGUI _localNameLabel;
        private TextMeshProUGUI _localScoreText;
        private TextMeshProUGUI _opponentNameLabel;
        private TextMeshProUGUI _opponentScoreText;
        private TextMeshProUGUI _questionProgressText;
        private TextMeshProUGUI _questionMetaText;
        private TextMeshProUGUI _timerValueText;
        private UnityEngine.UI.Image _timerFillImage;
        private TextMeshProUGUI _questionBodyText;
        private TextMeshProUGUI _feedbackBannerText;

        private UnityEngine.UI.Button[] _optionButtons;
        private UnityEngine.UI.Image[] _optionBackgrounds;
        private TextMeshProUGUI[] _optionLabels;
        private UnityEngine.UI.Button _startMockMatchButton;
        private UnityEngine.UI.Button _backToMainMenuButton;

        private MatchManager _matchManager;
        private IAudioService _audioService;
        private int? _localSelectedIndex;
        private string[] _currentOptions = Array.Empty<string>();

        public event Action StartMockMatchRequested;
        public event Action BackToMainMenuRequested;

        public void AttachAudioService(IAudioService audioService)
        {
            _audioService = audioService;
        }

        public void Bind(
            GameObject mockLobbyPanel,
            GameObject versusPanel,
            GameObject gameplayPanel,
            TextMeshProUGUI mockBannerText,
            TextMeshProUGUI versusLocalNameText,
            TextMeshProUGUI versusOpponentNameText,
            TextMeshProUGUI versusCountdownText,
            TextMeshProUGUI localNameLabel,
            TextMeshProUGUI localScoreText,
            TextMeshProUGUI opponentNameLabel,
            TextMeshProUGUI opponentScoreText,
            TextMeshProUGUI questionProgressText,
            TextMeshProUGUI questionMetaText,
            TextMeshProUGUI timerValueText,
            UnityEngine.UI.Image timerFillImage,
            TextMeshProUGUI questionBodyText,
            TextMeshProUGUI feedbackBannerText,
            UnityEngine.UI.Button[] optionButtons,
            UnityEngine.UI.Image[] optionBackgrounds,
            TextMeshProUGUI[] optionLabels,
            UnityEngine.UI.Button startMockMatchButton,
            UnityEngine.UI.Button backToMainMenuButton = null)
        {
            _mockLobbyPanel = mockLobbyPanel;
            _versusPanel = versusPanel;
            _gameplayPanel = gameplayPanel;
            _mockBannerText = mockBannerText;
            _versusLocalNameText = versusLocalNameText;
            _versusOpponentNameText = versusOpponentNameText;
            _versusCountdownText = versusCountdownText;
            _localNameLabel = localNameLabel;
            _localScoreText = localScoreText;
            _opponentNameLabel = opponentNameLabel;
            _opponentScoreText = opponentScoreText;
            _questionProgressText = questionProgressText;
            _questionMetaText = questionMetaText;
            _timerValueText = timerValueText;
            _timerFillImage = timerFillImage;
            _questionBodyText = questionBodyText;
            _feedbackBannerText = feedbackBannerText;
            _optionButtons = optionButtons;
            _optionBackgrounds = optionBackgrounds;
            _optionLabels = optionLabels;
            _startMockMatchButton = startMockMatchButton;
            _backToMainMenuButton = backToMainMenuButton;

            if (_optionButtons != null)
            {
                for (int i = 0; i < _optionButtons.Length; i++)
                {
                    int capturedIndex = i;
                    _optionButtons[i].onClick.AddListener(() => OnOptionClicked(capturedIndex));
                }
            }

            if (_startMockMatchButton != null)
            {
                _startMockMatchButton.onClick.AddListener(() =>
                {
                    _audioService?.PlaySfx(SoundEffectId.ButtonClick);
                    StartMockMatchRequested?.Invoke();
                });
            }

            if (_backToMainMenuButton != null)
            {
                _backToMainMenuButton.onClick.AddListener(() =>
                {
                    _audioService?.PlaySfx(SoundEffectId.ButtonClick);
                    BackToMainMenuRequested?.Invoke();
                });
            }
        }

        public void AttachMatchManager(MatchManager matchManager)
        {
            DetachMatchManager();
            _matchManager = matchManager;
            if (_matchManager == null)
                return;

            _matchManager.VersusPresented += HandleVersusPresented;
            _matchManager.MatchCountdownUpdated += HandleMatchCountdownUpdated;
            _matchManager.QuestionPresented += HandleQuestionPresented;
            _matchManager.LocalAnswerLocked += HandleLocalAnswerLocked;
            _matchManager.QuestionRevealed += HandleQuestionRevealed;
            _matchManager.ScoresUpdated += HandleScoresUpdated;
            _matchManager.QuestionTimer.TimerUpdated += HandleTimerUpdated;
            _matchManager.QuestionTimer.LowTimeWarningTriggered += HandleLowTimeWarning;
            _matchManager.MatchFinished += HandleMatchFinished;
            _matchManager.ErrorOccurred += HandleError;
        }

        public void DetachMatchManager()
        {
            if (_matchManager == null)
                return;

            _matchManager.VersusPresented -= HandleVersusPresented;
            _matchManager.MatchCountdownUpdated -= HandleMatchCountdownUpdated;
            _matchManager.QuestionPresented -= HandleQuestionPresented;
            _matchManager.LocalAnswerLocked -= HandleLocalAnswerLocked;
            _matchManager.QuestionRevealed -= HandleQuestionRevealed;
            _matchManager.ScoresUpdated -= HandleScoresUpdated;
            _matchManager.QuestionTimer.TimerUpdated -= HandleTimerUpdated;
            _matchManager.QuestionTimer.LowTimeWarningTriggered -= HandleLowTimeWarning;
            _matchManager.MatchFinished -= HandleMatchFinished;
            _matchManager.ErrorOccurred -= HandleError;
            _matchManager = null;
        }

        public void ShowMockLobby()
        {
            SetPanelActive(_mockLobbyPanel, true);
            SetPanelActive(_versusPanel, false);
            SetPanelActive(_gameplayPanel, false);
            _audioService?.PlayMusic(MusicTrackId.MenuTheme);
        }

        public void HideAllMatchPanels()
        {
            SetPanelActive(_mockLobbyPanel, false);
            SetPanelActive(_versusPanel, false);
            SetPanelActive(_gameplayPanel, false);
        }

        public void SetEnvironmentBanner(string text)
        {
            if (_mockBannerText != null)
                _mockBannerText.text = text;
        }

        private void OnDestroy()
        {
            DetachMatchManager();
        }

        private void OnOptionClicked(int optionIndex)
        {
            if (_matchManager == null)
                return;

            _matchManager.SubmitLocalAnswer(optionIndex);
        }

        private void HandleVersusPresented(SkillzMatchInfo matchInfo)
        {
            SetPanelActive(_mockLobbyPanel, false);
            SetPanelActive(_versusPanel, true);
            SetPanelActive(_gameplayPanel, false);
            _audioService?.PlayMusic(MusicTrackId.MatchTheme);
            _audioService?.PlaySfx(SoundEffectId.MatchStart);

            if (_versusLocalNameText != null) _versusLocalNameText.text = matchInfo.LocalPlayerName;
            if (_versusOpponentNameText != null) _versusOpponentNameText.text = matchInfo.OpponentPlayerName;
            if (_localNameLabel != null) _localNameLabel.text = matchInfo.LocalPlayerName;
            if (_opponentNameLabel != null) _opponentNameLabel.text = matchInfo.OpponentPlayerName;
            if (_localScoreText != null) _localScoreText.text = "0";
            if (_opponentScoreText != null) _opponentScoreText.text = "0";
            if (_versusCountdownText != null) _versusCountdownText.text = "MATCH READY...";
        }

        private void HandleMatchCountdownUpdated(int remainingSeconds)
        {
            if (_versusCountdownText != null)
            {
                _versusCountdownText.text = remainingSeconds > 0
                    ? $"STARTING IN {remainingSeconds}"
                    : "GO!";
            }
        }

        private void HandleQuestionPresented(QuestionStartedPayload payload)
        {
            SetPanelActive(_mockLobbyPanel, false);
            SetPanelActive(_versusPanel, false);
            SetPanelActive(_gameplayPanel, true);

            _localSelectedIndex = null;
            _currentOptions = new string[payload.Options.Count];
            for (int i = 0; i < payload.Options.Count; i++)
                _currentOptions[i] = payload.Options[i];

            int total = _matchManager != null ? _matchManager.Config.QuestionsPerMatch : MatchConfig.ConfirmedQuestionsPerMatch;
            if (_questionProgressText != null)
                _questionProgressText.text = $"QUESTION {payload.QuestionIndex + 1} OF {total}";

            if (_questionMetaText != null)
                _questionMetaText.text = $"{payload.Category.ToUpperInvariant()}  •  {payload.Difficulty.ToUpperInvariant()}";

            if (_questionBodyText != null)
                _questionBodyText.text = payload.QuestionText;

            if (_feedbackBannerText != null)
            {
                _feedbackBannerText.text = "Tap one answer — locks immediately";
                _feedbackBannerText.color = GreyboxUITheme.TextSecondary;
            }

            if (_timerFillImage != null)
            {
                _timerFillImage.color = GreyboxUITheme.TimerNormalFill;
                _timerFillImage.fillAmount = 1f;
            }

            for (int i = 0; i < _optionButtons.Length; i++)
            {
                bool hasOption = i < payload.Options.Count;
                _optionButtons[i].interactable = hasOption;
                _optionBackgrounds[i].color = GreyboxUITheme.ButtonDefault;
                _optionLabels[i].text = hasOption ? $"{OptionPrefixes[i]}   {payload.Options[i]}" : string.Empty;
            }
        }

        private void HandleLocalAnswerLocked(int questionIndex, int lockedOptionIndex)
        {
            _localSelectedIndex = lockedOptionIndex;
            _audioService?.PlaySfx(SoundEffectId.AnswerLock);

            for (int i = 0; i < _optionButtons.Length; i++)
            {
                _optionButtons[i].interactable = false;
                _optionBackgrounds[i].color = (i == lockedOptionIndex)
                    ? GreyboxUITheme.ButtonLocked
                    : GreyboxUITheme.ButtonMuted;
            }

            // Spec Section 03 & 14: Show immediate lock feedback, do NOT reveal correctness before window ends
            if (_feedbackBannerText != null)
            {
                _feedbackBannerText.text = $"LOCKED: {OptionPrefixes[lockedOptionIndex]} — Waiting for round end...";
                _feedbackBannerText.color = GreyboxUITheme.AccentGold;
            }
        }

        private void HandleQuestionRevealed(QuestionCompletedPayload payload)
        {
            PlayerQuestionResult localResult = null;
            string localId = _matchManager?.ActiveMatchInfo?.LocalPlayerId;
            if (payload.PlayerResults != null)
            {
                for (int i = 0; i < payload.PlayerResults.Count; i++)
                {
                    if (string.Equals(payload.PlayerResults[i].PlayerId, localId, StringComparison.Ordinal))
                    {
                        localResult = payload.PlayerResults[i];
                        break;
                    }
                }
            }

            for (int i = 0; i < _optionButtons.Length; i++)
            {
                _optionButtons[i].interactable = false;
                string baseLabel = i < _currentOptions.Length ? $"{OptionPrefixes[i]}   {_currentOptions[i]}" : string.Empty;

                if (i == payload.CorrectAnswerIndex)
                {
                    _optionBackgrounds[i].color = GreyboxUITheme.ButtonCorrect;
                    _optionLabels[i].text = $"{baseLabel}   [CORRECT]";
                }
                else if (_localSelectedIndex.HasValue && i == _localSelectedIndex.Value)
                {
                    _optionBackgrounds[i].color = GreyboxUITheme.ButtonWrong;
                    _optionLabels[i].text = $"{baseLabel}   [WRONG]";
                }
                else
                {
                    _optionBackgrounds[i].color = GreyboxUITheme.ButtonMuted;
                    _optionLabels[i].text = baseLabel;
                }
            }

            if (_feedbackBannerText != null)
            {
                if (localResult == null || !localResult.SelectedOptionIndex.HasValue)
                {
                    _feedbackBannerText.text = "TIME UP — Unanswered (+0 pts)";
                    _feedbackBannerText.color = GreyboxUITheme.ButtonWrong;
                    _audioService?.PlaySfx(SoundEffectId.AnswerIncorrect);
                }
                else if (localResult.IsCorrect)
                {
                    _feedbackBannerText.text = $"CORRECT!  +{localResult.PointsAwarded:N0} pts";
                    _feedbackBannerText.color = GreyboxUITheme.ButtonCorrect;
                    _audioService?.PlaySfx(SoundEffectId.AnswerCorrect);
                }
                else
                {
                    _feedbackBannerText.text = "INCORRECT (+0 pts)";
                    _feedbackBannerText.color = GreyboxUITheme.ButtonWrong;
                    _audioService?.PlaySfx(SoundEffectId.AnswerIncorrect);
                }
            }
        }

        private void HandleScoresUpdated(int localScore, int opponentScore)
        {
            if (_localScoreText != null) _localScoreText.text = localScore.ToString("N0");
            if (_opponentScoreText != null) _opponentScoreText.text = opponentScore.ToString("N0");
        }

        private void HandleTimerUpdated(int remainingMs, float normalized)
        {
            int sec = remainingMs <= 0 ? 0 : (int)Math.Ceiling(remainingMs / 1000.0);
            if (_timerValueText != null)
                _timerValueText.text = sec.ToString("D2");

            if (_timerFillImage != null)
                _timerFillImage.fillAmount = Mathf.Clamp01(normalized);
        }

        private void HandleLowTimeWarning()
        {
            if (_timerFillImage != null)
                _timerFillImage.color = GreyboxUITheme.TimerWarningFill;

            _audioService?.PlaySfx(SoundEffectId.TimerWarning);
        }

        private void HandleMatchFinished(MatchFinalSummary summary)
        {
            SetPanelActive(_versusPanel, false);
            SetPanelActive(_gameplayPanel, false);
        }

        private void HandleError(string errorMessage)
        {
            if (_feedbackBannerText != null)
            {
                _feedbackBannerText.text = $"ERROR: {errorMessage}";
                _feedbackBannerText.color = GreyboxUITheme.ButtonWrong;
            }
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null && panel.activeSelf != active)
                panel.SetActive(active);
        }
    }
}
