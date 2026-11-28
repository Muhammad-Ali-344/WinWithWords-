using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using WinWithWords.Core;
using WinWithWords.Gameplay;
using WinWithWords.Questions;
using WinWithWords.Skillz;
using WinWithWords.Skillz.Mock;
using WinWithWords.UI;

namespace WinWithWords.App
{
    /// <summary>
    /// Composition Root for the playable greybox match scene.
    /// This is the ONLY runtime class that selects MockSkillzService and LocalSimulatedTransport.
    /// Replacing MockSkillzService with the real SkillzSdkService later requires swapping only this bootstrap.
    /// </summary>
    public sealed class MatchBootstrap : MonoBehaviour
    {
        [Header("Proposed Match Defaults (Configurable - Pending Client Approval)")]
        [SerializeField, Range(3, 30)] private int _questionDurationSeconds = 10;
        [SerializeField, Range(1, 5)] private int _countdownSeconds = 3;
        [SerializeField, Range(1, 5)] private int _revealSeconds = 2;
        [SerializeField] private bool _allowEarlyQuestionTransition = false;

        [Header("Local [MOCK] Opponent Settings")]
        [SerializeField, Range(0f, 1f)] private float _mockOpponentAccuracy = 0.70f;
        [SerializeField] private int _mockOpponentMinReactionMs = 1_800;
        [SerializeField] private int _mockOpponentMaxReactionMs = 7_500;

        [Header("Question Bank Override (Optional)")]
        [SerializeField] private TextAsset _questionBankOverride = null;

        private MockSkillzService _mockSkillzService;
        private ISkillzService _skillzService;
        private QuestionManager _questionManager;
        private LocalSimulatedTransport _localTransport;
        private MatchManager _matchManager;
        private GreyboxUIRoot _uiRoot;
        private double _lastRealtimeSeconds;

        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;

            _uiRoot = GreyboxCanvasBuilder.Build(transform);
            _uiRoot.GameplayUI.StartMockMatchRequested += StartNewMockMatch;
            _uiRoot.ResultsUI.PlayAgainRequested += StartNewMockMatch;
            _uiRoot.ResultsUI.ReturnToSkillzRequested += HandleReturnToMockSkillz;

            InitializeQuestionBank();
            InitializeMockSkillz();
        }

        private void Start()
        {
            _lastRealtimeSeconds = Time.realtimeSinceStartupAsDouble;
            StartNewMockMatch();
        }

        private void Update()
        {
            // Use monotonic realtimeSinceStartupAsDouble so minimizing/focus loss does NOT pause match timers
            double nowSeconds = Time.realtimeSinceStartupAsDouble;
            long deltaMs = (long)Math.Round((nowSeconds - _lastRealtimeSeconds) * 1000.0);
            _lastRealtimeSeconds = nowSeconds;

            if (deltaMs > 0)
            {
                if (_localTransport != null && _matchManager != null && _matchManager.CurrentState != MatchState.Results)
                {
                    _localTransport.AdvanceTime(deltaMs);
                    _matchManager.Tick(deltaMs, _localTransport.CurrentServerTimeMs);
                }

                if (_uiRoot != null && _uiRoot.ResultsUI != null && _uiRoot.ResultsUI.Animator != null && _uiRoot.ResultsUI.Animator.IsPlaying)
                {
                    _uiRoot.ResultsUI.Animator.TickAnimation(deltaMs / 1000f);
                }
            }
        }

        private void OnDestroy()
        {
            CleanupActiveMatch();

            if (_uiRoot != null)
            {
                _uiRoot.GameplayUI.StartMockMatchRequested -= StartNewMockMatch;
                _uiRoot.ResultsUI.PlayAgainRequested -= StartNewMockMatch;
                _uiRoot.ResultsUI.ReturnToSkillzRequested -= HandleReturnToMockSkillz;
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
                Debug.LogError("[WinWithWords] Question bank JSON not found.");
                return;
            }

            QuestionBankDocument doc = JsonUtility.FromJson<QuestionBankDocument>(rawJson);
            if (!_questionManager.LoadAndValidate(doc))
            {
                Debug.LogError("[WinWithWords] Question bank validation failed:\n" +
                               string.Join("\n", _questionManager.LastValidationReport.Issues));
            }
        }

        private void InitializeMockSkillz()
        {
            var mockConfig = MockSkillzConfig.CreateDefault();
            _mockSkillzService = new MockSkillzService(mockConfig);
            _skillzService = _mockSkillzService;

            _skillzService.Initialize(mockConfig.MockGameId, SkillzEnvironment.Sandbox);
            _skillzService.LaunchSkillzUI();
        }

        private void StartNewMockMatch()
        {
            CleanupActiveMatch();

            if (_questionManager == null || _questionManager.AvailableQuestionCount < MatchConfig.ConfirmedQuestionsPerMatch)
            {
                Debug.LogError("[WinWithWords] Cannot start match: insufficient validated questions.");
                return;
            }

            _uiRoot.ResultsUI.Hide();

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

            var matchConfig = new MatchConfig(
                questionsPerMatch: MatchConfig.ConfirmedQuestionsPerMatch,
                optionsPerQuestion: MatchConfig.ConfirmedOptionsPerQuestion,
                questionDurationMs: _questionDurationSeconds * 1000,
                countdownDurationMs: _countdownSeconds * 1000,
                questionRevealDurationMs: _revealSeconds * 1000,
                allowEarlyQuestionTransition: _allowEarlyQuestionTransition);

            IReadOnlyList<QuestionRecord> matchQuestions = _questionManager.SelectMatchQuestions(matchConfig.QuestionsPerMatch);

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

            _matchManager = new MatchManager(_skillzService, _localTransport, matchConfig);
            _matchManager.MatchFinished += HandleMatchFinished;

            _uiRoot.GameplayUI.AttachMatchManager(_matchManager);
            _uiRoot.GameplayUI.SetEnvironmentBanner(
                $"[MOCK SKILLZ • LOCAL SIMULATED 1V1 • {matchInfo.MatchId} — NOT ONLINE]");

            _matchManager.StartMatchSession(matchInfo);
            _lastRealtimeSeconds = Time.realtimeSinceStartupAsDouble;
        }

        private void HandleMatchFinished(MatchFinalSummary summary)
        {
            _uiRoot.ResultsUI.Show(summary);
        }

        private void HandleReturnToMockSkillz()
        {
            if (_matchManager != null)
                _matchManager.RequestReturnToSkillz();

            _uiRoot.ResultsUI.Hide();
            _uiRoot.GameplayUI.ShowMockLobby();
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

            if (_localTransport != null)
            {
                _localTransport.Dispose();
                _localTransport = null;
            }
        }
    }
}
