using System;

namespace WinWithWords.Core
{
    /// <summary>
    /// Configurable competitive match parameters.
    /// Default values mirror proposed specification defaults (Sections 03, 04, 05, 28)
    /// and must be confirmed by client approval / authoritative match config for production.
    /// </summary>
    [Serializable]
    public sealed class MatchConfig
    {
        public const int ConfirmedQuestionsPerMatch = 8;
        public const int ConfirmedOptionsPerQuestion = 4;

        public int QuestionsPerMatch { get; }
        public int OptionsPerQuestion { get; }
        public int QuestionDurationMs { get; }
        public int CountdownDurationMs { get; }
        public int QuestionRevealDurationMs { get; }
        public int BaseCorrectPoints { get; }
        public int MaxSpeedBonusPoints { get; }
        public ScoreRoundingPolicy RoundingPolicy { get; }
        public bool AllowEarlyQuestionTransition { get; }
        public bool AllowTieOutcome { get; }
        public int ReconnectGraceWindowMs { get; }

        public MatchConfig(
            int questionsPerMatch = ConfirmedQuestionsPerMatch,
            int optionsPerQuestion = ConfirmedOptionsPerQuestion,
            int questionDurationMs = 10_000,
            int countdownDurationMs = 3_000,
            int questionRevealDurationMs = 2_000,
            int baseCorrectPoints = 1_000,
            int maxSpeedBonusPoints = 100,
            ScoreRoundingPolicy roundingPolicy = ScoreRoundingPolicy.Floor,
            bool allowEarlyQuestionTransition = false,
            bool allowTieOutcome = true,
            int reconnectGraceWindowMs = 15_000)
        {
            if (questionsPerMatch <= 0)
                throw new ArgumentOutOfRangeException(nameof(questionsPerMatch), "Must be positive.");
            if (optionsPerQuestion != ConfirmedOptionsPerQuestion)
                throw new ArgumentOutOfRangeException(nameof(optionsPerQuestion), "Spec confirms exactly 4 options.");
            if (questionDurationMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(questionDurationMs), "Must be positive.");
            if (countdownDurationMs < 0)
                throw new ArgumentOutOfRangeException(nameof(countdownDurationMs), "Cannot be negative.");
            if (questionRevealDurationMs < 0)
                throw new ArgumentOutOfRangeException(nameof(questionRevealDurationMs), "Cannot be negative.");
            if (baseCorrectPoints < 0)
                throw new ArgumentOutOfRangeException(nameof(baseCorrectPoints), "Cannot be negative.");
            if (maxSpeedBonusPoints < 0)
                throw new ArgumentOutOfRangeException(nameof(maxSpeedBonusPoints), "Cannot be negative.");
            if (reconnectGraceWindowMs < 0)
                throw new ArgumentOutOfRangeException(nameof(reconnectGraceWindowMs), "Cannot be negative.");

            QuestionsPerMatch = questionsPerMatch;
            OptionsPerQuestion = optionsPerQuestion;
            QuestionDurationMs = questionDurationMs;
            CountdownDurationMs = countdownDurationMs;
            QuestionRevealDurationMs = questionRevealDurationMs;
            BaseCorrectPoints = baseCorrectPoints;
            MaxSpeedBonusPoints = maxSpeedBonusPoints;
            RoundingPolicy = roundingPolicy;
            AllowEarlyQuestionTransition = allowEarlyQuestionTransition;
            AllowTieOutcome = allowTieOutcome;
            ReconnectGraceWindowMs = reconnectGraceWindowMs;
        }

        public static MatchConfig CreateProposedDefaults()
        {
            return new MatchConfig();
        }
    }
}
