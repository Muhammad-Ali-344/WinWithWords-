using System;
using System.Collections.Generic;

namespace WinWithWords.Core
{
    /// <summary>
    /// All 11 real-time match event types specified in Developer Specification Section 08.
    /// </summary>
    public enum MatchEventType
    {
        PlayerConnected = 0,
        PlayerReady = 1,
        MatchStarted = 2,
        QuestionStarted = 3,
        AnswerSubmitted = 4,
        QuestionCompleted = 5,
        ScoreUpdated = 6,
        PlayerDisconnected = 7,
        PlayerReconnected = 8,
        MatchCompleted = 9,
        MatchTerminated = 10
    }

    public enum EventValidationStatus
    {
        Accepted = 0,
        RejectedInvalidMatchId = 1,
        RejectedInvalidPlayerId = 2,
        RejectedDuplicateOrStaleSequence = 3,
        RejectedStaleQuestionIndex = 4,
        RejectedAlreadyLocked = 5,
        RejectedLateSubmission = 6,
        RejectedInvalidOptionIndex = 7
    }

    /// <summary>
    /// Common validated envelope for all event-based networking messages (Section 07).
    /// </summary>
    [Serializable]
    public sealed class MatchEventEnvelope
    {
        public MatchEventType EventType { get; }
        public string MatchId { get; }
        public string SenderPlayerId { get; }
        public int QuestionIndex { get; }
        public long SequenceNumber { get; }
        public long ServerTimestampMs { get; }
        public object Payload { get; }

        public MatchEventEnvelope(
            MatchEventType eventType,
            string matchId,
            string senderPlayerId,
            int questionIndex,
            long sequenceNumber,
            long serverTimestampMs,
            object payload = null)
        {
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("MatchId is required.", nameof(matchId));
            if (string.IsNullOrWhiteSpace(senderPlayerId))
                throw new ArgumentException("SenderPlayerId is required.", nameof(senderPlayerId));
            if (sequenceNumber < 0)
                throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "SequenceNumber cannot be negative.");

            EventType = eventType;
            MatchId = matchId;
            SenderPlayerId = senderPlayerId;
            QuestionIndex = questionIndex;
            SequenceNumber = sequenceNumber;
            ServerTimestampMs = serverTimestampMs;
            Payload = payload;
        }
    }

    public sealed class PlayerSummary
    {
        public string PlayerId { get; }
        public string DisplayName { get; }
        public string AvatarUrl { get; }

        public PlayerSummary(string playerId, string displayName, string avatarUrl = null)
        {
            PlayerId = playerId;
            DisplayName = displayName;
            AvatarUrl = avatarUrl;
        }
    }

    public sealed class MatchStartedPayload
    {
        public int TotalQuestions { get; }
        public int QuestionDurationMs { get; }
        public int CountdownDurationMs { get; }
        public IReadOnlyList<PlayerSummary> Players { get; }

        public MatchStartedPayload(
            int totalQuestions,
            int questionDurationMs,
            int countdownDurationMs,
            IReadOnlyList<PlayerSummary> players)
        {
            TotalQuestions = totalQuestions;
            QuestionDurationMs = questionDurationMs;
            CountdownDurationMs = countdownDurationMs;
            Players = players;
        }
    }

    /// <summary>
    /// Broadcast when a synchronized question window opens.
    /// Deliberately excludes correctAnswerIndex to prevent premature client disclosure (Section 06).
    /// </summary>
    public sealed class QuestionStartedPayload
    {
        public int QuestionIndex { get; }
        public string QuestionId { get; }
        public string Category { get; }
        public string Difficulty { get; }
        public string QuestionText { get; }
        public IReadOnlyList<string> Options { get; }
        public long StartServerTimeMs { get; }
        public long DeadlineServerTimeMs { get; }

        public QuestionStartedPayload(
            int questionIndex,
            string questionId,
            string category,
            string difficulty,
            string questionText,
            IReadOnlyList<string> options,
            long startServerTimeMs,
            long deadlineServerTimeMs)
        {
            QuestionIndex = questionIndex;
            QuestionId = questionId;
            Category = category;
            Difficulty = difficulty;
            QuestionText = questionText;
            Options = options;
            StartServerTimeMs = startServerTimeMs;
            DeadlineServerTimeMs = deadlineServerTimeMs;
        }
    }

    public sealed class AnswerSubmittedPayload
    {
        public int QuestionIndex { get; }
        public int SelectedOptionIndex { get; }

        public AnswerSubmittedPayload(int questionIndex, int selectedOptionIndex)
        {
            QuestionIndex = questionIndex;
            SelectedOptionIndex = selectedOptionIndex;
        }
    }

    public sealed class PlayerQuestionResult
    {
        public string PlayerId { get; }
        public int? SelectedOptionIndex { get; }
        public bool IsCorrect { get; }
        public int PointsAwarded { get; }
        public int RemainingTimeMs { get; }

        public PlayerQuestionResult(
            string playerId,
            int? selectedOptionIndex,
            bool isCorrect,
            int pointsAwarded,
            int remainingTimeMs)
        {
            PlayerId = playerId;
            SelectedOptionIndex = selectedOptionIndex;
            IsCorrect = isCorrect;
            PointsAwarded = pointsAwarded;
            RemainingTimeMs = remainingTimeMs;
        }
    }

    public sealed class QuestionCompletedPayload
    {
        public int QuestionIndex { get; }
        public int CorrectAnswerIndex { get; }
        public IReadOnlyList<PlayerQuestionResult> PlayerResults { get; }

        public QuestionCompletedPayload(
            int questionIndex,
            int correctAnswerIndex,
            IReadOnlyList<PlayerQuestionResult> playerResults)
        {
            QuestionIndex = questionIndex;
            CorrectAnswerIndex = correctAnswerIndex;
            PlayerResults = playerResults;
        }
    }

    public sealed class PlayerScoreEntry
    {
        public string PlayerId { get; }
        public int TotalScore { get; }
        public int CorrectCount { get; }

        public PlayerScoreEntry(string playerId, int totalScore, int correctCount)
        {
            PlayerId = playerId;
            TotalScore = totalScore;
            CorrectCount = correctCount;
        }
    }

    public sealed class ScoreUpdatedPayload
    {
        public IReadOnlyList<PlayerScoreEntry> Scores { get; }

        public ScoreUpdatedPayload(IReadOnlyList<PlayerScoreEntry> scores)
        {
            Scores = scores;
        }
    }

    public sealed class PlayerDisconnectedPayload
    {
        public string DisconnectedPlayerId { get; }
        public long GraceDeadlineServerTimeMs { get; }

        public PlayerDisconnectedPayload(string disconnectedPlayerId, long graceDeadlineServerTimeMs)
        {
            DisconnectedPlayerId = disconnectedPlayerId;
            GraceDeadlineServerTimeMs = graceDeadlineServerTimeMs;
        }
    }

    public sealed class PlayerReconnectedPayload
    {
        public string ReconnectedPlayerId { get; }
        public MatchState ResyncedState { get; }
        public int CurrentQuestionIndex { get; }

        public PlayerReconnectedPayload(
            string reconnectedPlayerId,
            MatchState resyncedState,
            int currentQuestionIndex)
        {
            ReconnectedPlayerId = reconnectedPlayerId;
            ResyncedState = resyncedState;
            CurrentQuestionIndex = currentQuestionIndex;
        }
    }

    public sealed class MatchCompletedPayload
    {
        public IReadOnlyList<PlayerScoreEntry> FinalScores { get; }
        public string WinnerPlayerId { get; }
        public bool IsTie { get; }

        public MatchCompletedPayload(
            IReadOnlyList<PlayerScoreEntry> finalScores,
            string winnerPlayerId,
            bool isTie)
        {
            FinalScores = finalScores;
            WinnerPlayerId = winnerPlayerId;
            IsTie = isTie;
        }
    }

    public sealed class MatchTerminatedPayload
    {
        public string Reason { get; }
        public bool ShouldAbortSkillzMatch { get; }

        public MatchTerminatedPayload(string reason, bool shouldAbortSkillzMatch)
        {
            Reason = reason;
            ShouldAbortSkillzMatch = shouldAbortSkillzMatch;
        }
    }
}
