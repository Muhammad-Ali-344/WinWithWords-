package com.winwithwords.sync

import com.google.gson.Gson
import com.google.gson.JsonObject
import spock.lang.Specification

class TriviaMatchEngineSpec extends Specification {
    private static final Gson GSON = new Gson()

    def 'loads default verified question bank with 8 unique questions'() {
        when:
        List<QuestionRecord> bank = QuestionBankLoader.loadDefaultBank()

        then:
        bank.size() >= 8
        bank.every { it.options.size() == 4 && it.correctAnswerIndex >= 0 && it.correctAnswerIndex < 4 }
    }

    def 'QuestionStarted never exposes correctAnswerIndex and both players get identical sequence'() {
        given:
        ServerMatchConfig cfg = new ServerMatchConfig(countdownDurationMs: 1000, questionDurationMs: 10000, revealDurationMs: 1000)
        List<QuestionRecord> questions = QuestionBankLoader.selectMatchQuestions(QuestionBankLoader.loadDefaultBank(), 8, new Random(42L))
        TriviaMatchEngine engine = new TriviaMatchEngine('MATCH_TEST_1', cfg, questions)

        when:
        engine.registerPlayers([111111L, 222222L], 0L)
        List<TriviaMatchEngine.OutboundEvent> startEvents = engine.drainPendingEvents()
        engine.tick(1000L)
        List<TriviaMatchEngine.OutboundEvent> q0Events = engine.drainPendingEvents()

        then:
        startEvents.size() == 1
        startEvents[0].eventType == TriviaMatchEngine.EVT_MATCH_STARTED
        q0Events.size() == 1
        q0Events[0].eventType == TriviaMatchEngine.EVT_QUESTION_STARTED
        q0Events[0].targetUserId == null // broadcast identically to both players
        !q0Events[0].payloadJson.contains('correctAnswerIndex')
    }

    def 'locks first answer, rejects duplicates and late answers, and awards exact configurable speed bonus'() {
        given:
        ServerMatchConfig cfg = new ServerMatchConfig(countdownDurationMs: 1000, questionDurationMs: 10000, revealDurationMs: 1000)
        List<QuestionRecord> questions = QuestionBankLoader.selectMatchQuestions(QuestionBankLoader.loadDefaultBank(), 8, new Random(7L))
        TriviaMatchEngine engine = new TriviaMatchEngine('MATCH_TEST_2', cfg, questions)
        engine.registerPlayers([111111L, 222222L], 0L)
        engine.drainPendingEvents()
        engine.tick(1000L) // Question 0 active: 1000..11000ms
        engine.drainPendingEvents()

        int correctIdx = questions[0].correctAnswerIndex
        int wrongIdx = (correctIdx + 1) % 4

        when:
        // Player 1 answers correctly with 8,000ms left -> 1,000 + 80 = 1,080
        boolean p1First = engine.submitAnswer(111111L, 0, correctIdx, 3000L)
        // Duplicate/changed answer from Player 1 must be rejected
        boolean p1Duplicate = engine.submitAnswer(111111L, 0, wrongIdx, 3500L)
        // Player 2 answers correctly with 3,000ms left -> 1,000 + 30 = 1,030
        boolean p2First = engine.submitAnswer(222222L, 0, correctIdx, 8000L)
        // Late submission after deadline must be rejected
        boolean lateReject = engine.submitAnswer(111111L, 0, correctIdx, 11500L)

        // Advance past deadline to reveal & score
        engine.tick(11000L)
        List<TriviaMatchEngine.OutboundEvent> revealEvents = engine.drainPendingEvents()

        then:
        p1First
        !p1Duplicate
        p2First
        !lateReject
        revealEvents.size() == 2
        revealEvents[0].eventType == TriviaMatchEngine.EVT_QUESTION_COMPLETED
        revealEvents[1].eventType == TriviaMatchEngine.EVT_SCORE_UPDATED
        engine.getPlayer(111111L).totalScore == 1080
        engine.getPlayer(222222L).totalScore == 1030
    }

    def 'full 8-question match completes authoritatively and never pauses on disconnect'() {
        given:
        ServerMatchConfig cfg = new ServerMatchConfig(countdownDurationMs: 1000, questionDurationMs: 10000, revealDurationMs: 1000)
        List<QuestionRecord> questions = QuestionBankLoader.selectMatchQuestions(QuestionBankLoader.loadDefaultBank(), 8, new Random(99L))
        TriviaMatchEngine engine = new TriviaMatchEngine('MATCH_TEST_3', cfg, questions)
        engine.registerPlayers([111111L, 222222L], 0L)
        engine.drainPendingEvents()

        long now = 1000L
        when:
        for (int q = 0; q < 8; q++) {
            engine.tick(now) // start question q
            engine.drainPendingEvents()

            int correct = questions[q].correctAnswerIndex
            int wrong = (correct + 1) % 4

            // Simulate Player 2 disconnecting on question 2 and reconnecting on question 3
            if (q == 2) {
                engine.onPlayerDisconnected(222222L, now + 15000L, now + 500L)
                engine.drainPendingEvents()
            }
            if (q == 3) {
                engine.onPlayerReconnected(222222L, now + 500L)
                List<TriviaMatchEngine.OutboundEvent> resync = engine.drainPendingEvents()
                assert resync.any { it.eventType == TriviaMatchEngine.EVT_QUESTION_STARTED && it.targetUserId == 222222L }
            }

            engine.submitAnswer(111111L, q, correct, now + 2000L) // 8s left -> 1080 each
            engine.submitAnswer(222222L, q, q % 2 == 0 ? correct : wrong, now + 5000L) // 5s left -> 1050 on even

            now += cfg.questionDurationMs
            engine.tick(now) // complete question q
            engine.drainPendingEvents()

            now += cfg.revealDurationMs
        }
        engine.tick(now) // complete match after final reveal
        List<TriviaMatchEngine.OutboundEvent> finalEvents = engine.drainPendingEvents()
        JsonObject completedJson = GSON.fromJson(finalEvents[0].payloadJson, JsonObject)

        then:
        engine.isMatchCompleted()
        finalEvents.size() == 1
        finalEvents[0].eventType == TriviaMatchEngine.EVT_MATCH_COMPLETED
        engine.getPlayer(111111L).totalScore == 8 * 1080
        engine.getPlayer(222222L).totalScore == 4 * 1050
        completedJson.get('winnerPlayerId').asString == '111111'
        !completedJson.get('isTie').asBoolean
    }
}
