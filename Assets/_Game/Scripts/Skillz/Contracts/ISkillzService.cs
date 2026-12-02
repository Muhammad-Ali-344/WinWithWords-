using System;
using System.Collections.Generic;

namespace WinWithWords.Skillz
{
    /// <summary>
    /// SDK-agnostic contract for the Skillz competition lifecycle (Sections 02, 10, 11).
    /// Gameplay and UI layers MUST depend ONLY on this interface (WinWithWords.Skillz),
    /// never on Mock or concrete SDK implementations, so swapping Mock -> Official Skillz SDK
    /// requires zero gameplay rewrites.
    /// </summary>
    public interface ISkillzService
    {
        bool IsInitialized { get; }
        bool IsMatchInProgress { get; }

        /// <summary>
        /// True ONLY when backed by the development mock service.
        /// UI and diagnostics use this flag to clearly label mock sessions and never misrepresent
        /// real Skillz verification.
        /// </summary>
        bool IsMockProvider { get; }

        SkillzEnvironment Environment { get; }
        SkillzMatchmakingState MatchmakingState { get; }
        SkillzPlayerInfo LocalPlayer { get; }
        SkillzMatchInfo ActiveMatch { get; }

        event Action Initialized;
        event Action<string> InitializationFailed;
        event Action<SkillzMatchmakingState> MatchmakingStateChanged;
        event Action<SkillzMatchInfo> MatchWillBegin;
        event Action<SkillzScoreSubmissionResult> ScoreSubmitted;
        event Action SkillzWillExit;

        void Initialize(string gameId, SkillzEnvironment environment);
        void LaunchSkillzUI();

        /// <summary>
        /// Returns available tournaments when exposed by a development mock provider.
        /// Under the official Skillz SDK, tournament browsing is owned by Skillz's native UI
        /// via LaunchSkillzUI(), so the real adapter returns an empty list.
        /// </summary>
        IReadOnlyList<SkillzTournamentInfo> GetAvailableTournaments();

        /// <summary>
        /// Submits the validated final score through Skillz.
        /// Implementations must reject duplicate submissions for the same match.
        /// On failure, callers must follow Skillz fallback (DisplayTournamentResultsWithScore)
        /// and never invent local winners or prizes.
        /// </summary>
        void SubmitScore(int validatedFinalScore, Action onSuccess, Action<string> onFailure);

        void DisplayTournamentResultsWithScore(int validatedFinalScore);
        void AbortMatch(string reason);
        void ReturnToSkillz();
    }

    /// <summary>
    /// Optional anti-cheat capability for pushing authoritative mid-match score updates
    /// to Skillz via SkillzCrossPlatform.UpdatePlayersCurrentScore(int).
    /// </summary>
    public interface ISkillzLiveScoreReporter
    {
        void UpdatePlayersCurrentScore(int authoritativeCurrentScore);
    }
}
