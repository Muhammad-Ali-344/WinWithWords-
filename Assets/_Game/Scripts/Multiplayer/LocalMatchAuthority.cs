using System;
using System.Collections.Generic;
using WinWithWords.Core;
using WinWithWords.Questions;

namespace WinWithWords.Multiplayer
{
    /// <summary>
    /// Deterministic pure-C# authoritative 1v1 match simulator for Phase 1 feasibility and automated tests.
    /// Implements the exact server-authoritative contract:
    /// - Gates start on both players connected and ready
    /// - Broadcasts synchronized questions WITHOUT correctAnswerIndex
    /// - Locks first answer per player; rejects duplicates, stale indices, and late submissions
    /// - Reveals correctAnswerIndex & authoritative scores only on QuestionCompleted
    /// </summary>
    public sealed class LocalMatchAuthority
    {
        public const string AuthoritySenderId = "AUTHORITY";

        private readonly string _matchId;
        private readonly MatchConfig _config;
        private readonly ScoreCalculator _scoreCalculator;
        private readonly IReadOnlyList<QuestionRecord> _matchQuestions;
        private readonly Dictionary<string, PlayerSummary> _players = new Dictionary<string, PlayerSummary>();
        private readonly HashSet<string> _connectedPlayers = new HashSet<string>();
        private readonly HashSet<string> _readyPlayers = new HashSet<string>();
        private readonly Dictionary<string, int> _totalScores = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _correctCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, AnswerSubmissionRecord> _currentQuestionAnswers =
            new Dictionary<string, AnswerSubmissionRecord>();

        private readonly EventSequencer _inboundSequencer;
        private long _authoritySequence;
        private int _currentQuestionIndex = -1;
        private long _currentQuestionStartMs;
        private long _currentQuestionDeadlineMs;

        public MatchStateMachine StateMachine { get; }
        public int CurrentQuestionIndex => _currentQuestionIndex;

        public event Action<MatchEventEnvelope> BroadcastEvent;

        private sealed class AnswerSubmissionRecord
        {
            public int SelectedOptionIndex;
            public long ReceivedServerTimeMs;
        }

        public LocalMatchAuthority(
            string matchId,
            MatchConfig config,
            IReadOnlyList<PlayerSummary> players,
            IReadOnlyList<QuestionRecord> matchQuestions)
        {
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("MatchId is required.", nameof(matchId));
            if (players == null || players.Count != 2)
                throw new ArgumentException("Win With Words requires exactly 2 players.", nameof(players));
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            if (matchQuestions == null || matchQuestions.Count != config.QuestionsPerMatch)
                throw new ArgumentException($"Expected exactly {config.QuestionsPerMatch} match questions.", nameof(matchQuestions));

            _matchId = matchId;
            _config = config;
            _scoreCalculator = new ScoreCalculator(config);
            _matchQuestions = matchQuestions;
            StateMachine = new MatchStateMachine(MatchState.WaitingForPlayers);

            var authorizedIds = new List<string>(2);
            foreach (PlayerSummary p in players)
            {
                _players[p.PlayerId] = p;
                _totalScores[p.PlayerId] = 0;
                _correctCounts[p.PlayerId] = 0;
                authorizedIds.Add(p.PlayerId);
            }

            _inboundSequencer = new EventSequencer(matchId, authorizedIds);
        }

        public EventValidationStatus HandleClientEvent(MatchEventEnvelope envelope, long serverNowMs)
        {
            EventValidationStatus validation = _inboundSequencer.ValidateInbound(envelope);
            if (validation != EventValidationStatus.Accepted)
                return validation;

            switch (envelope.EventType)
            {
                case MatchEventType.PlayerConnected:
                    _connectedPlayers.Add(envelope.SenderPlayerId);
                    Emit(MatchEventType.PlayerConnected, -1, serverNowMs, envelope.SenderPlayerId);
                    return EventValidationStatus.Accepted;

                case MatchEventType.PlayerReady:
                    if (!_connectedPlayers.Contains(envelope.SenderPlayerId))
                        _connectedPlayers.Add(envelope.SenderPlayerId);

                    _readyPlayers.Add(envelope.SenderPlayerId);
                    Emit(MatchEventType.PlayerReady, -1, serverNowMs, envelope.SenderPlayerId);

                    if (_readyPlayers.Count == 2 && StateMachine.CurrentState == MatchState.WaitingForPlayers)
                    {
                        StateMachine.TransitionTo(MatchState.Ready);
                        StateMachine.TransitionTo(MatchState.Countdown);
                        var playerList = new List<PlayerSummary>(_players.Values);
                        Emit(
                            MatchEventType.MatchStarted,
                            -1,
                            serverNowMs,
                            new MatchStartedPayload(
                                _config.QuestionsPerMatch,
                                _config.QuestionDurationMs,
                                _config.CountdownDurationMs,
                                playerList));
                    }
                    return EventValidationStatus.Accepted;

                case MatchEventType.AnswerSubmitted:
                    return HandleAnswerSubmitted(envelope, serverNowMs);

                default:
                    return EventValidationStatus.Accepted;
            }
        }

        public void StartNextQuestion(long serverNowMs)
        {
            if (StateMachine.CurrentState != MatchState.Countdown
                && StateMachine.CurrentState != MatchState.QuestionCompleted)
            {
                throw new InvalidOperationException($"Cannot start question in state {StateMachine.CurrentState}.");
            }

            _currentQuestionIndex++;
            if (_currentQuestionIndex >= _matchQuestions.Count)
                throw new InvalidOperationException("All match questions have already been played.");

            _currentQuestionAnswers.Clear();
            _currentQuestionStartMs = serverNowMs;
            _currentQuestionDeadlineMs = serverNowMs + _config.QuestionDurationMs;

            StateMachine.TransitionTo(MatchState.QuestionActive);

            QuestionRecord q = _matchQuestions[_currentQuestionIndex];
            ClientQuestionView safeView = q.ToClientView(_currentQuestionIndex);

            Emit(
                MatchEventType.QuestionStarted,
                _currentQuestionIndex,
                serverNowMs,
                new QuestionStartedPayload(
                    safeView.QuestionIndex,
                    safeView.Id,
                    safeView.Category,
                    safeView.Difficulty,
                    safeView.QuestionText,
                    safeView.Options,
                    _currentQuestionStartMs,
                    _currentQuestionDeadlineMs));
        }

        public void CompleteCurrentQuestion(long serverNowMs)
        {
            if (StateMachine.CurrentState != MatchState.QuestionActive
                && StateMachine.CurrentState != MatchState.AnswerLocked)
            {
                throw new InvalidOperationException($"Cannot complete question in state {StateMachine.CurrentState}.");
            }

            QuestionRecord q = _matchQuestions[_currentQuestionIndex];
            var results = new List<PlayerQuestionResult>(2);

            foreach (string playerId in _players.Keys)
            {
                if (_currentQuestionAnswers.TryGetValue(playerId, out AnswerSubmissionRecord submission))
                {
                    bool isCorrect = submission.SelectedOptionIndex == q.correctAnswerIndex;
                    int remainingMs = _scoreCalculator.CalculateAuthoritativeRemainingMs(
                        _currentQuestionDeadlineMs,
                        submission.ReceivedServerTimeMs);
                    int points = _scoreCalculator.CalculateQuestionScore(isCorrect, false, remainingMs);

                    _totalScores[playerId] += points;
                    if (isCorrect)
                        _correctCounts[playerId]++;

                    results.Add(new PlayerQuestionResult(
                        playerId,
                        submission.SelectedOptionIndex,
                        isCorrect,
                        points,
                        remainingMs));
                }
                else
                {
                    results.Add(new PlayerQuestionResult(playerId, null, false, 0, 0));
                }
            }

            StateMachine.TransitionTo(MatchState.QuestionCompleted);

            Emit(
                MatchEventType.QuestionCompleted,
                _currentQuestionIndex,
                serverNowMs,
                new QuestionCompletedPayload(_currentQuestionIndex, q.correctAnswerIndex, results));

            var scoreEntries = BuildScoreEntries();
            Emit(MatchEventType.ScoreUpdated, _currentQuestionIndex, serverNowMs, new ScoreUpdatedPayload(scoreEntries));

            if (_currentQuestionIndex == _matchQuestions.Count - 1)
            {
                CompleteMatch(serverNowMs, scoreEntries);
            }
        }

        private EventValidationStatus HandleAnswerSubmitted(MatchEventEnvelope envelope, long serverNowMs)
        {
            if (StateMachine.CurrentState != MatchState.QuestionActive)
                return EventValidationStatus.RejectedStaleQuestionIndex;

            if (envelope.QuestionIndex != _currentQuestionIndex)
                return EventValidationStatus.RejectedStaleQuestionIndex;

            if (!(envelope.Payload is AnswerSubmittedPayload payload))
                return EventValidationStatus.RejectedInvalidOptionIndex;

            if (payload.QuestionIndex != _currentQuestionIndex)
                return EventValidationStatus.RejectedStaleQuestionIndex;

            if (payload.SelectedOptionIndex < 0 || payload.SelectedOptionIndex >= _config.OptionsPerQuestion)
                return EventValidationStatus.RejectedInvalidOptionIndex;

            if (_currentQuestionAnswers.ContainsKey(envelope.SenderPlayerId))
                return EventValidationStatus.RejectedAlreadyLocked;

            if (serverNowMs > _currentQuestionDeadlineMs)
                return EventValidationStatus.RejectedLateSubmission;

            _currentQuestionAnswers[envelope.SenderPlayerId] = new AnswerSubmissionRecord
            {
                SelectedOptionIndex = payload.SelectedOptionIndex,
                ReceivedServerTimeMs = serverNowMs
            };

            if (_config.AllowEarlyQuestionTransition && _currentQuestionAnswers.Count == 2)
            {
                CompleteCurrentQuestion(serverNowMs);
            }

            return EventValidationStatus.Accepted;
        }

        private void CompleteMatch(long serverNowMs, IReadOnlyList<PlayerScoreEntry> finalScores)
        {
            StateMachine.TransitionTo(MatchState.MatchCompleted);

            PlayerScoreEntry p0 = finalScores[0];
            PlayerScoreEntry p1 = finalScores[1];
            bool isTie = p0.TotalScore == p1.TotalScore;
            string winnerId = isTie
                ? null
                : (p0.TotalScore > p1.TotalScore ? p0.PlayerId : p1.PlayerId);

            Emit(
                MatchEventType.MatchCompleted,
                _currentQuestionIndex,
                serverNowMs,
                new MatchCompletedPayload(finalScores, winnerId, isTie));
        }

        private List<PlayerScoreEntry> BuildScoreEntries()
        {
            var entries = new List<PlayerScoreEntry>(_players.Count);
            foreach (string playerId in _players.Keys)
            {
                entries.Add(new PlayerScoreEntry(playerId, _totalScores[playerId], _correctCounts[playerId]));
            }
            return entries;
        }

        private void Emit(MatchEventType eventType, int questionIndex, long serverNowMs, object payload)
        {
            _authoritySequence++;
            var envelope = new MatchEventEnvelope(
                eventType,
                _matchId,
                AuthoritySenderId,
                questionIndex,
                _authoritySequence,
                serverNowMs,
                payload);
            BroadcastEvent?.Invoke(envelope);
        }
    }
}
