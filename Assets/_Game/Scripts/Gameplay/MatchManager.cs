using System;
using WinWithWords.Core;
using WinWithWords.Multiplayer;
using WinWithWords.Skillz;

namespace WinWithWords.Gameplay
{
    public sealed class MatchFinalSummary
    {
        public string MatchId { get; }
        public string LocalPlayerName { get; }
        public string OpponentPlayerName { get; }
        public int LocalScore { get; }
        public int OpponentScore { get; }
        public int LocalCorrectCount { get; }
        public int OpponentCorrectCount { get; }
        public int TotalQuestions { get; }
        public MatchOutcome Outcome { get; }
        public bool IsMockSession { get; }
        public SkillzScoreSubmissionResult SubmissionResult { get; }

        public MatchFinalSummary(
            string matchId,
            string localPlayerName,
            string opponentPlayerName,
            int localScore,
            int opponentScore,
            int localCorrectCount,
            int opponentCorrectCount,
            int totalQuestions,
            MatchOutcome outcome,
            bool isMockSession,
            SkillzScoreSubmissionResult submissionResult)
        {
            MatchId = matchId;
            LocalPlayerName = localPlayerName;
            OpponentPlayerName = opponentPlayerName;
            LocalScore = localScore;
            OpponentScore = opponentScore;
            LocalCorrectCount = localCorrectCount;
            OpponentCorrectCount = opponentCorrectCount;
            TotalQuestions = totalQuestions;
            Outcome = outcome;
            IsMockSession = isMockSession;
            SubmissionResult = submissionResult;
        }
    }

    /// <summary>
    /// Core gameplay session coordinator for Win With Words.
    /// Depends ONLY on ISkillzService (Contracts), IMultiplayerTransport, and Core pure-C# rules.
    /// Never references MockSkillzService directly, allowing zero-rewrite replacement with the real Skillz SDK.
    /// </summary>
    public sealed class MatchManager : IDisposable
    {
        private readonly ISkillzService _skillzService;
        private readonly IMultiplayerTransport _transport;
        private readonly MatchConfig _config;
        private readonly MatchStateMachine _stateMachine;
        private readonly MatchTimerController _questionTimer;

        private SkillzMatchInfo _matchInfo;
        private long _outboundSequence;
        private long _localElapsedMs;
        private long _countdownTargetMs;
        private bool _inPreMatchCountdown;
        private bool _hasSubmittedFinalScore;
        private bool _isDisposed;

        public MatchState CurrentState => _stateMachine.CurrentState;
        public MatchConfig Config => _config;
        public MatchTimerController QuestionTimer => _questionTimer;
        public SkillzMatchInfo ActiveMatchInfo => _matchInfo;

        public int CurrentQuestionIndex { get; private set; } = -1;
        public QuestionStartedPayload CurrentQuestion { get; private set; }
        public bool HasLockedLocalAnswer { get; private set; }
        public int? LocalLockedOptionIndex { get; private set; }
        public int LocalScore { get; private set; }
        public int OpponentScore { get; private set; }
        public int LocalCorrectCount { get; private set; }
        public int OpponentCorrectCount { get; private set; }
        public MatchOutcome FinalOutcome { get; private set; }
        public MatchFinalSummary FinalSummary { get; private set; }
        public bool HasSubmittedFinalScore => _hasSubmittedFinalScore;

        public event Action<MatchState, MatchState> StateChanged;
        public event Action<SkillzMatchInfo> VersusPresented;
        public event Action<int> MatchCountdownUpdated;
        public event Action<QuestionStartedPayload> QuestionPresented;
        public event Action<int, int> LocalAnswerLocked;
        public event Action<QuestionCompletedPayload> QuestionRevealed;
        public event Action<int, int> ScoresUpdated;
        public event Action<MatchFinalSummary> MatchFinished;
        public event Action<string> ErrorOccurred;

        public MatchManager(
            ISkillzService skillzService,
            IMultiplayerTransport transport,
            MatchConfig config = null)
        {
            _skillzService = skillzService ?? throw new ArgumentNullException(nameof(skillzService));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _config = config ?? MatchConfig.CreateProposedDefaults();

            _stateMachine = new MatchStateMachine(MatchState.WaitingForPlayers);
            _questionTimer = new MatchTimerController();

            _stateMachine.StateChanged += HandleStateChanged;
            _transport.EventReceived += HandleTransportEvent;
            _transport.TransportError += HandleTransportError;
        }

        public void StartMatchSession(SkillzMatchInfo matchInfo)
        {
            EnsureNotDisposed();
            if (matchInfo == null)
                throw new ArgumentNullException(nameof(matchInfo));

            _matchInfo = matchInfo;
            _outboundSequence = 0;
            _localElapsedMs = 0;
            _hasSubmittedFinalScore = false;
            CurrentQuestionIndex = -1;
            CurrentQuestion = null;
            HasLockedLocalAnswer = false;
            LocalLockedOptionIndex = null;
            LocalScore = 0;
            OpponentScore = 0;
            LocalCorrectCount = 0;
            OpponentCorrectCount = 0;
            FinalOutcome = MatchOutcome.None;
            FinalSummary = null;

            VersusPresented?.Invoke(_matchInfo);

            _transport.Connect(_matchInfo.MatchId, _matchInfo.LocalPlayerId, _matchInfo.ConnectionToken);

            SendClientEvent(MatchEventType.PlayerConnected, -1, null);
            SendClientEvent(MatchEventType.PlayerReady, -1, null);
        }

        /// <summary>
        /// Locks the local player's answer immediately and dispatches AnswerSubmitted.
        /// Rejects duplicate attempts, invalid indices, or answers outside QuestionActive.
        /// Never reveals correctness early.
        /// </summary>
        public bool SubmitLocalAnswer(int selectedOptionIndex)
        {
            EnsureNotDisposed();

            if (_stateMachine.CurrentState != MatchState.QuestionActive)
                return false;

            if (HasLockedLocalAnswer || CurrentQuestion == null)
                return false;

            if (selectedOptionIndex < 0 || selectedOptionIndex >= _config.OptionsPerQuestion)
                return false;

            HasLockedLocalAnswer = true;
            LocalLockedOptionIndex = selectedOptionIndex;
            _stateMachine.TransitionTo(MatchState.AnswerLocked);

            LocalAnswerLocked?.Invoke(CurrentQuestion.QuestionIndex, selectedOptionIndex);
            SendClientEvent(
                MatchEventType.AnswerSubmitted,
                CurrentQuestion.QuestionIndex,
                new AnswerSubmittedPayload(CurrentQuestion.QuestionIndex, selectedOptionIndex));

            return true;
        }

        /// <summary>
        /// Advances authoritative timers. For local simulation transports, also advances the transport clock.
        /// </summary>
        public void Tick(long deltaMs, long currentAuthoritativeTimeMs)
        {
            if (_isDisposed || deltaMs <= 0)
                return;

            _localElapsedMs += deltaMs;

            if (_inPreMatchCountdown)
            {
                long remaining = Math.Max(0, _countdownTargetMs - currentAuthoritativeTimeMs);
                int sec = remaining <= 0 ? 0 : (int)Math.Ceiling(remaining / 1000.0);
                MatchCountdownUpdated?.Invoke(sec);
            }

            if (_questionTimer.IsRunning)
            {
                _questionTimer.Update(currentAuthoritativeTimeMs);
            }
        }

        public void AbortCurrentMatch(string reason)
        {
            if (_isDisposed || _stateMachine.IsTerminal)
                return;

            _questionTimer.Stop();
            _inPreMatchCountdown = false;
            FinalOutcome = MatchOutcome.Aborted;

            if (_stateMachine.CanTransitionTo(MatchState.Terminated))
                _stateMachine.TransitionTo(MatchState.Terminated);

            _skillzService.AbortMatch(reason);
            if (_transport is IMultiplayerForfeitSender forfeitSender)
                forfeitSender.SendForfeit();
            _transport.Disconnect();
            ErrorOccurred?.Invoke(reason ?? "Match aborted.");
        }

        public void RequestReturnToSkillz()
        {
            EnsureNotDisposed();
            _transport.Disconnect();
            _skillzService.ReturnToSkillz();
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _stateMachine.StateChanged -= HandleStateChanged;
            _transport.EventReceived -= HandleTransportEvent;
            _transport.TransportError -= HandleTransportError;
            _questionTimer.Stop();
            _isDisposed = true;
        }

        private void HandleTransportEvent(MatchEventEnvelope envelope)
        {
            if (_isDisposed || envelope == null || _matchInfo == null)
                return;

            if (!string.Equals(envelope.MatchId, _matchInfo.MatchId, StringComparison.Ordinal))
                return;

            switch (envelope.EventType)
            {
                case MatchEventType.MatchStarted:
                    if (_stateMachine.CurrentState == MatchState.WaitingForPlayers)
                    {
                        _stateMachine.TransitionTo(MatchState.Ready);
                        _stateMachine.TransitionTo(MatchState.Countdown);
                    }
                    var matchStarted = envelope.Payload as MatchStartedPayload;
                    int countdownMs = matchStarted != null ? matchStarted.CountdownDurationMs : _config.CountdownDurationMs;
                    _inPreMatchCountdown = true;
                    _countdownTargetMs = envelope.ServerTimestampMs + countdownMs;
                    MatchCountdownUpdated?.Invoke((int)Math.Ceiling(countdownMs / 1000.0));
                    break;

                case MatchEventType.QuestionStarted:
                    HandleQuestionStarted(envelope.Payload as QuestionStartedPayload);
                    break;

                case MatchEventType.QuestionCompleted:
                    HandleQuestionCompleted(envelope.Payload as QuestionCompletedPayload);
                    break;

                case MatchEventType.ScoreUpdated:
                    HandleScoreUpdated(envelope.Payload as ScoreUpdatedPayload);
                    break;

                case MatchEventType.PlayerDisconnected:
                    var disconnected = envelope.Payload as PlayerDisconnectedPayload;
                    if (disconnected != null)
                        ErrorOccurred?.Invoke($"Player {disconnected.DisconnectedPlayerId} disconnected (match timer continues).");
                    break;

                case MatchEventType.PlayerReconnected:
                    // Authoritative resync follows via ScoreUpdated + QuestionStarted without pausing the timer.
                    break;

                case MatchEventType.MatchCompleted:
                    HandleMatchCompleted(envelope.Payload as MatchCompletedPayload);
                    break;

                case MatchEventType.MatchTerminated:
                    var terminated = envelope.Payload as MatchTerminatedPayload;
                    AbortCurrentMatch(terminated?.Reason ?? "Match terminated by authority.");
                    break;
            }
        }

        private void HandleQuestionStarted(QuestionStartedPayload payload)
        {
            if (payload == null)
                return;

            bool isResyncSameQuestion = payload.QuestionIndex == CurrentQuestionIndex &&
                                        (_stateMachine.CurrentState == MatchState.QuestionActive ||
                                         _stateMachine.CurrentState == MatchState.AnswerLocked);

            if (!isResyncSameQuestion)
            {
                if (!_stateMachine.CanTransitionTo(MatchState.QuestionActive))
                    return;

                _inPreMatchCountdown = false;
                CurrentQuestionIndex = payload.QuestionIndex;
                CurrentQuestion = payload;
                HasLockedLocalAnswer = false;
                LocalLockedOptionIndex = null;

                _stateMachine.TransitionTo(MatchState.QuestionActive);
            }
            else
            {
                CurrentQuestion = payload;
            }

            _questionTimer.StartWindow(payload.StartServerTimeMs, payload.DeadlineServerTimeMs);

            QuestionPresented?.Invoke(payload);
        }

        private void HandleQuestionCompleted(QuestionCompletedPayload payload)
        {
            if (payload == null)
                return;

            if (!_stateMachine.CanTransitionTo(MatchState.QuestionCompleted))
                return;

            _questionTimer.Stop();
            _stateMachine.TransitionTo(MatchState.QuestionCompleted);
            QuestionRevealed?.Invoke(payload);
        }

        private void HandleScoreUpdated(ScoreUpdatedPayload payload)
        {
            if (payload == null || payload.Scores == null)
                return;

            for (int i = 0; i < payload.Scores.Count; i++)
            {
                PlayerScoreEntry entry = payload.Scores[i];
                if (string.Equals(entry.PlayerId, _matchInfo.LocalPlayerId, StringComparison.Ordinal))
                {
                    LocalScore = entry.TotalScore;
                    LocalCorrectCount = entry.CorrectCount;
                }
                else
                {
                    OpponentScore = entry.TotalScore;
                    OpponentCorrectCount = entry.CorrectCount;
                }
            }

            if (_skillzService is ISkillzLiveScoreReporter liveScoreReporter)
                liveScoreReporter.UpdatePlayersCurrentScore(LocalScore);

            ScoresUpdated?.Invoke(LocalScore, OpponentScore);
        }

        private void HandleMatchCompleted(MatchCompletedPayload payload)
        {
            if (payload == null || _hasSubmittedFinalScore)
                return;

            if (_stateMachine.CanTransitionTo(MatchState.MatchCompleted))
                _stateMachine.TransitionTo(MatchState.MatchCompleted);

            // Sync final authoritative scores
            if (payload.FinalScores != null)
            {
                for (int i = 0; i < payload.FinalScores.Count; i++)
                {
                    PlayerScoreEntry entry = payload.FinalScores[i];
                    if (string.Equals(entry.PlayerId, _matchInfo.LocalPlayerId, StringComparison.Ordinal))
                    {
                        LocalScore = entry.TotalScore;
                        LocalCorrectCount = entry.CorrectCount;
                    }
                    else
                    {
                        OpponentScore = entry.TotalScore;
                        OpponentCorrectCount = entry.CorrectCount;
                    }
                }
            }

            if (payload.IsTie)
            {
                FinalOutcome = MatchOutcome.Tie;
            }
            else if (string.Equals(payload.WinnerPlayerId, _matchInfo.LocalPlayerId, StringComparison.Ordinal))
            {
                FinalOutcome = MatchOutcome.Victory;
            }
            else
            {
                FinalOutcome = MatchOutcome.Defeat;
            }

            _hasSubmittedFinalScore = true;
            SkillzScoreSubmissionResult submissionResult = SubmitValidatedScoreToSkillz(LocalScore);

            if (_stateMachine.CanTransitionTo(MatchState.Results))
                _stateMachine.TransitionTo(MatchState.Results);

            FinalSummary = new MatchFinalSummary(
                _matchInfo.MatchId,
                _matchInfo.LocalPlayerName,
                _matchInfo.OpponentPlayerName,
                LocalScore,
                OpponentScore,
                LocalCorrectCount,
                OpponentCorrectCount,
                _config.QuestionsPerMatch,
                FinalOutcome,
                _skillzService.IsMockProvider,
                submissionResult);

            MatchFinished?.Invoke(FinalSummary);
        }

        private SkillzScoreSubmissionResult SubmitValidatedScoreToSkillz(int validatedLocalScore)
        {
            SkillzScoreSubmissionResult capturedResult = null;
            Action<SkillzScoreSubmissionResult> captureHandler = r => capturedResult = r;
            _skillzService.ScoreSubmitted += captureHandler;

            try
            {
                _skillzService.SubmitScore(
                    validatedLocalScore,
                    onSuccess: () => { },
                    onFailure: _ =>
                    {
                        // Mandatory Skillz fallback on SubmitScore failure (Section 02 & 10)
                        _skillzService.DisplayTournamentResultsWithScore(validatedLocalScore);
                    });
            }
            finally
            {
                _skillzService.ScoreSubmitted -= captureHandler;
            }

            return capturedResult ?? new SkillzScoreSubmissionResult(
                _matchInfo.MatchId,
                validatedLocalScore,
                true,
                false,
                "Submitted",
                _skillzService.IsMockProvider);
        }

        private void SendClientEvent(MatchEventType eventType, int questionIndex, object payload)
        {
            _outboundSequence++;
            var envelope = new MatchEventEnvelope(
                eventType,
                _matchInfo.MatchId,
                _matchInfo.LocalPlayerId,
                questionIndex,
                _outboundSequence,
                _localElapsedMs,
                payload);
            _transport.SendEvent(envelope);
        }

        private void HandleStateChanged(MatchState from, MatchState to)
        {
            StateChanged?.Invoke(from, to);
        }

        private void HandleTransportError(string error)
        {
            ErrorOccurred?.Invoke(error);
        }

        private void EnsureNotDisposed()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(MatchManager));
        }
    }
}
