using System.Collections.Generic;
using NUnit.Framework;
using WinWithWords.Skillz;
using WinWithWords.Skillz.Mock;

namespace WinWithWords.Tests.EditMode
{
    public sealed class MockSkillzLifecycleTests
    {
        [Test]
        public void Initialize_PopulatesClearlyLabeledMockPlayerAndTournaments_WithZeroCashClaims()
        {
            var service = new MockSkillzService();
            bool initializedEventFired = false;
            service.Initialized += () => initializedEventFired = true;

            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);

            Assert.IsTrue(initializedEventFired);
            Assert.IsTrue(service.IsInitialized);
            Assert.IsTrue(service.IsMockProvider);
            Assert.AreEqual(SkillzEnvironment.Sandbox, service.Environment);

            Assert.IsNotNull(service.LocalPlayer);
            Assert.IsTrue(service.LocalPlayer.IsMockData);
            Assert.IsTrue(service.LocalPlayer.IsLocalPlayer);
            StringAssert.Contains("MOCK", service.LocalPlayer.PlayerId);
            StringAssert.Contains("[MOCK]", service.LocalPlayer.DisplayName);

            IReadOnlyList<SkillzTournamentInfo> tournaments = service.GetAvailableTournaments();
            Assert.GreaterOrEqual(tournaments.Count, 1);
            foreach (SkillzTournamentInfo t in tournaments)
            {
                Assert.IsTrue(t.IsMockData);
                Assert.IsTrue(t.IsPracticeOnly, "Mock tournaments must never simulate real-money cash tournaments.");
                Assert.IsTrue(t.IsRealTimeSynchronous);
                StringAssert.Contains("MOCK", t.TournamentId);
                StringAssert.Contains("[MOCK]", t.Title);
            }
        }

        [Test]
        public void Initialize_BlocksProductionEnvironmentAndFiresFailure()
        {
            var service = new MockSkillzService();
            string error = null;
            service.InitializationFailed += msg => error = msg;

            service.Initialize("ANY_ID", SkillzEnvironment.Production);

            Assert.IsFalse(service.IsInitialized);
            Assert.AreEqual(0, service.InitializeCallCount);
            Assert.IsNotNull(error);
            StringAssert.Contains("[MOCK SKILLZ]", error);
        }

        [Test]
        public void Initialize_FailureSimulation_FiresInitializationFailedWithoutMarkingInitialized()
        {
            var config = MockSkillzConfig.CreateDefault();
            config.SimulateInitializationFailure = true;

            var service = new MockSkillzService(config);
            string error = null;
            service.InitializationFailed += msg => error = msg;

            service.Initialize(config.MockGameId, SkillzEnvironment.Sandbox);

            Assert.IsFalse(service.IsInitialized);
            Assert.AreEqual(0, service.InitializeCallCount);
            Assert.IsNotNull(error);
            StringAssert.Contains("[MOCK SKILLZ]", error);
        }

        [Test]
        public void FullMockMatchmakingAndScoreSubmissionLifecycle_TransitionsCleanlyAndReturnsToLobby()
        {
            var service = new MockSkillzService();
            var states = new List<SkillzMatchmakingState>();
            SkillzMatchInfo launchedMatch = null;
            SkillzScoreSubmissionResult submittedResult = null;

            service.MatchmakingStateChanged += s => states.Add(s);
            service.MatchWillBegin += m => launchedMatch = m;
            service.ScoreSubmitted += r => submittedResult = r;

            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            service.LaunchSkillzUI();
            Assert.AreEqual(SkillzMatchmakingState.InLobby, service.MatchmakingState);

            Assert.IsTrue(service.StartMockMatchmaking("MOCK_TOURN_PRACTICE_01"));
            Assert.AreEqual(SkillzMatchmakingState.Searching, service.MatchmakingState);

            SkillzMatchInfo match = service.CompleteMockMatchmaking();
            Assert.IsNotNull(match);
            Assert.AreSame(match, launchedMatch);
            Assert.AreSame(match, service.ActiveMatch);
            Assert.IsTrue(match.IsMockData);
            Assert.IsTrue(match.IsRealTimeSynchronous);
            StringAssert.StartsWith("MOCK_MATCH_", match.MatchId);
            StringAssert.Contains("[MOCK]", match.OpponentPlayerName);
            Assert.IsTrue(service.IsMatchInProgress);

            bool successCalled = false;
            service.SubmitScore(6420, () => successCalled = true, err => Assert.Fail(err));

            Assert.IsTrue(successCalled);
            Assert.IsFalse(service.IsMatchInProgress);
            Assert.AreEqual(6420, service.LastSubmittedScore);
            Assert.IsNotNull(submittedResult);
            Assert.IsTrue(submittedResult.Succeeded);
            Assert.IsFalse(submittedResult.UsedFallbackDisplay);
            Assert.IsTrue(submittedResult.IsMockResult);

            service.ReturnToSkillz();
            Assert.IsTrue(service.ReturnedToSkillz);
            Assert.AreEqual(SkillzMatchmakingState.InLobby, service.MatchmakingState);

            CollectionAssert.Contains(states, SkillzMatchmakingState.InLobby);
            CollectionAssert.Contains(states, SkillzMatchmakingState.Searching);
            CollectionAssert.Contains(states, SkillzMatchmakingState.OpponentFound);
            CollectionAssert.Contains(states, SkillzMatchmakingState.MatchReady);
        }

        [Test]
        public void DuplicateScoreSubmission_IsRejectedForAlreadySubmittedMatch()
        {
            var service = new MockSkillzService();
            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            service.LaunchSkillzUI();
            service.StartMockMatchmaking();
            service.CompleteMockMatchmaking();

            int successCount = 0;
            string duplicateError = null;

            service.SubmitScore(5100, () => successCount++, err => Assert.Fail(err));
            service.SubmitScore(5100, () => Assert.Fail("Duplicate score submission must be rejected."), err => duplicateError = err);

            Assert.AreEqual(1, successCount);
            Assert.AreEqual(5100, service.LastSubmittedScore);
            Assert.IsNotNull(duplicateError);
            StringAssert.Contains("Duplicate", duplicateError);
        }

        [Test]
        public void ScoreSubmissionFailure_AllowsFallbackDisplayAndBlocksDuplicateFallback()
        {
            var service = new MockSkillzService();
            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            service.LaunchSkillzUI();
            service.StartMockMatchmaking();
            service.CompleteMockMatchmaking();

            service.SimulateScoreSubmissionFailure = true;
            int submissionEvents = 0;
            service.ScoreSubmitted += _ => submissionEvents++;

            bool failureCalled = false;
            service.SubmitScore(7490, () => Assert.Fail("Expected simulated failure."), err =>
            {
                failureCalled = true;
                service.DisplayTournamentResultsWithScore(7490);
            });

            // Second fallback call for the same finalized match should be ignored
            service.DisplayTournamentResultsWithScore(9999);

            Assert.IsTrue(failureCalled);
            Assert.IsTrue(service.FallbackResultsDisplayed);
            Assert.AreEqual(7490, service.LastSubmittedScore);
            Assert.IsTrue(service.LastSubmissionResult.UsedFallbackDisplay);
            Assert.IsTrue(service.LastSubmissionResult.IsMockResult);
            Assert.AreEqual(2, submissionEvents); // 1 failed SubmitScore + 1 successful fallback
        }

        [Test]
        public void MatchmakingFailureAndOpponentNoShow_TransitionToFailedWithoutLaunchingMatch()
        {
            var service = new MockSkillzService();
            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            bool matchLaunched = false;
            service.MatchWillBegin += _ => matchLaunched = true;

            // Case 1: Matchmaking failure
            service.SimulateMatchmakingFailure = true;
            service.StartMockMatchmaking();
            Assert.IsNull(service.CompleteMockMatchmaking());
            Assert.AreEqual(SkillzMatchmakingState.Failed, service.MatchmakingState);
            Assert.IsFalse(matchLaunched);

            // Case 2: Opponent no-show
            service.SimulateMatchmakingFailure = false;
            service.SimulateOpponentNoShow = true;
            service.StartMockMatchmaking();
            Assert.IsNull(service.CompleteMockMatchmaking());
            Assert.AreEqual(SkillzMatchmakingState.Failed, service.MatchmakingState);
            Assert.IsFalse(matchLaunched);
            Assert.IsFalse(service.IsMatchInProgress);
        }

        [Test]
        public void MatchmakingCancelAndAbortMatch_ResetMatchStateSafely()
        {
            var service = new MockSkillzService();
            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            service.LaunchSkillzUI();

            service.StartMockMatchmaking();
            service.CancelMockMatchmaking();
            Assert.AreEqual(SkillzMatchmakingState.Cancelled, service.MatchmakingState);
            Assert.IsFalse(service.IsMatchInProgress);

            service.StartMockMatchmaking();
            service.CompleteMockMatchmaking();
            Assert.IsTrue(service.IsMatchInProgress);

            service.AbortMatch("Opponent disconnected past grace window");
            Assert.IsTrue(service.MatchAborted);
            Assert.IsFalse(service.IsMatchInProgress);
            Assert.AreEqual(SkillzMatchmakingState.Idle, service.MatchmakingState);

            // Score submission after abort must be rejected
            bool failedAfterAbort = false;
            service.SubmitScore(1000, () => Assert.Fail("Should not accept score after abort."), _ => failedAfterAbort = true);
            Assert.IsTrue(failedAfterAbort);
        }

        [Test]
        public void AllMockLogs_AreExplicitlyPrefixedWithMockTag()
        {
            var service = new MockSkillzService();
            service.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            service.LaunchSkillzUI();
            service.StartMockMatchmaking();
            service.CompleteMockMatchmaking();
            service.SubmitScore(1080, null, null);
            service.ReturnToSkillz();

            Assert.GreaterOrEqual(service.MockLogs.Count, 5);
            foreach (string logEntry in service.MockLogs)
            {
                StringAssert.StartsWith("[MOCK SKILLZ]", logEntry);
            }
        }
    }
}
