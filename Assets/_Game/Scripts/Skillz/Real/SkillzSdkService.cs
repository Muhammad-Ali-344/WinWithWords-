using System;
using System.Collections.Generic;
using SkillzSDK;
using UnityEngine;
using WinWithWords.Skillz;

namespace WinWithWords.Skillz.Real
{
    /// <summary>
    /// Official Skillz Unity SDK (v2026.0.294) adapter implementing ISkillzService.
    /// Lives in Assembly-CSharp alongside Assets/Skillz/ and registers itself with SkillzServiceRegistry
    /// at runtime so Gameplay and UI remain 100% decoupled from Skillz SDK concrete types.
    /// Completely isolated from WinWithWords.Skillz.Mock.
    /// </summary>
    public sealed class SkillzSdkService : ISkillzService, ISkillzLiveScoreReporter, IDisposable
    {
        private static readonly IReadOnlyList<SkillzTournamentInfo> EmptyTournaments = Array.Empty<SkillzTournamentInfo>();

        private readonly HashSet<string> _finalizedMatchIds = new HashSet<string>(StringComparer.Ordinal);
        private bool _isDisposed;

        public bool IsInitialized { get; private set; }
        public bool IsMatchInProgress => SkillzCrossPlatform.IsMatchInProgress();
        public bool IsMockProvider => false;
        public SkillzEnvironment Environment { get; private set; }
        public SkillzMatchmakingState MatchmakingState { get; private set; }
        public SkillzPlayerInfo LocalPlayer { get; private set; }
        public SkillzMatchInfo ActiveMatch { get; private set; }

        public event Action Initialized;
        public event Action<string> InitializationFailed;
        public event Action<SkillzMatchmakingState> MatchmakingStateChanged;
        public event Action<SkillzMatchInfo> MatchWillBegin;
        public event Action<SkillzScoreSubmissionResult> ScoreSubmitted;
        public event Action SkillzWillExit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithBootstrap()
        {
            SkillzServiceRegistry.RegisterRealProviderFactory(() => new SkillzSdkService());
        }

        public void Initialize(string gameId, SkillzEnvironment environment)
        {
            if (IsInitialized)
                return;

            try
            {
                EnsureSkillzManagerExists();

                SkillzEvents.OnMatchWillBegin -= HandleSdkMatchWillBegin;
                SkillzEvents.OnSkillzWillExit -= HandleSdkWillExit;
                SkillzEvents.OnMatchWillBegin += HandleSdkMatchWillBegin;
                SkillzEvents.OnSkillzWillExit += HandleSdkWillExit;

                Environment = environment;
                IsInitialized = true;
                SetMatchmakingState(SkillzMatchmakingState.Idle);

                RefreshLocalPlayerSafe();
                Debug.Log($"[WinWithWords.Skillz.Real] SkillzSdkService initialized (SDK={SafeGetSdkVersion()}, Env={environment}).");
                Initialized?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WinWithWords.Skillz.Real] Initialization failed: {ex.Message}");
                InitializationFailed?.Invoke(ex.Message);
            }
        }

        public void LaunchSkillzUI()
        {
            if (!IsInitialized)
                throw new InvalidOperationException("SkillzSdkService must be initialized before LaunchSkillzUI().");

            EnsureSkillzManagerExists();
            SetMatchmakingState(SkillzMatchmakingState.InLobby);
            SkillzCrossPlatform.LaunchSkillz();
        }

        /// <summary>
        /// Under the official Skillz SDK, tournament browsing & entry fees are owned exclusively
        /// by Skillz's native UI via LaunchSkillzUI() (Section 11 & 13).
        /// </summary>
        public IReadOnlyList<SkillzTournamentInfo> GetAvailableTournaments()
        {
            return EmptyTournaments;
        }

        public void SubmitScore(int validatedFinalScore, Action onSuccess, Action<string> onFailure)
        {
            string matchId = ActiveMatch?.MatchId ?? string.Empty;

            if (validatedFinalScore < 0)
            {
                string err = "Validated score cannot be negative.";
                EmitSubmissionResult(matchId, validatedFinalScore, false, false, err);
                onFailure?.Invoke(err);
                return;
            }

            if (!string.IsNullOrEmpty(matchId) && _finalizedMatchIds.Contains(matchId))
            {
                string dupErr = $"Duplicate score submission prevented for Skillz MatchId='{matchId}'.";
                Debug.LogWarning($"[WinWithWords.Skillz.Real] {dupErr}");
                EmitSubmissionResult(matchId, validatedFinalScore, false, false, dupErr);
                onFailure?.Invoke(dupErr);
                return;
            }

            SkillzCrossPlatform.SubmitScore(
                validatedFinalScore,
                successCallback: () =>
                {
                    if (!string.IsNullOrEmpty(matchId))
                        _finalizedMatchIds.Add(matchId);

                    string okMsg = $"Skillz score {validatedFinalScore:N0} submitted (Match {matchId}).";
                    EmitSubmissionResult(matchId, validatedFinalScore, true, false, okMsg);
                    onSuccess?.Invoke();
                },
                failureCallback: reason =>
                {
                    string errMsg = string.IsNullOrWhiteSpace(reason) ? "Skillz SubmitScore failed." : reason;
                    Debug.LogError($"[WinWithWords.Skillz.Real] SubmitScore failed: {errMsg}");
                    EmitSubmissionResult(matchId, validatedFinalScore, false, false, errMsg);
                    onFailure?.Invoke(errMsg);
                });
        }

        public void DisplayTournamentResultsWithScore(int validatedFinalScore)
        {
            string matchId = ActiveMatch?.MatchId ?? string.Empty;
            if (!string.IsNullOrEmpty(matchId) && _finalizedMatchIds.Contains(matchId))
                return;

            if (!string.IsNullOrEmpty(matchId))
                _finalizedMatchIds.Add(matchId);

            EmitSubmissionResult(
                matchId,
                validatedFinalScore,
                true,
                true,
                $"Displayed Skillz fallback tournament results ({validatedFinalScore:N0}).");

            SkillzCrossPlatform.DisplayTournamentResultsWithScore(validatedFinalScore);
        }

        public void AbortMatch(string reason)
        {
            string matchId = ActiveMatch?.MatchId ?? string.Empty;
            if (!string.IsNullOrEmpty(matchId))
                _finalizedMatchIds.Add(matchId);

            Debug.LogWarning($"[WinWithWords.Skillz.Real] AbortMatch called: {reason}");
            SetMatchmakingState(SkillzMatchmakingState.Idle);
            SkillzCrossPlatform.AbortMatch();
        }

        public void ReturnToSkillz()
        {
            SetMatchmakingState(SkillzMatchmakingState.InLobby);
            SkillzCrossPlatform.ReturnToSkillz();
        }

        public void UpdatePlayersCurrentScore(int authoritativeCurrentScore)
        {
            if (_isDisposed || authoritativeCurrentScore < 0)
                return;

            try
            {
                SkillzCrossPlatform.UpdatePlayersCurrentScore(authoritativeCurrentScore);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WinWithWords.Skillz.Real] UpdatePlayersCurrentScore failed: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            SkillzEvents.OnMatchWillBegin -= HandleSdkMatchWillBegin;
            SkillzEvents.OnSkillzWillExit -= HandleSdkWillExit;
            _isDisposed = true;
        }

        private void HandleSdkMatchWillBegin(Match sdkMatch)
        {
            if (_isDisposed || sdkMatch == null)
                return;

            SkillzMatchInfo normalized = MapSdkMatch(sdkMatch);
            ActiveMatch = normalized;
            LocalPlayer = normalized.LocalPlayer;
            SetMatchmakingState(SkillzMatchmakingState.MatchReady);

            Debug.Log($"[WinWithWords.Skillz.Real] OnMatchWillBegin mapped MatchId='{normalized.MatchId}', Sync={normalized.IsRealTimeSynchronous}.");
            MatchWillBegin?.Invoke(normalized);
        }

        private void HandleSdkWillExit()
        {
            if (_isDisposed)
                return;

            SetMatchmakingState(SkillzMatchmakingState.Idle);
            SkillzWillExit?.Invoke();
        }

        private SkillzMatchInfo MapSdkMatch(Match sdkMatch)
        {
            string matchId = sdkMatch.CustomServerConnectionInfo != null && !string.IsNullOrWhiteSpace(sdkMatch.CustomServerConnectionInfo.MatchId)
                ? sdkMatch.CustomServerConnectionInfo.MatchId
                : (sdkMatch.ID.HasValue ? sdkMatch.ID.Value.ToString() : Guid.NewGuid().ToString("N"));

            SkillzPlayerInfo localPlayer = null;
            SkillzPlayerInfo opponentPlayer = null;

            if (sdkMatch.Players != null)
            {
                for (int i = 0; i < sdkMatch.Players.Count; i++)
                {
                    if (sdkMatch.Players[i] is Player p)
                    {
                        string pid = p.ID.HasValue ? p.ID.Value.ToString() : (p.IsCurrentPlayer ? "LOCAL_PLAYER" : "OPPONENT_PLAYER");
                        string name = string.IsNullOrWhiteSpace(p.DisplayName)
                            ? (p.IsCurrentPlayer ? "You" : "Opponent")
                            : p.DisplayName;

                        var info = new SkillzPlayerInfo(pid, name, p.AvatarURL ?? string.Empty, p.IsCurrentPlayer, isMockData: false);
                        if (p.IsCurrentPlayer)
                            localPlayer = info;
                        else if (opponentPlayer == null)
                            opponentPlayer = info;
                    }
                }
            }

            if (localPlayer == null)
                localPlayer = new SkillzPlayerInfo("LOCAL_PLAYER", "You", string.Empty, true, isMockData: false);

            if (opponentPlayer == null)
                opponentPlayer = new SkillzPlayerInfo("OPPONENT_PLAYER", "Opponent", string.Empty, false, isMockData: false);

            var tournament = new SkillzTournamentInfo(
                tournamentId: sdkMatch.TemplateID.HasValue ? sdkMatch.TemplateID.Value.ToString() : "SKILLZ_TOURNAMENT",
                title: string.IsNullOrWhiteSpace(sdkMatch.Name) ? "Skillz Match" : sdkMatch.Name,
                displaySubtitle: sdkMatch.Description ?? string.Empty,
                isPracticeOnly: !(sdkMatch.IsCash ?? false),
                isRealTimeSynchronous: sdkMatch.IsSynchronous || sdkMatch.IsCustomSynchronousMatch,
                matchParameters: sdkMatch.GameParams,
                isMockData: false);

            string endpoint = string.Empty;
            string token = string.Empty;
            if (sdkMatch.CustomServerConnectionInfo != null)
            {
                endpoint = string.IsNullOrWhiteSpace(sdkMatch.CustomServerConnectionInfo.ServerPort)
                    ? sdkMatch.CustomServerConnectionInfo.ServerIp ?? string.Empty
                    : $"{sdkMatch.CustomServerConnectionInfo.ServerIp}:{sdkMatch.CustomServerConnectionInfo.ServerPort}";
                token = sdkMatch.CustomServerConnectionInfo.MatchToken ?? string.Empty;
            }

            return new SkillzMatchInfo(
                matchId: matchId,
                localPlayer: localPlayer,
                opponentPlayer: opponentPlayer,
                tournament: tournament,
                isRealTimeSynchronous: sdkMatch.IsSynchronous || sdkMatch.IsCustomSynchronousMatch,
                connectionEndpoint: endpoint,
                connectionToken: token,
                environment: Environment,
                isMockData: false);
        }

        private void EnsureSkillzManagerExists()
        {
            if (SkillzManager.ExistsInProject())
                return;

            var host = new GameObject("SkillzManagerHost");
            host.AddComponent<SkillzManager>();
        }

        private void RefreshLocalPlayerSafe()
        {
            try
            {
                Player p = SkillzCrossPlatform.GetPlayer();
                if (p != null)
                {
                    string pid = p.ID.HasValue ? p.ID.Value.ToString() : "LOCAL_PLAYER";
                    string name = string.IsNullOrWhiteSpace(p.DisplayName) ? "You" : p.DisplayName;
                    LocalPlayer = new SkillzPlayerInfo(pid, name, p.AvatarURL ?? string.Empty, true, isMockData: false);
                }
            }
            catch
            {
                // Player profile may not be available before Skillz login completes; populated on MatchWillBegin.
            }
        }

        private static string SafeGetSdkVersion()
        {
            try
            {
                return SkillzCrossPlatform.SDKVersionShort() ?? "unknown";
            }
            catch
            {
                return "unknown";
            }
        }

        private void SetMatchmakingState(SkillzMatchmakingState next)
        {
            if (MatchmakingState == next)
                return;

            MatchmakingState = next;
            MatchmakingStateChanged?.Invoke(next);
        }

        private void EmitSubmissionResult(
            string matchId,
            int score,
            bool succeeded,
            bool usedFallback,
            string message)
        {
            ScoreSubmitted?.Invoke(new SkillzScoreSubmissionResult(
                matchId,
                score,
                succeeded,
                usedFallback,
                message,
                isMockResult: false));
        }
    }
}
