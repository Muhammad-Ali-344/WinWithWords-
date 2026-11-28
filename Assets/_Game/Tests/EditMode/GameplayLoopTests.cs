using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using WinWithWords.Core;
using WinWithWords.Gameplay;
using WinWithWords.Questions;
using WinWithWords.Skillz;
using WinWithWords.Skillz.Mock;

namespace WinWithWords.Tests.EditMode
{
    public sealed class GameplayLoopTests
    {
        private static QuestionBankDocument CreateValidEightQuestionDoc()
        {
            var questions = new QuestionRecord[8];
            for (int i = 0; i < 8; i++)
            {
                questions[i] = new QuestionRecord
                {
                    id = $"Q{i + 1:D3}",
                    category = (i % 4) switch
                    {
                        0 => "Vocabulary",
                        1 => "Synonyms",
                        2 => "Spelling",
                        _ => "Grammar"
                    },
                    difficulty = i < 3 ? "Easy" : (i < 6 ? "Medium" : "Hard"),
                    question = $"Sample verified trivia question #{i + 1}?",
                    options = new[] { $"OptA_{i}", $"OptB_{i}", $"OptC_{i}", $"OptD_{i}" },
                    correctAnswerIndex = i % 4
                };
            }

            return new QuestionBankDocument
            {
                schemaVersion = "1.0.0",
                contentVersion = "0.1.0-test",
                questions = questions
            };
        }

        [Test]
        public void QuestionManager_LoadsValidBankAndSelectsEightUniqueQuestions()
        {
            var manager = new QuestionManager();
            Assert.IsTrue(manager.LoadAndValidate(CreateValidEightQuestionDoc()));
            Assert.AreEqual(8, manager.AvailableQuestionCount);

            IReadOnlyList<QuestionRecord> selected = manager.SelectMatchQuestions(8, deterministicSeed: 42);
            Assert.AreEqual(8, selected.Count);

            var uniqueIds = new HashSet<string>();
            for (int i = 0; i < selected.Count; i++)
            {
                Assert.IsTrue(uniqueIds.Add(selected[i].id), "No repeated question IDs allowed in a match.");
                Assert.AreEqual(4, selected[i].options.Length);
            }
        }

        [Test]
        public void QuestionManager_RejectsInvalidBankOrInsufficientQuestions()
        {
            var manager = new QuestionManager();
            var shortDoc = new QuestionBankDocument
            {
                schemaVersion = "1.0.0",
                contentVersion = "0.1.0-short",
                questions = new[]
                {
                    new QuestionRecord
                    {
                        id = "Q001",
                        category = "Vocabulary",
                        difficulty = "Easy",
                        question = "Only one question?",
                        options = new[] { "A", "B", "C", "D" },
                        correctAnswerIndex = 0
                    }
                }
            };

            Assert.IsTrue(manager.LoadAndValidate(shortDoc));
            Assert.Throws<InvalidOperationException>(() => manager.SelectMatchQuestions(8));
        }

        [Test]
        public void MatchTimerController_TracksDeadlineEmitsLowTimeWarningAndExpiresOnce()
        {
            var timer = new MatchTimerController(lowTimeThresholdMs: 3_000);
            int lowTimeCount = 0;
            int expiredCount = 0;
            timer.LowTimeWarningTriggered += () => lowTimeCount++;
            timer.TimerExpired += () => expiredCount++;

            timer.StartWindow(startTimeMs: 1_000, deadlineTimeMs: 11_000);
            Assert.IsTrue(timer.IsRunning);
            Assert.AreEqual(10_000, timer.RemainingMs);
            Assert.AreEqual(10, timer.RemainingSecondsCeil);

            timer.Update(5_000);
            Assert.AreEqual(6_000, timer.RemainingMs);
            Assert.AreEqual(0, lowTimeCount);

            timer.Update(8_500); // 2,500 ms left -> low-time warning
            Assert.AreEqual(2_500, timer.RemainingMs);
            Assert.IsTrue(timer.IsInLowTimeWarning);
            Assert.AreEqual(1, lowTimeCount);

            timer.Update(9_500); // Still low time -> must not emit twice
            Assert.AreEqual(1, lowTimeCount);

            timer.Update(11_000); // Deadline reached -> expires once
            Assert.AreEqual(0, timer.RemainingMs);
            Assert.IsFalse(timer.IsRunning);
            Assert.AreEqual(1, expiredCount);

            timer.Update(12_000); // Subsequent ticks must not re-fire
            Assert.AreEqual(1, expiredCount);
        }

        [Test]
        public void MatchTimerController_DoesNotMoveBackwardsOnStaleTimestamp()
        {
            var timer = new MatchTimerController();
            timer.StartWindow(1_000, 11_000);

            timer.Update(6_000);
            Assert.AreEqual(5_000, timer.RemainingMs);

            // Simulate out-of-order / tampered backwards clock reading
            timer.Update(2_000);
            Assert.AreEqual(5_000, timer.RemainingMs);
        }

        [Test]
        public void SimulatedOpponent_LabelsAsMockAndSubmitsSingleValidAnswerPerQuestion()
        {
            var config = new SimulatedOpponentConfig
            {
                AccuracyProbability = 1.0,
                NoAnswerProbability = 0.0,
                MinReactionMs = 1_500,
                MaxReactionMs = 2_000,
                DeterministicSeed = 7
            };

            var opponent = new SimulatedOpponent("MOCK_OPP_1", "TestRival", config);
            Assert.IsTrue(opponent.IsMockOpponent);
            StringAssert.Contains("[MOCK]", opponent.DisplayName);

            QuestionRecord q = CreateValidEightQuestionDoc().questions[0];
            opponent.PlanForQuestion(0, q, questionStartTimeMs: 1_000, questionDeadlineTimeMs: 11_000);

            Assert.IsFalse(opponent.TryDequeueScheduledAnswer(0, 1_500, out _));
            Assert.IsTrue(opponent.TryDequeueScheduledAnswer(0, 3_500, out int choice));
            Assert.AreEqual(q.correctAnswerIndex, choice);

            // Second dequeue for same question must return false (single answer lock)
            Assert.IsFalse(opponent.TryDequeueScheduledAnswer(0, 5_000, out _));
        }

        [Test]
        public void MatchManager_FullEightQuestionMatch_LocksAnswersHidesEarlyRevealAndSubmitsMockSkillzScore()
        {
            var mockSkillz = new MockSkillzService();
            mockSkillz.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            mockSkillz.LaunchSkillzUI();
            mockSkillz.StartMockMatchmaking("MOCK_TOURN_PRACTICE_01");
            SkillzMatchInfo matchInfo = mockSkillz.CompleteMockMatchmaking();

            var matchConfig = MatchConfig.CreateProposedDefaults();
            var questionMgr = new QuestionManager();
            Assert.IsTrue(questionMgr.LoadAndValidate(CreateValidEightQuestionDoc()));
            IReadOnlyList<QuestionRecord> selectedQuestions = questionMgr.SelectMatchQuestions(8, deterministicSeed: 12);

            var opponent = new SimulatedOpponent(
                matchInfo.OpponentPlayerId,
                matchInfo.OpponentPlayerName,
                new SimulatedOpponentConfig
                {
                    AccuracyProbability = 0.0, // Opponent answers wrong so local player wins deterministically
                    NoAnswerProbability = 0.0,
                    MinReactionMs = 2_000,
                    MaxReactionMs = 3_000,
                    DeterministicSeed = 99
                });

            using var transport = new LocalSimulatedTransport(
                matchConfig,
                selectedQuestions,
                new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName),
                opponent);

            using var matchManager = new MatchManager(mockSkillz, transport, matchConfig);

            int presentedCount = 0;
            int revealedCount = 0;
            MatchFinalSummary finalSummary = null;

            matchManager.QuestionPresented += _ => presentedCount++;
            matchManager.QuestionRevealed += _ => revealedCount++;
            matchManager.MatchFinished += s => finalSummary = s;

            matchManager.StartMatchSession(matchInfo);
            Assert.AreEqual(MatchState.Countdown, matchManager.CurrentState);

            // Advance past 3s countdown -> Question 1 active
            AdvanceBoth(transport, matchManager, 3_000);
            Assert.AreEqual(MatchState.QuestionActive, matchManager.CurrentState);

            for (int qIdx = 0; qIdx < 8; qIdx++)
            {
                Assert.AreEqual(qIdx, matchManager.CurrentQuestionIndex);

                // Local player answers correctly after 2s (8s remaining -> 1,080 pts)
                AdvanceBoth(transport, matchManager, 2_000);
                int correctIdx = selectedQuestions[qIdx].correctAnswerIndex;
                Assert.IsTrue(matchManager.SubmitLocalAnswer(correctIdx));
                Assert.AreEqual(MatchState.AnswerLocked, matchManager.CurrentState);

                // Correct answer MUST NOT be revealed yet before the 10s window ends
                Assert.AreEqual(qIdx, revealedCount);

                // Duplicate / changed answer after lock MUST be rejected
                Assert.IsFalse(matchManager.SubmitLocalAnswer((correctIdx + 1) % 4));

                // Finish remaining 8s of the 10s question window
                AdvanceBoth(transport, matchManager, 8_000);
                Assert.AreEqual(qIdx + 1, revealedCount);

                if (qIdx < 7)
                {
                    Assert.AreEqual(MatchState.QuestionCompleted, matchManager.CurrentState);
                    // Advance past 2s reveal window -> next question begins
                    AdvanceBoth(transport, matchManager, 2_000);
                }
            }

            Assert.AreEqual(8, presentedCount);
            Assert.AreEqual(8, revealedCount);
            Assert.AreEqual(MatchState.Results, matchManager.CurrentState);
            Assert.IsNotNull(finalSummary);
            Assert.AreEqual(MatchOutcome.Victory, finalSummary.Outcome);
            Assert.AreEqual(8 * 1080, finalSummary.LocalScore);
            Assert.AreEqual(8, finalSummary.LocalCorrectCount);
            Assert.AreEqual(0, finalSummary.OpponentScore);
            Assert.IsTrue(finalSummary.IsMockSession);
            Assert.IsTrue(matchManager.HasSubmittedFinalScore);
            Assert.AreEqual(8 * 1080, mockSkillz.LastSubmittedScore);
        }

        [Test]
        public void MatchManager_HandlesUnansweredTimeoutAsZeroPointsAndAdvancesAllEight()
        {
            var mockSkillz = new MockSkillzService();
            mockSkillz.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            mockSkillz.StartMockMatchmaking();
            SkillzMatchInfo matchInfo = mockSkillz.CompleteMockMatchmaking();

            var matchConfig = MatchConfig.CreateProposedDefaults();
            IReadOnlyList<QuestionRecord> questions = CreateValidEightQuestionDoc().questions;
            var opponent = new SimulatedOpponent(
                matchInfo.OpponentPlayerId,
                matchInfo.OpponentPlayerName,
                new SimulatedOpponentConfig { NoAnswerProbability = 1.0, DeterministicSeed = 5 });

            using var transport = new LocalSimulatedTransport(
                matchConfig,
                questions,
                new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName),
                opponent);

            using var matchManager = new MatchManager(mockSkillz, transport, matchConfig);
            matchManager.StartMatchSession(matchInfo);

            AdvanceBoth(transport, matchManager, 3_000); // Countdown done

            for (int qIdx = 0; qIdx < 8; qIdx++)
            {
                // Intentionally submit NO answer and let 10s window expire
                AdvanceBoth(transport, matchManager, 10_000);
                if (qIdx < 7)
                    AdvanceBoth(transport, matchManager, 2_000);
            }

            Assert.AreEqual(MatchState.Results, matchManager.CurrentState);
            Assert.AreEqual(0, matchManager.LocalScore);
            Assert.AreEqual(0, matchManager.LocalCorrectCount);
            Assert.AreEqual(MatchOutcome.Tie, matchManager.FinalOutcome);
            Assert.AreEqual(0, mockSkillz.LastSubmittedScore);
        }

        [Test]
        public void MatchManager_RejectsInvalidAnswerOutsideQuestionActiveAndInvalidOptionIndex()
        {
            var mockSkillz = new MockSkillzService();
            mockSkillz.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            mockSkillz.StartMockMatchmaking();
            SkillzMatchInfo matchInfo = mockSkillz.CompleteMockMatchmaking();

            var matchConfig = MatchConfig.CreateProposedDefaults();
            IReadOnlyList<QuestionRecord> questions = CreateValidEightQuestionDoc().questions;
            var opponent = new SimulatedOpponent(matchInfo.OpponentPlayerId, matchInfo.OpponentPlayerName);

            using var transport = new LocalSimulatedTransport(
                matchConfig,
                questions,
                new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName),
                opponent);

            using var matchManager = new MatchManager(mockSkillz, transport, matchConfig);
            matchManager.StartMatchSession(matchInfo);

            // During Countdown -> must reject
            Assert.IsFalse(matchManager.SubmitLocalAnswer(0));

            AdvanceBoth(transport, matchManager, 3_000);
            Assert.AreEqual(MatchState.QuestionActive, matchManager.CurrentState);

            // Out-of-bounds option indices -> must reject without locking
            Assert.IsFalse(matchManager.SubmitLocalAnswer(-1));
            Assert.IsFalse(matchManager.SubmitLocalAnswer(4));
            Assert.IsFalse(matchManager.HasLockedLocalAnswer);
            Assert.AreEqual(MatchState.QuestionActive, matchManager.CurrentState);
        }

        [Test]
        public void MatchManager_HandlesScoreSubmissionFailureUsingFallbackDisplay()
        {
            var mockSkillz = new MockSkillzService();
            mockSkillz.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            mockSkillz.StartMockMatchmaking();
            SkillzMatchInfo matchInfo = mockSkillz.CompleteMockMatchmaking();
            mockSkillz.SimulateScoreSubmissionFailure = true;

            var matchConfig = MatchConfig.CreateProposedDefaults();
            IReadOnlyList<QuestionRecord> questions = CreateValidEightQuestionDoc().questions;
            var opponent = new SimulatedOpponent(
                matchInfo.OpponentPlayerId,
                matchInfo.OpponentPlayerName,
                new SimulatedOpponentConfig { NoAnswerProbability = 1.0, DeterministicSeed = 3 });

            using var transport = new LocalSimulatedTransport(
                matchConfig,
                questions,
                new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName),
                opponent);

            using var matchManager = new MatchManager(mockSkillz, transport, matchConfig);
            matchManager.StartMatchSession(matchInfo);
            AdvanceBoth(transport, matchManager, 3_000);

            for (int qIdx = 0; qIdx < 8; qIdx++)
            {
                AdvanceBoth(transport, matchManager, 1_000);
                matchManager.SubmitLocalAnswer(questions[qIdx].correctAnswerIndex);
                AdvanceBoth(transport, matchManager, 9_000);
                if (qIdx < 7)
                    AdvanceBoth(transport, matchManager, 2_000);
            }

            Assert.AreEqual(MatchState.Results, matchManager.CurrentState);
            Assert.IsTrue(mockSkillz.FallbackResultsDisplayed);
            Assert.IsTrue(matchManager.FinalSummary.SubmissionResult.UsedFallbackDisplay);
            Assert.AreEqual(matchManager.LocalScore, mockSkillz.LastSubmittedScore);
        }

        [Test]
        public void MatchManager_AbortMatch_TransitionsToTerminatedAndAbortsMockSkillz()
        {
            var mockSkillz = new MockSkillzService();
            mockSkillz.Initialize(MockSkillzConfig.DefaultMockGameId, SkillzEnvironment.Sandbox);
            mockSkillz.StartMockMatchmaking();
            SkillzMatchInfo matchInfo = mockSkillz.CompleteMockMatchmaking();

            var matchConfig = MatchConfig.CreateProposedDefaults();
            IReadOnlyList<QuestionRecord> questions = CreateValidEightQuestionDoc().questions;
            var opponent = new SimulatedOpponent(matchInfo.OpponentPlayerId, matchInfo.OpponentPlayerName);

            using var transport = new LocalSimulatedTransport(
                matchConfig,
                questions,
                new PlayerSummary(matchInfo.LocalPlayerId, matchInfo.LocalPlayerName),
                opponent);

            using var matchManager = new MatchManager(mockSkillz, transport, matchConfig);
            matchManager.StartMatchSession(matchInfo);
            matchManager.AbortCurrentMatch("Simulated user exit");

            Assert.AreEqual(MatchState.Terminated, matchManager.CurrentState);
            Assert.AreEqual(MatchOutcome.Aborted, matchManager.FinalOutcome);
            Assert.IsTrue(mockSkillz.MatchAborted);
        }

        [Test]
        public void QuestionManager_LoadsAndValidatesPhase1SampleBankFile()
        {
            string jsonPath = Path.Combine(Application.dataPath, "_Game/Data/questions_sample_v1.json");
            QuestionBankDocument doc = JsonUtility.FromJson<QuestionBankDocument>(File.ReadAllText(jsonPath));

            var manager = new QuestionManager();
            Assert.IsTrue(manager.LoadAndValidate(doc));
            IReadOnlyList<QuestionRecord> selected = manager.SelectMatchQuestions(8, deterministicSeed: 101);
            Assert.AreEqual(8, selected.Count);
        }

        private static void AdvanceBoth(LocalSimulatedTransport transport, MatchManager manager, long deltaMs)
        {
            transport.AdvanceTime(deltaMs);
            manager.Tick(deltaMs, transport.CurrentServerTimeMs);
        }
    }
}
