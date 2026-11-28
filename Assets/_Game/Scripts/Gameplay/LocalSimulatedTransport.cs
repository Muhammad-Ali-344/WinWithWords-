using System;
using System.Collections.Generic;
using WinWithWords.Core;
using WinWithWords.Multiplayer;
using WinWithWords.Questions;

namespace WinWithWords.Gameplay
{
    /// <summary>
    /// Local in-process implementation of IMultiplayerTransport backed by LocalMatchAuthority
    /// and SimulatedOpponent for playable greybox development and deterministic tests.
    ///
    /// IMPORTANT: This is a local simulation ONLY, NOT real online networking.
    /// Real networking architecture remains unlocked until Skillz compatibility is verified.
    /// </summary>
    public sealed class LocalSimulatedTransport : IMultiplayerTransport
    {
        private readonly MatchConfig _config;
        private readonly IReadOnlyList<QuestionRecord> _matchQuestions;
        private readonly PlayerSummary _localPlayer;
        private readonly SimulatedOpponent _opponent;
        private readonly long _initialDelayBeforeCountdownMs;

        private LocalMatchAuthority _authority;
        private long _serverClockMs;
        private long _opponentSequence;
        private long _countdownEndMs;
        private long _currentQuestionDeadlineMs;
        private long _revealEndMs;
        private bool _inCountdown;
        private bool _inQuestionWindow;
        private bool _inRevealWindow;
        private bool _isDisposed;

        public bool IsLocalSimulation => true;
        public ConnectionState State { get; private set; }
        public string LocalPlayerId => _localPlayer.PlayerId;
        public string ActiveMatchId { get; private set; }
        public long CurrentServerTimeMs => _serverClockMs;
        public EventValidationStatus LastLocalEventValidationStatus { get; private set; }

        public event Action<ConnectionState> ConnectionStateChanged;
        public event Action<MatchEventEnvelope> EventReceived;
        public event Action<string> TransportError;

        public LocalSimulatedTransport(
            MatchConfig config,
            IReadOnlyList<QuestionRecord> matchQuestions,
            PlayerSummary localPlayer,
            SimulatedOpponent opponent,
            long initialServerTimeMs = 1_000,
            long initialDelayBeforeCountdownMs = 0)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _matchQuestions = matchQuestions ?? throw new ArgumentNullException(nameof(matchQuestions));
            _localPlayer = localPlayer ?? throw new ArgumentNullException(nameof(localPlayer));
            _opponent = opponent ?? throw new ArgumentNullException(nameof(opponent));
            _serverClockMs = initialServerTimeMs;
            _initialDelayBeforeCountdownMs = Math.Max(0, initialDelayBeforeCountdownMs);
            State = ConnectionState.Disconnected;
        }

        public void Connect(string matchId, string localPlayerId, string connectionToken)
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(LocalSimulatedTransport));
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("MatchId is required.", nameof(matchId));

            ActiveMatchId = matchId;
            SetState(ConnectionState.Connecting);

            var players = new[]
            {
                _localPlayer,
                new PlayerSummary(_opponent.PlayerId, _opponent.DisplayName)
            };

            _authority = new LocalMatchAuthority(matchId, _config, players, _matchQuestions);
            _authority.BroadcastEvent += OnAuthorityBroadcast;

            SetState(ConnectionState.Connected);

            // Simulate both players connecting & readying up to gate match start cleanly
            _authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerConnected, matchId, _opponent.PlayerId, -1, ++_opponentSequence, _serverClockMs),
                _serverClockMs);
            _authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerReady, matchId, _opponent.PlayerId, -1, ++_opponentSequence, _serverClockMs),
                _serverClockMs);
        }

        public void SendEvent(MatchEventEnvelope envelope)
        {
            if (_isDisposed || State != ConnectionState.Connected || _authority == null)
            {
                TransportError?.Invoke("[MOCK LOCAL SIM] Cannot send event while disconnected.");
                return;
            }

            if (envelope == null)
                return;

            LastLocalEventValidationStatus = _authority.HandleClientEvent(envelope, _serverClockMs);
        }

        /// <summary>
        /// Advances the authoritative local simulation clock by <paramref name="deltaMs"/> milliseconds.
        /// Drives countdown expiry, simulated opponent submissions, question deadlines, and reveal transitions.
        /// </summary>
        public void AdvanceTime(long deltaMs)
        {
            if (_isDisposed || State != ConnectionState.Connected || _authority == null || deltaMs <= 0)
                return;

            _serverClockMs += deltaMs;

            if (_inCountdown && _serverClockMs >= _countdownEndMs)
            {
                _inCountdown = false;
                _authority.StartNextQuestion(_serverClockMs);
                return;
            }

            if (_inQuestionWindow)
            {
                int qIdx = _authority.CurrentQuestionIndex;
                if (_opponent.TryDequeueScheduledAnswer(qIdx, _serverClockMs, out int oppChoice))
                {
                    _authority.HandleClientEvent(
                        new MatchEventEnvelope(
                            MatchEventType.AnswerSubmitted,
                            ActiveMatchId,
                            _opponent.PlayerId,
                            qIdx,
                            ++_opponentSequence,
                            _serverClockMs,
                            new AnswerSubmittedPayload(qIdx, oppChoice)),
                        _serverClockMs);
                }

                // Question might have completed early if AllowEarlyQuestionTransition == true
                if (_inQuestionWindow && _serverClockMs >= _currentQuestionDeadlineMs)
                {
                    _authority.CompleteCurrentQuestion(_serverClockMs);
                }
                return;
            }

            if (_inRevealWindow && _serverClockMs >= _revealEndMs)
            {
                _inRevealWindow = false;
                if (_authority.StateMachine.CurrentState == MatchState.QuestionCompleted)
                {
                    _authority.StartNextQuestion(_serverClockMs);
                }
            }
        }

        public void Disconnect()
        {
            if (_authority != null)
            {
                _authority.BroadcastEvent -= OnAuthorityBroadcast;
                _authority = null;
            }

            _inCountdown = false;
            _inQuestionWindow = false;
            _inRevealWindow = false;
            SetState(ConnectionState.Disconnected);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Disconnect();
            _isDisposed = true;
        }

        private void OnAuthorityBroadcast(MatchEventEnvelope envelope)
        {
            switch (envelope.EventType)
            {
                case MatchEventType.MatchStarted:
                    _inCountdown = true;
                    _countdownEndMs = _serverClockMs + _initialDelayBeforeCountdownMs + _config.CountdownDurationMs;
                    break;

                case MatchEventType.QuestionStarted:
                    var started = (QuestionStartedPayload)envelope.Payload;
                    _inQuestionWindow = true;
                    _inRevealWindow = false;
                    _currentQuestionDeadlineMs = started.DeadlineServerTimeMs;
                    _opponent.PlanForQuestion(
                        started.QuestionIndex,
                        _matchQuestions[started.QuestionIndex],
                        started.StartServerTimeMs,
                        started.DeadlineServerTimeMs);
                    break;

                case MatchEventType.QuestionCompleted:
                    _inQuestionWindow = false;
                    if (envelope.QuestionIndex < _config.QuestionsPerMatch - 1)
                    {
                        _inRevealWindow = true;
                        _revealEndMs = _serverClockMs + _config.QuestionRevealDurationMs;
                    }
                    break;

                case MatchEventType.MatchCompleted:
                case MatchEventType.MatchTerminated:
                    _inCountdown = false;
                    _inQuestionWindow = false;
                    _inRevealWindow = false;
                    break;
            }

            EventReceived?.Invoke(envelope);
        }

        private void SetState(ConnectionState nextState)
        {
            if (State == nextState)
                return;

            State = nextState;
            ConnectionStateChanged?.Invoke(nextState);
        }
    }
}
