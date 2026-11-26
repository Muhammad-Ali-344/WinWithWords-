using System;

namespace WinWithWords.Skillz
{
    /// <summary>
    /// Deterministic mock Skillz service for Phase 1 local simulation and EditMode/PlayMode testing.
    /// Replaced in device builds by the verified Skillz SDK adapter once SDK version is locked.
    /// </summary>
    public sealed class MockSkillzService : ISkillzService
    {
        public bool IsInitialized { get; private set; }
        public bool IsMatchInProgress { get; private set; }
        public SkillzEnvironment Environment { get; private set; }
        public int InitializeCallCount { get; private set; }
        public int? LastSubmittedScore { get; private set; }
        public bool FallbackResultsDisplayed { get; private set; }
        public bool MatchAborted { get; private set; }
        public bool ReturnedToSkillz { get; private set; }
        public bool SimulateScoreSubmissionFailure { get; set; }

        public event Action<SkillzMatchInfo> MatchWillBegin;
        public event Action SkillzWillExit;
        public event Action<string> InitializationFailed;

        public void Initialize(string gameId, SkillzEnvironment environment)
        {
            if (IsInitialized)
            {
                // Guard against duplicate SDK initialization (Section 10 & 18)
                return;
            }

            if (string.IsNullOrWhiteSpace(gameId))
            {
                InitializationFailed?.Invoke("Skillz Game ID cannot be empty.");
                return;
            }

            InitializeCallCount++;
            Environment = environment;
            IsInitialized = true;
        }

        public void LaunchSkillzUI()
        {
            if (!IsInitialized)
                throw new InvalidOperationException("Skillz must be initialized before launching UI.");
        }

        public void SimulateMatchLaunch(SkillzMatchInfo matchInfo)
        {
            if (!IsInitialized)
                throw new InvalidOperationException("Skillz must be initialized before starting a match.");
            if (matchInfo == null)
                throw new ArgumentNullException(nameof(matchInfo));

            IsMatchInProgress = true;
            LastSubmittedScore = null;
            FallbackResultsDisplayed = false;
            MatchAborted = false;
            ReturnedToSkillz = false;

            MatchWillBegin?.Invoke(matchInfo);
        }

        public void SimulateExitSkillzUI()
        {
            SkillzWillExit?.Invoke();
        }

        public void SubmitScore(int validatedFinalScore, Action onSuccess, Action<string> onFailure)
        {
            if (!IsMatchInProgress)
            {
                onFailure?.Invoke("No active match in progress.");
                return;
            }

            if (SimulateScoreSubmissionFailure)
            {
                onFailure?.Invoke("Simulated network error during score submission.");
                return;
            }

            LastSubmittedScore = validatedFinalScore;
            IsMatchInProgress = false;
            onSuccess?.Invoke();
        }

        public void DisplayTournamentResultsWithScore(int validatedFinalScore)
        {
            LastSubmittedScore = validatedFinalScore;
            FallbackResultsDisplayed = true;
            IsMatchInProgress = false;
        }

        public void AbortMatch(string reason)
        {
            MatchAborted = true;
            IsMatchInProgress = false;
        }

        public void ReturnToSkillz()
        {
            ReturnedToSkillz = true;
            IsMatchInProgress = false;
        }
    }
}
