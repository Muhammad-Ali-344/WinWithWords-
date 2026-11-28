using System;
using WinWithWords.Core;
using WinWithWords.Questions;

namespace WinWithWords.Gameplay
{
    public sealed class SimulatedOpponentConfig
    {
        public double AccuracyProbability { get; set; } = 0.70;
        public double NoAnswerProbability { get; set; } = 0.05;
        public int MinReactionMs { get; set; } = 1_800;
        public int MaxReactionMs { get; set; } = 7_500;
        public int? DeterministicSeed { get; set; }

        public static SimulatedOpponentConfig CreateDefault()
        {
            return new SimulatedOpponentConfig();
        }
    }

    /// <summary>
    /// Local development-only [MOCK] opponent simulator.
    /// Plans at most one answer per question window with realistic reaction timing.
    /// Never used in real online multiplayer matches.
    /// </summary>
    public sealed class SimulatedOpponent
    {
        private readonly SimulatedOpponentConfig _config;
        private readonly Random _rng;
        private int _plannedQuestionIndex = -1;
        private int? _plannedOptionIndex;
        private long _plannedSubmitTimeMs;
        private bool _hasSubmittedCurrentQuestion;

        public string PlayerId { get; }
        public string DisplayName { get; }
        public bool IsMockOpponent => true;

        public SimulatedOpponent(string playerId, string displayName, SimulatedOpponentConfig config = null)
        {
            if (string.IsNullOrWhiteSpace(playerId))
                throw new ArgumentException("PlayerId is required.", nameof(playerId));

            PlayerId = playerId;
            DisplayName = string.IsNullOrWhiteSpace(displayName)
                ? "[MOCK] Opponent"
                : (displayName.Contains("[MOCK]") ? displayName : $"[MOCK] {displayName}");
            _config = config ?? SimulatedOpponentConfig.CreateDefault();
            _rng = _config.DeterministicSeed.HasValue
                ? new Random(_config.DeterministicSeed.Value)
                : new Random();
        }

        public void PlanForQuestion(
            int questionIndex,
            QuestionRecord authoritativeRecord,
            long questionStartTimeMs,
            long questionDeadlineTimeMs)
        {
            if (authoritativeRecord == null)
                throw new ArgumentNullException(nameof(authoritativeRecord));

            _plannedQuestionIndex = questionIndex;
            _hasSubmittedCurrentQuestion = false;

            if (_rng.NextDouble() < _config.NoAnswerProbability)
            {
                _plannedOptionIndex = null;
                _plannedSubmitTimeMs = long.MaxValue;
                return;
            }

            int durationMs = (int)Math.Max(500, questionDeadlineTimeMs - questionStartTimeMs);
            int minDelay = Math.Min(_config.MinReactionMs, durationMs - 250);
            int maxDelay = Math.Min(Math.Max(_config.MaxReactionMs, minDelay + 1), durationMs - 100);
            int reactionMs = _rng.Next(Math.Max(100, minDelay), Math.Max(101, maxDelay));
            _plannedSubmitTimeMs = questionStartTimeMs + reactionMs;

            bool answerCorrectly = _rng.NextDouble() < _config.AccuracyProbability;
            if (answerCorrectly)
            {
                _plannedOptionIndex = authoritativeRecord.correctAnswerIndex;
            }
            else
            {
                int wrongOffset = _rng.Next(1, MatchConfig.ConfirmedOptionsPerQuestion);
                _plannedOptionIndex = (authoritativeRecord.correctAnswerIndex + wrongOffset)
                                      % MatchConfig.ConfirmedOptionsPerQuestion;
            }
        }

        public bool TryDequeueScheduledAnswer(int currentQuestionIndex, long serverNowMs, out int selectedOptionIndex)
        {
            selectedOptionIndex = -1;
            if (_hasSubmittedCurrentQuestion
                || _plannedQuestionIndex != currentQuestionIndex
                || !_plannedOptionIndex.HasValue
                || serverNowMs < _plannedSubmitTimeMs)
            {
                return false;
            }

            _hasSubmittedCurrentQuestion = true;
            selectedOptionIndex = _plannedOptionIndex.Value;
            return true;
        }
    }
}
