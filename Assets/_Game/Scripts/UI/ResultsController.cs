using System;
using TMPro;
using UnityEngine;
using WinWithWords.Audio;
using WinWithWords.Core;
using WinWithWords.Gameplay;

namespace WinWithWords.UI
{
    /// <summary>
    /// Drives the greybox Final Results screen, [MOCK SKILLZ] submission status, and placeholder plane animation.
    /// </summary>
    public sealed class ResultsController : MonoBehaviour
    {
        private GameObject _resultsPanel;
        private TextMeshProUGUI _outcomeHeaderText;
        private TextMeshProUGUI _outcomeSubtitleText;
        private TextMeshProUGUI _localSummaryText;
        private TextMeshProUGUI _opponentSummaryText;
        private TextMeshProUGUI _submissionStatusText;
        private UnityEngine.UI.Button _playAgainButton;
        private UnityEngine.UI.Button _returnToSkillzButton;
        private PlaceholderResultsAnimator _animator;
        private IAudioService _audioService;

        public event Action PlayAgainRequested;
        public event Action ReturnToSkillzRequested;

        public PlaceholderResultsAnimator Animator => _animator;

        public void AttachAudioService(IAudioService audioService)
        {
            _audioService = audioService;
            _animator?.AttachAudioService(audioService);
        }

        public void Bind(
            GameObject resultsPanel,
            TextMeshProUGUI outcomeHeaderText,
            TextMeshProUGUI outcomeSubtitleText,
            TextMeshProUGUI localSummaryText,
            TextMeshProUGUI opponentSummaryText,
            TextMeshProUGUI submissionStatusText,
            UnityEngine.UI.Button playAgainButton,
            UnityEngine.UI.Button returnToSkillzButton,
            PlaceholderResultsAnimator animator)
        {
            _resultsPanel = resultsPanel;
            _outcomeHeaderText = outcomeHeaderText;
            _outcomeSubtitleText = outcomeSubtitleText;
            _localSummaryText = localSummaryText;
            _opponentSummaryText = opponentSummaryText;
            _submissionStatusText = submissionStatusText;
            _playAgainButton = playAgainButton;
            _returnToSkillzButton = returnToSkillzButton;
            _animator = animator;

            if (_playAgainButton != null)
                _playAgainButton.onClick.AddListener(() =>
                {
                    _audioService?.PlaySfx(SoundEffectId.ButtonClick);
                    PlayAgainRequested?.Invoke();
                });

            if (_returnToSkillzButton != null)
                _returnToSkillzButton.onClick.AddListener(() =>
                {
                    _audioService?.PlaySfx(SoundEffectId.ButtonClick);
                    ReturnToSkillzRequested?.Invoke();
                });

            Hide();
        }

        public void Show(MatchFinalSummary summary)
        {
            if (summary == null)
                return;

            if (_resultsPanel != null)
                _resultsPanel.SetActive(true);

            if (_outcomeHeaderText != null)
            {
                switch (summary.Outcome)
                {
                    case MatchOutcome.Victory:
                        _outcomeHeaderText.text = "VICTORY!";
                        _outcomeHeaderText.color = GreyboxUITheme.AccentGold;
                        break;
                    case MatchOutcome.Defeat:
                        _outcomeHeaderText.text = "DEFEAT";
                        _outcomeHeaderText.color = GreyboxUITheme.OpponentCoral;
                        break;
                    case MatchOutcome.Tie:
                        _outcomeHeaderText.text = "TIE MATCH";
                        _outcomeHeaderText.color = GreyboxUITheme.TextPrimary;
                        break;
                    default:
                        _outcomeHeaderText.text = "MATCH ENDED";
                        _outcomeHeaderText.color = GreyboxUITheme.TextSecondary;
                        break;
                }
            }

            if (_outcomeSubtitleText != null)
            {
                string modeTag = summary.IsMockSession ? "[MOCK LOCAL 1V1]" : "LIVE MATCH";
                _outcomeSubtitleText.text = $"{modeTag}  •  {summary.MatchId}";
            }

            if (_localSummaryText != null)
            {
                _localSummaryText.text =
                    $"{summary.LocalPlayerName}\n" +
                    $"<size=46><b>{summary.LocalScore:N0}</b></size>\n" +
                    $"{summary.LocalCorrectCount} / {summary.TotalQuestions} Correct";
            }

            if (_opponentSummaryText != null)
            {
                _opponentSummaryText.text =
                    $"{summary.OpponentPlayerName}\n" +
                    $"<size=46><b>{summary.OpponentScore:N0}</b></size>\n" +
                    $"{summary.OpponentCorrectCount} / {summary.TotalQuestions} Correct";
            }

            if (_submissionStatusText != null)
            {
                string msg = summary.SubmissionResult != null
                    ? summary.SubmissionResult.Message
                    : "[MOCK SKILLZ] Score submitted";
                _submissionStatusText.text = msg;
            }

            if (_animator != null)
                _animator.Play(summary.Outcome);

            if (summary.Outcome == MatchOutcome.Victory)
                _audioService?.PlaySfx(SoundEffectId.Victory);
            else if (summary.Outcome == MatchOutcome.Defeat)
                _audioService?.PlaySfx(SoundEffectId.Defeat);
        }

        public void Hide()
        {
            if (_animator != null)
                _animator.Stop();

            if (_resultsPanel != null)
                _resultsPanel.SetActive(false);
        }
    }
}
