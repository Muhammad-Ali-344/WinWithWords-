using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using WinWithWords.Core;
using WinWithWords.Multiplayer;
using WinWithWords.Questions;
using WinWithWords.Skillz;
using WinWithWords.Skillz.Mock;

namespace WinWithWords.Tests.EditMode
{
    public sealed class LocalMatchAuthorityAndSkillzTests
    {
        private static QuestionRecord[] LoadSampleQuestions()
        {
            string jsonPath = Path.Combine(Application.dataPath, "_Game/Data/questions_sample_v1.json");
            return JsonUtility.FromJson<QuestionBankDocument>(File.ReadAllText(jsonPath)).questions;
        }

        [Test]
        public void TwoPlayerSynchronizedMatch_CompletesEightQuestionsWithValidatedScores()
        {
            const string matchId = "sandbox-match-001";
            var config = MatchConfig.CreateProposedDefaults();
            QuestionRecord[] questions = LoadSampleQuestions();

            var players = new[]
            {
                new PlayerSummary("P1", "PilotOne"),
                new PlayerSummary("P2", "PilotTwo")
            };

            var authority = new LocalMatchAuthority(matchId, config, players, questions);
            var broadcasted = new List<MatchEventEnvelope>();
            authority.BroadcastEvent += env => broadcasted.Add(env);

            long seqP1 = 0;
            long seqP2 = 0;
            long now = 1000;

            Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerConnected, matchId, "P1", -1, ++seqP1, now), now));
            Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerConnected, matchId, "P2", -1, ++seqP2, now), now));

            Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerReady, matchId, "P1", -1, ++seqP1, now), now));
            Assert.AreEqual(MatchState.WaitingForPlayers, authority.StateMachine.CurrentState);

            Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                new MatchEventEnvelope(MatchEventType.PlayerReady, matchId, "P2", -1, ++seqP2, now), now));
            Assert.AreEqual(MatchState.Countdown, authority.StateMachine.CurrentState);

            // Play all 8 synchronized questions
            for (int qIdx = 0; qIdx < 8; qIdx++)
            {
                now += 3000;
                authority.StartNextQuestion(now);
                Assert.AreEqual(MatchState.QuestionActive, authority.StateMachine.CurrentState);

                int correctIdx = questions[qIdx].correctAnswerIndex;
                int wrongIdx = (correctIdx + 1) % 4;

                // P1 answers correctly with 8 seconds remaining -> 1,080 per question
                long p1Time = now + 2000;
                Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                    new MatchEventEnvelope(
                        MatchEventType.AnswerSubmitted,
                        matchId,
                        "P1",
                        qIdx,
                        ++seqP1,
                        p1Time,
                        new AnswerSubmittedPayload(qIdx, correctIdx)),
                    p1Time));

                // P1 attempts to change answer immediately -> rejected as already locked
                Assert.AreEqual(EventValidationStatus.RejectedAlreadyLocked, authority.HandleClientEvent(
                    new MatchEventEnvelope(
                        MatchEventType.AnswerSubmitted,
                        matchId,
                        "P1",
                        qIdx,
                        ++seqP1,
                        p1Time + 50,
                        new AnswerSubmittedPayload(qIdx, wrongIdx)),
                    p1Time + 50));

                // P2 answers correctly only on even questions with 3 seconds left -> 4 * 1,030 = 4,120
                long p2Time = now + 7000;
                int p2Choice = (qIdx % 2 == 0) ? correctIdx : wrongIdx;
                Assert.AreEqual(EventValidationStatus.Accepted, authority.HandleClientEvent(
                    new MatchEventEnvelope(
                        MatchEventType.AnswerSubmitted,
                        matchId,
                        "P2",
                        qIdx,
                        ++seqP2,
                        p2Time,
                        new AnswerSubmittedPayload(qIdx, p2Choice)),
                    p2Time));

                // End of 10-second synchronized window
                now += config.QuestionDurationMs;
                authority.CompleteCurrentQuestion(now);
            }

            Assert.AreEqual(MatchState.MatchCompleted, authority.StateMachine.CurrentState);

            MatchEventEnvelope lastEvent = broadcasted[broadcasted.Count - 1];
            Assert.AreEqual(MatchEventType.MatchCompleted, lastEvent.EventType);
            var completed = (MatchCompletedPayload)lastEvent.Payload;

            Assert.IsFalse(completed.IsTie);
            Assert.AreEqual("P1", completed.WinnerPlayerId);
            Assert.AreEqual(8 * 1080, completed.FinalScores[0].TotalScore);
            Assert.AreEqual(8, completed.FinalScores[0].CorrectCount);
            Assert.AreEqual(4 * 1030, completed.FinalScores[1].TotalScore);
            Assert.AreEqual(4, completed.FinalScores[1].CorrectCount);
        }

        [Test]
        public void EventSequencer_RejectsDuplicateStaleAndSpoofedEvents()
        {
            var sequencer = new EventSequencer("match-A", new[] { "P1", "P2" });

            Assert.AreEqual(EventValidationStatus.Accepted, sequencer.ValidateInbound(
                new MatchEventEnvelope(MatchEventType.PlayerReady, "match-A", "P1", -1, 1, 100)));

            // Duplicate sequence number
            Assert.AreEqual(EventValidationStatus.RejectedDuplicateOrStaleSequence, sequencer.ValidateInbound(
                new MatchEventEnvelope(MatchEventType.PlayerReady, "match-A", "P1", -1, 1, 101)));

            // Wrong match ID
            Assert.AreEqual(EventValidationStatus.RejectedInvalidMatchId, sequencer.ValidateInbound(
                new MatchEventEnvelope(MatchEventType.PlayerReady, "match-OTHER", "P1", -1, 2, 102)));

            // Unauthorized player ID
            Assert.AreEqual(EventValidationStatus.RejectedInvalidPlayerId, sequencer.ValidateInbound(
                new MatchEventEnvelope(MatchEventType.PlayerReady, "match-A", "HACKER", -1, 1, 103)));
        }

        [Test]
        public void MockSkillzService_GuardsDuplicateInitAndSupportsFailureFallback()
        {
            var skillz = new MockSkillzService();
            skillz.Initialize("12345", SkillzEnvironment.Sandbox);
            skillz.Initialize("12345", SkillzEnvironment.Sandbox); // Duplicate ignored

            Assert.IsTrue(skillz.IsInitialized);
            Assert.AreEqual(1, skillz.InitializeCallCount);

            skillz.SimulateMatchLaunch(new SkillzMatchInfo(
                "m1", "P1", "You", "P2", "Opponent", true, "wss://sandbox", "tok", SkillzEnvironment.Sandbox));

            // Simulate network failure on SubmitScore -> must invoke DisplayTournamentResultsWithScore fallback
            skillz.SimulateScoreSubmissionFailure = true;
            bool failedCalled = false;
            skillz.SubmitScore(7490, () => Assert.Fail("Expected failure"), err =>
            {
                failedCalled = true;
                skillz.DisplayTournamentResultsWithScore(7490);
            });

            Assert.IsTrue(failedCalled);
            Assert.IsTrue(skillz.FallbackResultsDisplayed);
            Assert.AreEqual(7490, skillz.LastSubmittedScore);
        }
    }
}
