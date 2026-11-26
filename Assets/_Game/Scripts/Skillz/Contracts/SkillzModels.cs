using System;
using System.Collections.Generic;

namespace WinWithWords.Skillz
{
    public enum SkillzEnvironment
    {
        Sandbox = 0,
        Production = 1
    }

    public enum SkillzMatchmakingState
    {
        Idle = 0,
        InLobby = 1,
        Searching = 2,
        OpponentFound = 3,
        MatchReady = 4,
        Cancelled = 5,
        Failed = 6
    }

    /// <summary>
    /// Normalized player identity supplied by the competition platform (or clearly marked mock provider).
    /// </summary>
    public sealed class SkillzPlayerInfo
    {
        public string PlayerId { get; }
        public string DisplayName { get; }
        public string AvatarId { get; }
        public bool IsLocalPlayer { get; }
        public bool IsMockData { get; }

        public SkillzPlayerInfo(
            string playerId,
            string displayName,
            string avatarId,
            bool isLocalPlayer,
            bool isMockData = false)
        {
            if (string.IsNullOrWhiteSpace(playerId))
                throw new ArgumentException("PlayerId is required.", nameof(playerId));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("DisplayName is required.", nameof(displayName));

            PlayerId = playerId;
            DisplayName = displayName;
            AvatarId = avatarId ?? string.Empty;
            IsLocalPlayer = isLocalPlayer;
            IsMockData = isMockData;
        }
    }

    /// <summary>
    /// Normalized tournament metadata.
    /// Per Specification Section 11, real entry pricing and cash eligibility come ONLY from authorized
    /// Skillz platform data; mock data must never simulate cash transactions or real prizes.
    /// </summary>
    public sealed class SkillzTournamentInfo
    {
        public string TournamentId { get; }
        public string Title { get; }
        public string DisplaySubtitle { get; }
        public bool IsPracticeOnly { get; }
        public bool IsRealTimeSynchronous { get; }
        public IReadOnlyDictionary<string, string> MatchParameters { get; }
        public bool IsMockData { get; }

        public SkillzTournamentInfo(
            string tournamentId,
            string title,
            string displaySubtitle,
            bool isPracticeOnly,
            bool isRealTimeSynchronous,
            IReadOnlyDictionary<string, string> matchParameters = null,
            bool isMockData = false)
        {
            if (string.IsNullOrWhiteSpace(tournamentId))
                throw new ArgumentException("TournamentId is required.", nameof(tournamentId));
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Title is required.", nameof(title));

            TournamentId = tournamentId;
            Title = title;
            DisplaySubtitle = displaySubtitle ?? string.Empty;
            IsPracticeOnly = isPracticeOnly;
            IsRealTimeSynchronous = isRealTimeSynchronous;
            MatchParameters = matchParameters ?? new Dictionary<string, string>();
            IsMockData = isMockData;
        }
    }

    /// <summary>
    /// Result emitted after attempting final score reporting to Skillz.
    /// </summary>
    public sealed class SkillzScoreSubmissionResult
    {
        public string MatchId { get; }
        public int SubmittedScore { get; }
        public bool Succeeded { get; }
        public bool UsedFallbackDisplay { get; }
        public string Message { get; }
        public bool IsMockResult { get; }

        public SkillzScoreSubmissionResult(
            string matchId,
            int submittedScore,
            bool succeeded,
            bool usedFallbackDisplay,
            string message,
            bool isMockResult = false)
        {
            MatchId = matchId ?? string.Empty;
            SubmittedScore = submittedScore;
            Succeeded = succeeded;
            UsedFallbackDisplay = usedFallbackDisplay;
            Message = message ?? string.Empty;
            IsMockResult = isMockResult;
        }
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
        public SkillzPlayerInfo LocalPlayer { get; }
        public SkillzPlayerInfo OpponentPlayer { get; }
        public SkillzTournamentInfo Tournament { get; }
        public bool IsRealTimeSynchronous { get; }
        public string ConnectionEndpoint { get; }
        public string ConnectionToken { get; }
        public SkillzEnvironment Environment { get; }
        public bool IsMockData { get; }

        /// <summary>
        /// Preserved backward-compatible constructor.
        /// </summary>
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
            : this(
                matchId,
                new SkillzPlayerInfo(localPlayerId, localPlayerName, string.Empty, true, false),
                new SkillzPlayerInfo(opponentPlayerId, opponentPlayerName, string.Empty, false, false),
                null,
                isRealTimeSynchronous,
                connectionEndpoint,
                connectionToken,
                environment,
                false)
        {
        }

        public SkillzMatchInfo(
            string matchId,
            SkillzPlayerInfo localPlayer,
            SkillzPlayerInfo opponentPlayer,
            SkillzTournamentInfo tournament,
            bool isRealTimeSynchronous,
            string connectionEndpoint,
            string connectionToken,
            SkillzEnvironment environment,
            bool isMockData = false)
        {
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("MatchId is required.", nameof(matchId));
            if (localPlayer == null)
                throw new ArgumentNullException(nameof(localPlayer));
            if (opponentPlayer == null)
                throw new ArgumentNullException(nameof(opponentPlayer));

            MatchId = matchId;
            LocalPlayer = localPlayer;
            OpponentPlayer = opponentPlayer;
            LocalPlayerId = localPlayer.PlayerId;
            LocalPlayerName = localPlayer.DisplayName;
            OpponentPlayerId = opponentPlayer.PlayerId;
            OpponentPlayerName = opponentPlayer.DisplayName;
            Tournament = tournament;
            IsRealTimeSynchronous = isRealTimeSynchronous;
            ConnectionEndpoint = connectionEndpoint ?? string.Empty;
            ConnectionToken = connectionToken ?? string.Empty;
            Environment = environment;
            IsMockData = isMockData;
        }
    }
}
