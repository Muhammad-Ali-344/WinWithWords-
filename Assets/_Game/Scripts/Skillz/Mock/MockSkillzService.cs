using System;
using System.Collections.Generic;

namespace WinWithWords.Skillz.Mock
{
    /// <summary>
    /// Isolated Mock Skillz implementation for local development and automated testing while client
    /// Skillz Developer Console access is pending.
    ///
    /// Guarantees:
    /// - Lives in WinWithWords.Skillz.Mock (gameplay assemblies MUST NOT reference this directly)
    /// - Refuses SkillzEnvironment.Production to prevent accidental misuse
    /// - Labels all players, tournaments, match IDs, logs, and results as MOCK
    /// - Does NOT simulate real-money transactions, cash prizes, or real Skillz authentication
    /// - Enforces single initialization and duplicate score-submission protection
    /// </summary>
    public sealed class MockSkillzService : ISkillzService
    {
        private readonly MockSkillzConfig _config;
        private readonly IReadOnlyList<SkillzTournamentInfo> _tournaments;
        private readonly HashSet<string> _finalizedMatchIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _mockLogs = new List<string>();
        private int _matchCounter;
        private SkillzTournamentInfo _pendingTournament;

        public bool IsInitialized { get; private set; }
        public bool IsMatchInProgress { get; private set; }
        public bool IsMockProvider => true;
        public SkillzEnvironment Environment { get; private set; }
        public SkillzMatchmakingState MatchmakingState { get; private set; }
        public SkillzPlayerInfo LocalPlayer { get; private set; }
        public SkillzMatchInfo ActiveMatch { get; private set; }

        // Inspection / test telemetry properties
        public int InitializeCallCount { get; private set; }
        public int? LastSubmittedScore { get; private set; }
        public SkillzScoreSubmissionResult LastSubmissionResult { get; private set; }
        public bool FallbackResultsDisplayed { get; private set; }
        public bool MatchAborted { get; private set; }
        public string LastAbortReason { get; private set; }
        public bool ReturnedToSkillz { get; private set; }
        public IReadOnlyList<string> MockLogs => _mockLogs;

        public bool SimulateInitializationFailure
        {
            get => _config.SimulateInitializationFailure;
            set => _config.SimulateInitializationFailure = value;
        }

        public bool SimulateMatchmakingFailure
        {
            get => _config.SimulateMatchmakingFailure;
            set => _config.SimulateMatchmakingFailure = value;
        }

        public bool SimulateOpponentNoShow
        {
            get => _config.SimulateOpponentNoShow;
            set => _config.SimulateOpponentNoShow = value;
        }

        public bool SimulateScoreSubmissionFailure
        {
            get => _config.SimulateScoreSubmissionFailure;
            set => _config.SimulateScoreSubmissionFailure = value;
        }

        public event Action Initialized;
        public event Action<string> InitializationFailed;
        public event Action<SkillzMatchmakingState> MatchmakingStateChanged;
        public event Action<SkillzMatchInfo> MatchWillBegin;
        public event Action<SkillzScoreSubmissionResult> ScoreSubmitted;
        public event Action SkillzWillExit;

        public MockSkillzService(MockSkillzConfig config = null)
        {
            _config = config ?? MockSkillzConfig.CreateDefault();
            _tournaments = MockSkillzDataFactory.CreateMockTournaments();
            MatchmakingState = SkillzMatchmakingState.Idle;
        }

        public void Initialize(string gameId, SkillzEnvironment environment)
        {
            if (IsInitialized)
            {
                Log("Duplicate Initialize() ignored (single-init guard active).");
                return;
            }

            if (environment == SkillzEnvironment.Production)
            {
                string prodError = "[MOCK SKILLZ] Production environment is blocked in MockSkillzService. Real Skillz SDK access is required.";
                Log(prodError);
                InitializationFailed?.Invoke(prodError);
                return;
            }

            if (string.IsNullOrWhiteSpace(gameId))
            {
                string emptyIdError = "[MOCK SKILLZ] Game ID cannot be empty.";
                Log(emptyIdError);
                InitializationFailed?.Invoke(emptyIdError);
                return;
            }

            if (_config.SimulateInitializationFailure)
            {
                string simError = "[MOCK SKILLZ] Simulated initialization failure.";
                Log(simError);
                InitializationFailed?.Invoke(simError);
                return;
            }

            InitializeCallCount++;
            Environment = environment;
            LocalPlayer = MockSkillzDataFactory.CreateLocalPlayer();
            IsInitialized = true;
            SetMatchmakingState(SkillzMatchmakingState.Idle);

            Log($"Initialized in Sandbox MOCK mode (GameId='{gameId}', Player='{LocalPlayer.DisplayName}').");
            Initialized?.Invoke();
        }

        public void LaunchSkillzUI()
        {
            EnsureInitialized();
            SetMatchmakingState(SkillzMatchmakingState.InLobby);
            Log("Launched MOCK Skillz tournament lobby.");
        }

        public IReadOnlyList<SkillzTournamentInfo> GetAvailableTournaments()
        {
            EnsureInitialized();
            return _tournaments;
        }

        /// <summary>
        /// Mock-only helper: enters Searching state for a selected mock tournament.
        /// Call CompleteMockMatchmaking() (or drive via timer in PlayMode) to finish pairing.
        /// </summary>
        public bool StartMockMatchmaking(string tournamentId = null)
        {
            EnsureInitialized();

            if (IsMatchInProgress)
            {
                Log("Cannot start matchmaking while a match is already in progress.");
                return false;
            }

            _pendingTournament = FindTournamentOrDefault(tournamentId);
            if (_pendingTournament == null)
            {
                SetMatchmakingState(SkillzMatchmakingState.Failed);
                Log($"Matchmaking failed: unknown mock tournament '{tournamentId}'.");
                return false;
            }

            SetMatchmakingState(SkillzMatchmakingState.Searching);
            Log($"Searching for MOCK opponent in '{_pendingTournament.Title}'...");
            return true;
        }

        /// <summary>
        /// Mock-only helper: resolves the Searching state into either a simulated failure,
        /// opponent no-show, or a live mock match launch (MatchWillBegin).
        /// </summary>
        public SkillzMatchInfo CompleteMockMatchmaking()
        {
            EnsureInitialized();

            if (MatchmakingState != SkillzMatchmakingState.Searching)
                throw new InvalidOperationException("Mock matchmaking must be in Searching state to complete.");

            if (_config.SimulateMatchmakingFailure)
            {
                SetMatchmakingState(SkillzMatchmakingState.Failed);
                Log("Simulated matchmaking connection failure.");
                return null;
            }

            if (_config.SimulateOpponentNoShow)
            {
                SetMatchmakingState(SkillzMatchmakingState.Failed);
                Log("Simulated opponent no-show during matchmaking.");
                return null;
            }

            _matchCounter++;
            SkillzPlayerInfo opponent = MockSkillzDataFactory.CreateOpponentPlayer(_matchCounter - 1);
            SkillzMatchInfo matchInfo = MockSkillzDataFactory.CreateMockMatch(
                _matchCounter,
                LocalPlayer,
                opponent,
                _pendingTournament ?? _tournaments[0]);

            SetMatchmakingState(SkillzMatchmakingState.OpponentFound);
            Log($"MOCK opponent found: '{opponent.DisplayName}' (MatchId='{matchInfo.MatchId}').");

            SimulateMatchLaunch(matchInfo);
            return matchInfo;
        }

        /// <summary>
        /// Mock-only helper: cancels active matchmaking cleanly.
        /// </summary>
        public void CancelMockMatchmaking()
        {
            EnsureInitialized();
            if (MatchmakingState == SkillzMatchmakingState.Searching)
            {
                SetMatchmakingState(SkillzMatchmakingState.Cancelled);
                Log("MOCK matchmaking cancelled by user.");
            }
        }

        /// <summary>
        /// Launches a match directly with a supplied SkillzMatchInfo (used by deterministic EditMode tests
        /// and CompleteMockMatchmaking).
        /// </summary>
        public void SimulateMatchLaunch(SkillzMatchInfo matchInfo)
        {
            EnsureInitialized();
            if (matchInfo == null)
                throw new ArgumentNullException(nameof(matchInfo));

            ActiveMatch = matchInfo;
            IsMatchInProgress = true;
            LastSubmittedScore = null;
            LastSubmissionResult = null;
            FallbackResultsDisplayed = false;
            MatchAborted = false;
            LastAbortReason = null;
            ReturnedToSkillz = false;

            SetMatchmakingState(SkillzMatchmakingState.MatchReady);
            Log($"MatchWillBegin fired for MatchId='{matchInfo.MatchId}' ({matchInfo.LocalPlayerName} vs {matchInfo.OpponentPlayerName}).");
            MatchWillBegin?.Invoke(matchInfo);
        }

        public void SimulateExitSkillzUI()
        {
            SetMatchmakingState(SkillzMatchmakingState.Idle);
            Log("SkillzWillExit fired.");
            SkillzWillExit?.Invoke();
        }

        public void SubmitScore(int validatedFinalScore, Action onSuccess, Action<string> onFailure)
        {
            if (validatedFinalScore < 0)
            {
                string negError = "[MOCK SKILLZ] Score cannot be negative.";
                Log(negError);
                EmitSubmissionResult(ActiveMatch?.MatchId, validatedFinalScore, false, false, negError);
                onFailure?.Invoke(negError);
                return;
            }

            if (ActiveMatch != null && _finalizedMatchIds.Contains(ActiveMatch.MatchId))
            {
                string dupError = $"[MOCK SKILLZ] Duplicate score submission rejected for MatchId='{ActiveMatch.MatchId}'.";
                Log(dupError);
                EmitSubmissionResult(ActiveMatch.MatchId, validatedFinalScore, false, false, dupError);
                onFailure?.Invoke(dupError);
                return;
            }

            if (!IsMatchInProgress || ActiveMatch == null)
            {
                string noMatchError = "[MOCK SKILLZ] No active match in progress.";
                Log(noMatchError);
                EmitSubmissionResult(ActiveMatch?.MatchId, validatedFinalScore, false, false, noMatchError);
                onFailure?.Invoke(noMatchError);
                return;
            }

            if (_config.SimulateScoreSubmissionFailure)
            {
                string simError = "[MOCK SKILLZ] Simulated network error during score submission.";
                Log(simError);
                EmitSubmissionResult(ActiveMatch.MatchId, validatedFinalScore, false, false, simError);
                onFailure?.Invoke(simError);
                return;
            }

            _finalizedMatchIds.Add(ActiveMatch.MatchId);
            LastSubmittedScore = validatedFinalScore;
            IsMatchInProgress = false;

            string okMsg = $"[MOCK SKILLZ] Score {validatedFinalScore} submitted for MatchId='{ActiveMatch.MatchId}'.";
            Log(okMsg);
            EmitSubmissionResult(ActiveMatch.MatchId, validatedFinalScore, true, false, okMsg);
            onSuccess?.Invoke();
        }

        public void DisplayTournamentResultsWithScore(int validatedFinalScore)
        {
            string matchId = ActiveMatch?.MatchId ?? string.Empty;
            if (!string.IsNullOrEmpty(matchId) && _finalizedMatchIds.Contains(matchId))
            {
                Log($"Duplicate fallback results display ignored for already finalized MatchId='{matchId}'.");
                return;
            }

            if (!string.IsNullOrEmpty(matchId))
            {
                _finalizedMatchIds.Add(matchId);
            }

            LastSubmittedScore = validatedFinalScore;
            FallbackResultsDisplayed = true;
            IsMatchInProgress = false;

            string msg = $"[MOCK SKILLZ] Fallback DisplayTournamentResultsWithScore({validatedFinalScore}) invoked for MatchId='{matchId}'.";
            Log(msg);
            EmitSubmissionResult(matchId, validatedFinalScore, true, true, msg);
        }

        public void AbortMatch(string reason)
        {
            string matchId = ActiveMatch?.MatchId ?? "<none>";
            if (!string.IsNullOrEmpty(ActiveMatch?.MatchId))
            {
                _finalizedMatchIds.Add(ActiveMatch.MatchId);
            }

            MatchAborted = true;
            LastAbortReason = string.IsNullOrWhiteSpace(reason) ? "[MOCK] Unspecified abort reason" : reason;
            IsMatchInProgress = false;
            SetMatchmakingState(SkillzMatchmakingState.Idle);
            Log($"AbortMatch invoked for MatchId='{matchId}': {LastAbortReason}");
        }

        public void ReturnToSkillz()
        {
            ReturnedToSkillz = true;
            IsMatchInProgress = false;
            SetMatchmakingState(SkillzMatchmakingState.InLobby);
            Log("Returned to MOCK Skillz lobby.");
        }

        private SkillzTournamentInfo FindTournamentOrDefault(string tournamentId)
        {
            if (string.IsNullOrWhiteSpace(tournamentId))
                return _tournaments.Count > 0 ? _tournaments[0] : null;

            for (int i = 0; i < _tournaments.Count; i++)
            {
                if (string.Equals(_tournaments[i].TournamentId, tournamentId, StringComparison.Ordinal))
                    return _tournaments[i];
            }
            return null;
        }

        private void EnsureInitialized()
        {
            if (!IsInitialized)
                throw new InvalidOperationException("MockSkillzService must be initialized first.");
        }

        private void SetMatchmakingState(SkillzMatchmakingState nextState)
        {
            if (MatchmakingState == nextState)
                return;

            MatchmakingState = nextState;
            MatchmakingStateChanged?.Invoke(nextState);
        }

        private void EmitSubmissionResult(
            string matchId,
            int score,
            bool succeeded,
            bool usedFallback,
            string message)
        {
            LastSubmissionResult = new SkillzScoreSubmissionResult(
                matchId,
                score,
                succeeded,
                usedFallback,
                message,
                isMockResult: true);
            ScoreSubmitted?.Invoke(LastSubmissionResult);
        }

        private void Log(string message)
        {
            string formatted = message.StartsWith("[MOCK SKILLZ]", StringComparison.Ordinal)
                ? message
                : $"[MOCK SKILLZ] {message}";
            _mockLogs.Add(formatted);
        }
    }
}
