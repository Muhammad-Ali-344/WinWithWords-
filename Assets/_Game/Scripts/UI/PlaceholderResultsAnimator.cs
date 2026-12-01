using TMPro;
using UnityEngine;
using WinWithWords.Audio;
using WinWithWords.Core;

namespace WinWithWords.UI
{
    /// <summary>
    /// Minimal 3-second placeholder 2D results sequence using simple geometric UI elements.
    /// Purely cosmetic: driven ONLY by the validated MatchOutcome and NEVER delays Skillz submission.
    /// Final aircraft artwork & particles belong to Phase 5 after Phase 2 visual approval.
    /// </summary>
    public sealed class PlaceholderResultsAnimator : MonoBehaviour
    {
        private const float TotalDurationSeconds = 3.2f;

        private RectTransform _localCraft;
        private RectTransform _opponentCraft;
        private RectTransform _projectile;
        private RectTransform _burstBox;
        private TextMeshProUGUI _captionText;

        private MatchOutcome _outcome;
        private float _elapsed;
        private bool _isPlaying;
        private IAudioService _audioService;
        private bool _firedSfxPlayed;
        private bool _explosionSfxPlayed;

        public bool IsPlaying => _isPlaying;

        public void AttachAudioService(IAudioService audioService)
        {
            _audioService = audioService;
        }

        public void Bind(
            RectTransform localCraft,
            RectTransform opponentCraft,
            RectTransform projectile,
            RectTransform burstBox,
            TextMeshProUGUI captionText)
        {
            _localCraft = localCraft;
            _opponentCraft = opponentCraft;
            _projectile = projectile;
            _burstBox = burstBox;
            _captionText = captionText;
            ResetVisuals();
        }

        public void Play(MatchOutcome validatedOutcome)
        {
            _outcome = validatedOutcome;
            _elapsed = 0f;
            _isPlaying = true;
            _firedSfxPlayed = false;
            _explosionSfxPlayed = false;
            ResetVisuals();
            _audioService?.PlaySfx(SoundEffectId.PlaneFlight);

            if (_captionText != null)
            {
                switch (_outcome)
                {
                    case MatchOutcome.Victory:
                        _captionText.text = "[PLACEHOLDER ANIMATION] Winner craft takes down opponent";
                        break;
                    case MatchOutcome.Defeat:
                        _captionText.text = "[PLACEHOLDER ANIMATION] Opponent craft takes down local craft";
                        break;
                    case MatchOutcome.Tie:
                        _captionText.text = "[PLACEHOLDER ANIMATION] Neutral tie flyby";
                        break;
                    default:
                        _captionText.text = "[PLACEHOLDER ANIMATION] Match ended";
                        break;
                }
            }
        }

        public void Stop()
        {
            _isPlaying = false;
        }

        /// <summary>
        /// Ticked externally by the central bootstrap loop only while playing (avoids idle Update loops).
        /// </summary>
        public void TickAnimation(float deltaTime)
        {
            if (!_isPlaying || _localCraft == null || _opponentCraft == null)
                return;

            _elapsed += Mathf.Max(0f, deltaTime);
            float t = Mathf.Clamp01(_elapsed / TotalDurationSeconds);

            if (_outcome == MatchOutcome.Tie)
            {
                // Neutral fly-past
                float x = Mathf.Lerp(-260f, 260f, t);
                _localCraft.anchoredPosition = new Vector2(x, 45f);
                _opponentCraft.anchoredPosition = new Vector2(-x, -45f);
                SetActiveSafe(_projectile, false);
                SetActiveSafe(_burstBox, false);
            }
            else
            {
                bool localWins = _outcome == MatchOutcome.Victory;
                RectTransform winner = localWins ? _localCraft : _opponentCraft;
                RectTransform loser = localWins ? _opponentCraft : _localCraft;
                float dir = localWins ? 1f : -1f;

                if (t < 0.30f)
                {
                    // Phase 1: Both crafts fly into formation
                    float p = t / 0.30f;
                    winner.anchoredPosition = new Vector2(Mathf.Lerp(-360f * dir, -170f * dir, p), 0f);
                    loser.anchoredPosition = new Vector2(Mathf.Lerp(360f * dir, 170f * dir, p), 0f);
                    loser.localRotation = Quaternion.identity;
                    SetActiveSafe(_projectile, false);
                    SetActiveSafe(_burstBox, false);
                }
                else if (t < 0.58f)
                {
                    if (!_firedSfxPlayed)
                    {
                        _firedSfxPlayed = true;
                        _audioService?.PlaySfx(SoundEffectId.PlaneFire);
                    }
                    // Phase 2: Winner fires placeholder projectile toward loser
                    float p = (t - 0.30f) / 0.28f;
                    winner.anchoredPosition = new Vector2(-170f * dir, 0f);
                    loser.anchoredPosition = new Vector2(170f * dir, 0f);
                    SetActiveSafe(_projectile, true);
                    _projectile.anchoredPosition = new Vector2(Mathf.Lerp(-120f * dir, 145f * dir, p), 0f);
                    SetActiveSafe(_burstBox, false);
                }
                else
                {
                    if (!_explosionSfxPlayed)
                    {
                        _explosionSfxPlayed = true;
                        _audioService?.PlaySfx(SoundEffectId.PlaneExplosion);
                    }
                    // Phase 3: Impact burst + loser exits downward while winner flies on
                    float p = (t - 0.58f) / 0.42f;
                    SetActiveSafe(_projectile, false);

                    bool showBurst = p < 0.45f;
                    SetActiveSafe(_burstBox, showBurst);
                    if (showBurst && _burstBox != null)
                    {
                        float scale = Mathf.Lerp(0.6f, 1.5f, p / 0.45f);
                        _burstBox.anchoredPosition = new Vector2(170f * dir, 0f);
                        _burstBox.localScale = new Vector3(scale, scale, 1f);
                    }

                    loser.anchoredPosition = new Vector2(170f * dir + 40f * dir * p, Mathf.Lerp(0f, -180f, p));
                    loser.localRotation = Quaternion.Euler(0f, 0f, -35f * dir * p);
                    winner.anchoredPosition = new Vector2(Mathf.Lerp(-170f * dir, 360f * dir, p), Mathf.Lerp(0f, 35f, p));
                }
            }

            if (t >= 1f)
                _isPlaying = false;
        }

        private void ResetVisuals()
        {
            if (_localCraft != null)
            {
                _localCraft.anchoredPosition = new Vector2(-220f, 0f);
                _localCraft.localRotation = Quaternion.identity;
            }
            if (_opponentCraft != null)
            {
                _opponentCraft.anchoredPosition = new Vector2(220f, 0f);
                _opponentCraft.localRotation = Quaternion.identity;
            }
            SetActiveSafe(_projectile, false);
            SetActiveSafe(_burstBox, false);
        }

        private static void SetActiveSafe(RectTransform rt, bool active)
        {
            if (rt != null && rt.gameObject.activeSelf != active)
                rt.gameObject.SetActive(active);
        }
    }
}
