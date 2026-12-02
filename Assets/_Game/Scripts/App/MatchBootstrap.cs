using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WinWithWords.Audio;
using WinWithWords.Core;
using WinWithWords.Gameplay;
using WinWithWords.Multiplayer;
using WinWithWords.Multiplayer.SkillzSync;
using WinWithWords.Questions;
using WinWithWords.Skillz;
using WinWithWords.Skillz.Mock;
using WinWithWords.UI;

namespace WinWithWords.App
{
    public enum SkillzProviderMode
    {
        AutoRealOnDeviceMockInEditor = 0,
        ForceRealSkillzSdk = 1,
        ForceMockSkillz = 2
    }

    public enum SyncTransportMode
    {
        AutoUseSkillzSyncWhenEndpointProvided = 0,
        ForceLocalSyncServerForTesting = 1,
        LocalSimulatedOpponentOnly = 2
    }

    /// <summary>
    /// Composition Root for Win With Words.
    /// Wires Splash -> Main Menu -> How to Play / Settings -> Skillz (Real SDK or Mock) -> 8-Question Match -> Results.
    /// Gameplay and UI depend ONLY on ISkillzService (Contracts) and never touch MockSkillzService or Skillz SDK directly.
    /// </summary>
    public sealed class MatchBootstrap : MonoBehaviour
    {
        [Header("Competition Platform Mode")]
        [SerializeField] private SkillzProviderMode _skillzMode = SkillzProviderMode.AutoRealOnDeviceMockInEditor;
        [SerializeField] private SyncTransportMode _syncTransportMode = SyncTransportMode.AutoUseSkillzSyncWhenEndpointProvided;

        [Header("Skillz Sync Server TLS & Local Test Settings")]
        [SerializeField] private string _syncTlsTargetHost = SkillzSyncTlsConfig.DevExampleTargetHost;
        [SerializeField] private string _syncTlsPublicKeyHex = SkillzSyncTlsConfig.DevExamplePublicKeyHex;
        [SerializeField] private string _localSyncHost = "127.0.0.1";
        [SerializeField] private int _localSyncPort = 10140;
        [SerializeField] private string _localSyncMatchId = "fe01637a";
        [SerializeField] private string _localSyncMatchToken = "dummytoken";
        [SerializeField] private string _localSyncPlayerId = "111111";

        [Header("App Shell Settings")]
        [SerializeField, Range(0f, 3f)] private float _splashDurationSeconds = 1.2f;
        [SerializeField] private bool _skipMenuDirectlyToMatch = false;
        [SerializeField] private AppLegalLinks _legalLinks = new AppLegalLinks();

        [Header("Proposed Match Defaults (Configurable - Pending Client Approval)")]
        [SerializeField, Range(3, 30)] private int _questionDurationSeconds = 10;
        [SerializeField, Range(1, 5)] private int _countdownSeconds = 3;
        [SerializeField, Range(1, 5)] private int _revealSeconds = 2;
        [SerializeField] private bool _allowEarlyQuestionTransition = false;

        [Header("Local [MOCK] Opponent Settings (Until Real Online Server Is Connected)")]
        [SerializeField, Range(0f, 1f)] private float _mockOpponentAccuracy = 0.70f;
        [SerializeField] private int _mockOpponentMinReactionMs = 1_800;
        [SerializeField] private int _mockOpponentMaxReactionMs = 7_500;

        [Header("Question Bank Override (Optional)")]
        [SerializeField] private TextAsset _questionBankOverride = null;

        private SettingsManager _settingsManager;
        private AudioManager _audioManager;
        private MockSkillzService _mockSkillzService;
        private ISkillzService _skillzService;
        private QuestionManager _questionManager;
        private LocalSimulatedTransport _localTransport;
        private SkillzSyncTransport _syncTransport;
        private MatchManager _matchManager;
        private GreyboxUIRoot _uiRoot;

        private double _lastRealtimeSeconds;
        private bool _inSplashSequence;
        private float _splashElapsedSeconds;

        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;

            _settingsManager = new SettingsManager(new PlayerPrefsSettingsStore());
            _audioManager = GetComponent<AudioManager>();
            if (_audioManager == null)
                _audioManager = gameObject.AddComponent<AudioManager>();
            _audioManager.Initialize(_settingsManager);

            _uiRoot = GreyboxCanvasBuilder.Build(transform);
            _uiRoot.AppShell.AttachServices(_settingsManager, _audioManager, _legalLinks);
            _uiRoot.GameplayUI.AttachAudioService(_audioManager);
            _uiRoot.ResultsUI.AttachAudioService(_audioManager);

            _uiRoot.AppShell.PlayRequested += HandleEnterSkillzFlow;
            _uiRoot.GameplayUI.StartMockMatchRequested += StartNewMockMatch;
            _uiRoot.GameplayUI.BackToMainMenuRequested += HandleBackToMainMenu;
            _uiRoot.ResultsUI.PlayAgainRequested += HandlePlayAgainRequested;
            _uiRoot.ResultsUI.ReturnToSkillzRequested += HandleReturnToSkillz;

            InitializeQuestionBank();
            InitializeSkillzProvider();
        }

        private void Start()
        {
            _lastRealtimeSeconds = Time.realtimeSinceStartupAsDouble;

            if (_skipMenuDirectlyToMatch && _skillzService.IsMockProvider)
            {
                _uiRoot.AppShell.HideAllShellPanels();
                StartNewMockMatch();
                return;
            }

            _inSplashSequence = true;
            _splashElapsedSeconds = 0f;
            _uiRoot.AppShell.ShowSplash();
            string label = _skillzService.IsMockProvider
                ? "Initializing [MOCK] Skillz & word bank..."
                : "Initializing Skillz Sandbox & word bank...";
            _uiRoot.AppShell.UpdateSplashProgress(0.25f, label, _skillzService.IsMockProvider);
        }

        private void Update()
        {
            double nowSeconds = Time.realtimeSinceStartupAsDouble;
            long deltaMs = (long)Math.Round((nowSeconds - _lastRealtimeSeconds) * 1000.0);
            _lastRealtimeSeconds = nowSeconds;

            if (deltaMs <= 0)
                return;

            float deltaSec = deltaMs / 1000f;

            if (_inSplashSequence)
            {
                _splashElapsedSeconds += deltaSec;
                float progress = _splashDurationSeconds > 0f
                    ? Mathf.Clamp01(_splashElapsedSeconds / _splashDurationSeconds)
                    : 1f;

                _uiRoot.AppShell.UpdateSplashProgress(
                    progress,
                    progress < 0.85f ? "Loading validated trivia bank..." : "Ready!",
                    _skillzService.IsMockProvider);

                if (progress >= 1f)
                {
                    _inSplashSequence = false;
                    _uiRoot.AppShell.ShowMainMenu();
                }
                return;
            }

            if (_syncTransport != null && _matchManager != null && _matchManager.CurrentState != MatchState.Results)
            {
                _syncTransport.PumpEvents();
                _matchManager.Tick(deltaMs, _syncTransport.EstimatedServerTimeMs);
            }
            else if (_localTransport != null && _matchManager != null && _matchManager.CurrentState != MatchState.Results)
            {
                _localTransport.AdvanceTime(deltaMs);
                _matchManager.Tick(deltaMs, _localTransport.CurrentServerTimeMs);
            }

            if (_uiRoot != null && _uiRoot.ResultsUI != null && _uiRoot.ResultsUI.Animator != null && _uiRoot.ResultsUI.Animator.IsPlaying)
            {
                _uiRoot.ResultsUI.Animator.TickAnimation(deltaSec);
            }
        }

        private void OnDestroy()
        {
            CleanupActiveMatch();

            if (_skillzService != null)
            {
                _skillzService.MatchWillBegin -= HandleRealSkillzMatchWillBegin;
                _skillzService.SkillzWillExit -= HandleSkillzWillExit;
                if (_skillzService is IDisposable disposable)
                    disposable.Dispose();
            }

            if (_uiRoot != null)
            {
                _uiRoot.AppShell.PlayRequested -= HandleEnterSkillzFlow;
                _uiRoot.GameplayUI.StartMockMatchRequested -= StartNewMockMatch;
                _uiRoot.GameplayUI.BackToMainMenuRequested -= HandleBackToMainMenu;
                _uiRoot.ResultsUI.PlayAgainRequested -= HandlePlayAgainRequested;
                _uiRoot.ResultsUI.ReturnToSkillzRequested -= HandleReturnToSkillz;
            }
        }

        private void InitializeQuestionBank()
        {
            _questionManager = new QuestionManager();

            string rawJson = null;
            if (_questionBankOverride != null)
            {
                rawJson = _questionBankOverride.text;
            }
            else
            {
                string defaultPath = Path.Combine(Application.dataPath, "_Game/Data/questions_sample_v1.json");
                if (File.Exists(defaultPath))
                    rawJson = File.ReadAllText(defaultPath);
            }

            if (string.IsNullOrWhiteSpace(rawJson))
            {
                Debug.LogError("[WinWithWords] Question bank JSON not found. Assign _questionBankOverride on MatchBootstrap for mobile builds.");
                return;
            }

            QuestionBankDocument doc = JsonUtility.FromJson<QuestionBankDocument>(rawJson);
            if (!_questionManager.LoadAndValidate(doc))
            {
                Debug.LogError("[WinWithWords] Question bank validation failed:\n" +
                               string.Join("\n", _questionManager.LastValidationReport.Issues));
            }
        }

        private void InitializeSkillzProvider()
        {
            bool useRealSdk = ShouldUseRealSkillzSdk();
            if (useRealSdk && SkillzServiceRegistry.TryCreateRealService(out ISkillzService realService))
            {
                _skillzService = realService;
                _skillzService.MatchWillBegin += HandleRealSkillzMatchWillBegin;
                _skillzService.SkillzWillExit += HandleSkillzWillExit;
                _skillzService.Initialize(string.Empty, SkillzEnvironment.Sandbox);
                _uiRoot.GameplayUI.SetEnvironmentBanner(
                    "[SKILLZ SANDBOX SDK • LOCAL TRANSPORT — ONLINE SERVER PENDING]");
                return;
            }

            var mockConfig = MockSkillzConfig.CreateDefault();
            _mockSkillzService = new MockSkillzService(mockConfig);
            _skillzService = _mockSkillzService;
            _skillzService.Initialize(mockConfig.MockGameId, SkillzEnvironment.Sandbox);
        }

        private bool ShouldUseRealSkillzSdk()
        {
            switch (_skillzMode)
            {
                case SkillzProviderMode.ForceRealSkillzSdk:
                    return true;
                case SkillzProviderMode.ForceMockSkillz:
                    return false;
                default:
                    return !Application.isEditor;
            }
        }

        private void HandleEnterSkillzFlow()
        {
            _uiRoot.ResultsUI.Hide();

            if (!_skillzService.IsMockProvider)
            {
                // Official Skillz SDK owns tournament selection & matchmaking UI
                _uiRoot.GameplayUI.HideAllMatchPanels();
                _skillzService.LaunchSkillzUI();
                return;
            }

            _skillzService.LaunchSkillzUI();
            _uiRoot.GameplayUI.ShowMockLobby();
        }

        private void HandleRealSkillzMatchWillBegin(SkillzMatchInfo matchInfo)
        {
            StartMatchWithInfo(matchInfo);
        }

        private void HandleSkillzWillExit()
        {
            HandleBackToMainMenu();
        }

        private void HandleBackToMainMenu()
        {
            CleanupActiveMatch();
            _uiRoot.ResultsUI.Hide();
            _uiRoot.GameplayUI.HideAllMatchPanels();
            _uiRoot.AppShell.ShowMainMenu();
        }

        private void HandlePlayAgainRequested()
        {
            if (!_skillzService.IsMockProvider)
            {
                HandleReturnToSkillz();
                return;
            }

            StartNewMockMatch();
        }

        private void StartNewMockMatch()
        {
            if (_mockSkillzService == null)
                return;

            if (!_mockSkillzService.StartMockMatchmaking("MOCK_TOURN_PRACTICE_01"))
            {
                Debug.LogError("[WinWithWords] Failed to start mock matchmaking.");
                return;
            }

            SkillzMatchInfo matchInfo = _mockSkillzService.CompleteMockMatchmaking();
            if (matchInfo == null)
            {
                Debug.LogError("[WinWithWords] Mock matchmaking did not return a match.");
                return;
            }

            StartMatchWithInfo(matchInfo);
        }

        private void StartMatchWithInfo(SkillzMatchInfo matchInfo)
        {
            CleanupActiveMatch();

            _uiRoot.AppShell.HideAllShellPanels();
            _uiRoot.ResultsUI.Hide();

            var matchConfig = new MatchConfig(
                questionsPerMatch: MatchConfig.ConfirmedQuestionsPerMatch,
                optionsPerQuestion: MatchConfig.ConfirmedOptionsPerQuestion,
                questionDurationMs: _questionDurationSeconds * 1000,
                countdownDurationMs: _countdownSeconds * 1000,
                questionRevealDurationMs: _revealSeconds * 1000,
                allowEarlyQuestionTransition: _allowEarlyQuestionTransition);

            var tlsConfig = new SkillzSyncTlsConfig(
                string.IsNullOrWhiteSpace(_syncTlsTargetHost) ? SkillzSyncTlsConfig.DevExampleTargetHost : _syncTlsTargetHost,
                string.IsNullOrWhiteSpace(_syncTlsPublicKeyHex) ? SkillzSyncTlsConfig.DevExamplePublicKeyHex : _syncTlsPublicKeyHex);

            IMultiplayerTransport selectedTransport = null;
            SkillzMatchInfo effectiveMatchInfo = matchInfo;
            string banner;

            if (_syncTransportMode == SyncTransportMode.ForceLocalSyncServerForTesting)
            {
                var endpoint = new SkillzSyncEndpoint(_localSyncHost, _localSyncPort, tlsConfig);
                _syncTransport = new SkillzSyncTransport(endpoint);
                selectedTransport = _syncTransport;

                string localId = string.IsNullOrWhiteSpace(_localSyncPlayerId) ? matchInfo.LocalPlayerId : _localSyncPlayerId.Trim();
                effectiveMatchInfo = new SkillzMatchInfo(
                    matchId: _localSyncMatchId,
                    localPlayerId: localId,
                    localPlayerName: $"Player {localId}",
                    opponentPlayerId: matchInfo.OpponentPlayerId,
                    opponentPlayerName: matchInfo.OpponentPlayerName,
                    isRealTimeSynchronous: true,
                    connectionEndpoint: $"{_localSyncHost}:{_localSyncPort}",
                    connectionToken: _localSyncMatchToken,
                    environment: matchInfo.Environment);

                banner = $"[SKILLZ SYNC SERVER • LOCAL 2-CLIENT TEST • {_localSyncHost}:{_localSyncPort}]";
            }
            else if (_syncTransportMode == SyncTransportMode.AutoUseSkillzSyncWhenEndpointProvided &&
                     matchInfo.IsRealTimeSynchronous &&
                     SkillzSyncEndpoint.TryParse(matchInfo.ConnectionEndpoint, tlsConfig, out SkillzSyncEndpoint realEndpoint))
            {
                _syncTransport = new SkillzSyncTransport(realEndpoint);
                selectedTransport = _syncTransport;
                banner = $"[SKILLZ SYNC SERVER • LIVE 1V1 • {matchInfo.MatchId}]";
            }
            else
            {
                if (_questionManager == null || _questionManager.AvailableQuestionCount < MatchConfig.ConfirmedQuestionsPerMatch)
                {
                    Debug.LogError("[WinWithWords] Cannot start local match: insufficient validated questions.");
                    return;
                }

                int? seed = matchInfo.MatchId != null ? matchInfo.MatchId.GetHashCode() : (int?)null;
                IReadOnlyList<QuestionRecord> matchQuestions = _questionManager.SelectMatchQuestions(
                    matchConfig.QuestionsPerMatch,
                    deterministicSeed: seed);

                var opponentConfig = new SimulatedOpponentConfig
                {
                    AccuracyProbability = _mockOpponentAccuracy,
                    MinReactionMs = _mockOpponentMinReactionMs,
                    MaxReactionMs = _mockOpponentMaxReactionMs
                };

                var simulatedOpponent = new SimulatedOpponent(
                    matchInfo.OpponentPlayerId,
                    matchInfo.OpponentPlayerName,
                    opponentConfig);

                var localSummary = new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName);

                _localTransport = new LocalSimulatedTransport(
                    matchConfig,
                    matchQuestions,
                    localSummary,
                    simulatedOpponent);
                selectedTransport = _localTransport;

                banner = _skillzService.IsMockProvider
                    ? $"[MOCK SKILLZ • LOCAL SIMULATED 1V1 • {matchInfo.MatchId} — NOT ONLINE]"
                    : $"[SKILLZ SANDBOX • {matchInfo.MatchId} • LOCAL TRANSPORT — SYNC SERVER NOT ASSIGNED]";
            }

            _matchManager = new MatchManager(_skillzService, selectedTransport, matchConfig);
            _matchManager.MatchFinished += HandleMatchFinished;

            _uiRoot.GameplayUI.AttachMatchManager(_matchManager);
            _uiRoot.GameplayUI.SetEnvironmentBanner(banner);

            _matchManager.StartMatchSession(effectiveMatchInfo);
            _lastRealtimeSeconds = Time.realtimeSinceStartupAsDouble;
        }

        private void HandleMatchFinished(MatchFinalSummary summary)
        {
            _uiRoot.ResultsUI.Show(summary);
        }

        private void HandleReturnToSkillz()
        {
            if (_matchManager != null)
                _matchManager.RequestReturnToSkillz();

            _uiRoot.ResultsUI.Hide();

            if (_skillzService.IsMockProvider)
            {
                _uiRoot.GameplayUI.ShowMockLobby();
            }
            else
            {
                _uiRoot.GameplayUI.HideAllMatchPanels();
            }
        }

        private void CleanupActiveMatch()
        {
            if (_matchManager != null)
            {
                _matchManager.MatchFinished -= HandleMatchFinished;
                if (_uiRoot != null)
                    _uiRoot.GameplayUI.DetachMatchManager();
                _matchManager.Dispose();
                _matchManager = null;
            }

            if (_syncTransport != null)
            {
                _syncTransport.Dispose();
                _syncTransport = null;
            }

            if (_localTransport != null)
            {
                _localTransport.Dispose();
                _localTransport = null;
            }
        }
    }
}
