using System;

namespace WinWithWords.Skillz
{
    public enum SkillzEnvironment
    {
        Sandbox = 0,
        Production = 1
    }

    /// <summary>
    /// Normalized match metadata returned when Skillz triggers OnMatchWillBegin.
    /// Keeps Unity gameplay decoupled from Skillz SDK concrete types.
    /// </summary>
    public sealed class SkillzMatchInfo
    {
        public string MatchId { get; }
        public string LocalPlayerId { get; }
        public string LocalPlayerName { get; }
        public string OpponentPlayerId { get; }
        public string OpponentPlayerName { get; }
        public bool IsRealTimeSynchronous { get; }
        public string ConnectionEndpoint { get; }
        public string ConnectionToken { get; }
        public SkillzEnvironment Environment { get; }

        public SkillzMatchInfo(
            string matchId,
            string localPlayerId,
            string localPlayerName,
            string opponentPlayerId,
            string opponentPlayerName,
            bool isRealTimeSynchronous,
            string connectionEndpoint,
            string connectionToken,
            SkillzEnvironment environment)
        {
            MatchId = matchId;
            LocalPlayerId = localPlayerId;
            LocalPlayerName = localPlayerName;
            OpponentPlayerId = opponentPlayerId;
            OpponentPlayerName = opponentPlayerName;
            IsRealTimeSynchronous = isRealTimeSynchronous;
            ConnectionEndpoint = connectionEndpoint;
            ConnectionToken = connectionToken;
            Environment = environment;
        }
    }

    /// <summary>
    /// Abstraction over the Skillz SDK lifecycle (Sections 02, 10, 11).
    /// Prevents duplicate SDK initialization and isolates mandatory reporting/return flows.
    /// </summary>
    public interface ISkillzService
    {
        bool IsInitialized { get; }
        bool IsMatchInProgress { get; }
        SkillzEnvironment Environment { get; }

        event Action<SkillzMatchInfo> MatchWillBegin;
        event Action SkillzWillExit;
        event Action<string> InitializationFailed;

        void Initialize(string gameId, SkillzEnvironment environment);
        void LaunchSkillzUI();

        /// <summary>
        /// Submits the validated final score through Skillz.
        /// On failure, callers must follow Skillz fallback (DisplayTournamentResultsWithScore)
        /// and never invent local winners or prizes.
        /// </summary>
        void SubmitScore(int validatedFinalScore, Action onSuccess, Action<string> onFailure);

        void DisplayTournamentResultsWithScore(int validatedFinalScore);
        void AbortMatch(string reason);
        void ReturnToSkillz();
    }
}
