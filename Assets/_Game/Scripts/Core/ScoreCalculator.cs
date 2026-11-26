using System;

namespace WinWithWords.Core
{
    /// <summary>
    /// Pure, deterministic score calculator implementing configurable parameters from Section 05.
    /// Proposed default: 1,000 points for a correct answer + up to 100 speed-bonus points;
    /// wrong, unanswered, or late answers always receive 0.
    /// </summary>
    public sealed class ScoreCalculator
    {
        private readonly MatchConfig _config;

        public ScoreCalculator(MatchConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public int MaxQuestionScore => _config.BaseCorrectPoints + _config.MaxSpeedBonusPoints;

        public int MaxTheoreticalMatchScore => MaxQuestionScore * _config.QuestionsPerMatch;

        /// <summary>
        /// Calculates points awarded for a single question based on authoritative remaining time.
        /// </summary>
        public int CalculateQuestionScore(bool isCorrect, bool isLateOrUnanswered, int remainingTimeMs)
        {
            if (!isCorrect || isLateOrUnanswered)
                return 0;

            int clampedRemainingMs = Clamp(remainingTimeMs, 0, _config.QuestionDurationMs);
            double ratio = (double)clampedRemainingMs / _config.QuestionDurationMs;
            double rawBonus = ratio * _config.MaxSpeedBonusPoints;

            int speedBonus;
            switch (_config.RoundingPolicy)
            {
                case ScoreRoundingPolicy.Floor:
                    speedBonus = (int)Math.Floor(rawBonus);
                    break;
                case ScoreRoundingPolicy.RoundNearest:
                    speedBonus = (int)Math.Round(rawBonus, MidpointRounding.AwayFromZero);
                    break;
                case ScoreRoundingPolicy.Ceiling:
                    speedBonus = (int)Math.Ceiling(rawBonus);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            speedBonus = Clamp(speedBonus, 0, _config.MaxSpeedBonusPoints);
            return _config.BaseCorrectPoints + speedBonus;
        }

        /// <summary>
        /// Calculates remaining time in milliseconds from authoritative server timestamps.
        /// Device clocks must never be passed here for competitive scoring.
        /// </summary>
        public int CalculateAuthoritativeRemainingMs(long deadlineServerTimeMs, long receivedServerTimeMs)
        {
            long remaining = deadlineServerTimeMs - receivedServerTimeMs;
            if (remaining <= 0)
                return 0;

            return remaining > _config.QuestionDurationMs
                ? _config.QuestionDurationMs
                : (int)remaining;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
