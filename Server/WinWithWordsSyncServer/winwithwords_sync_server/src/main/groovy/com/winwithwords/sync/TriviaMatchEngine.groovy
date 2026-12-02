package com.winwithwords.sync

import com.google.gson.Gson
import groovy.transform.CompileStatic

/**
 * Pure, deterministic, server-authoritative 1v1 Win With Words match state machine.
 * Decoupled from Netty sockets so it can be thoroughly unit-tested with Spock AND driven
 * directly by WinWithWordsGame (Skillz Sync Server SDK 1.4.4).
 *
 * Security invariants enforced:
 * - correctAnswerIndex is NEVER serialized in QuestionStarted.
 * - Client scores are NEVER accepted; all points are computed server-side from monotonic clock.
 * - First valid answer locks immediately; duplicate, changed, wrong-index, or late answers are rejected.
 * - Match timer NEVER pauses on app minimize/disconnect (Spec Sections 05, 06, 10).
 */
@CompileStatic
class TriviaMatchEngine {
    // Numeric eventType codes matching WinWithWords.Core.MatchEventType
    public static final short EVT_PLAYER_CONNECTED = 0
    public static final short EVT_PLAYER_READY = 1
    public static final short EVT_MATCH_STARTED = 2
    public static final short EVT_QUESTION_STARTED = 3
    public static final short EVT_ANSWER_SUBMITTED = 4
    public static final short EVT_QUESTION_COMPLETED = 5
    public static final short EVT_SCORE_UPDATED = 6
    public static final short EVT_PLAYER_DISCONNECTED = 7
    public static final short EVT_PLAYER_RECONNECTED = 8
    public static final short EVT_MATCH_COMPLETED = 9
    public static final short EVT_MATCH_TERMINATED = 10

    enum Phase {
        WAITING_FOR_PLAYERS,
        COUNTDOWN,
        QUESTION_ACTIVE,
        QUESTION_COMPLETED,
        MATCH_COMPLETED,
        TERMINATED
    }

    @CompileStatic
    static class OutboundEvent {
        final long sequence
        final short eventType
        final int questionIndex
        final long serverTimeMs
        final String payloadJson
        final Long targetUserId // null = broadcast to both players

        OutboundEvent(long sequence, short eventType, int questionIndex, long serverTimeMs, String payloadJson, Long targetUserId = null) {
            this.sequence = sequence
            this.eventType = eventType
            this.questionIndex = questionIndex
            this.serverTimeMs = serverTimeMs
            this.payloadJson = payloadJson
            this.targetUserId = targetUserId
        }
    }

    @CompileStatic
    static class PlayerState {
        final long userId
        final String displayName
        int totalScore = 0
        int correctCount = 0
        boolean connected = true
        boolean ready = false
        Integer lockedOptionIndex = null
        int lockedRemainingMs = 0

        PlayerState(long userId, String displayName) {
            this.userId = userId
            this.displayName = displayName
        }

        void clearQuestionLock() {
            lockedOptionIndex = null
            lockedRemainingMs = 0
        }
    }

    private static final Gson GSON = new Gson()

    private final String matchId
    private final ServerMatchConfig config
    private final ScoreCalculator scoreCalculator
    private final List<QuestionRecord> matchQuestions
    private final Map<Long, PlayerState> playersById = new LinkedHashMap<>()
    private final List<OutboundEvent> pendingEvents = new ArrayList<>()

    private Phase phase = Phase.WAITING_FOR_PLAYERS
    private long sequence = 0L
    private int currentQuestionIndex = -1
    private long phaseStartTimeMs = 0L
    private long phaseDeadlineTimeMs = 0L
    private boolean matchCompleted = false

    TriviaMatchEngine(String matchId, ServerMatchConfig config, List<QuestionRecord> matchQuestions) {
        if (matchId == null || matchId.trim().isEmpty()) {
            throw new IllegalArgumentException('matchId is required.')
        }
        if (config == null) {
            throw new IllegalArgumentException('config is required.')
        }
        if (matchQuestions == null || matchQuestions.size() < config.questionsPerMatch) {
            throw new IllegalArgumentException("Expected at least ${config.questionsPerMatch} questions.")
        }
        this.matchId = matchId
        this.config = config
        this.scoreCalculator = new ScoreCalculator(config)
        this.matchQuestions = new ArrayList<>(matchQuestions.subList(0, config.questionsPerMatch))
    }

    Phase getPhase() { return phase }
    int getCurrentQuestionIndex() { return currentQuestionIndex }
    boolean isMatchCompleted() { return matchCompleted }
    ServerMatchConfig getConfig() { return config }
    List<QuestionRecord> getMatchQuestions() { return Collections.unmodifiableList(matchQuestions) }

    PlayerState getPlayer(long userId) { return playersById.get(userId) }
    Collection<PlayerState> getPlayers() { return Collections.unmodifiableCollection(playersById.values()) }

    void registerPlayers(List<Long> userIds, long nowServerTimeMs) {
        if (userIds == null || userIds.size() != 2) {
            throw new IllegalArgumentException('Win With Words requires exactly 2 players.')
        }
        playersById.clear()
        for (int i = 0; i < userIds.size(); i++) {
            long uid = userIds.get(i).longValue()
            playersById.put(uid, new PlayerState(uid, "Player ${uid}"))
        }
        beginCountdown(nowServerTimeMs)
    }

    void markPlayerReady(long userId) {
        PlayerState p = playersById.get(userId)
        if (p != null) {
            p.ready = true
        }
    }

    /**
     * Authoritative answer submission validator.
     * Returns true ONLY if accepted and locked; rejects duplicates, late submissions,
     * wrong question index, invalid option index, or non-active phase.
     */
    boolean submitAnswer(long userId, int questionIndex, int optionIndex, long nowServerTimeMs) {
        if (phase != Phase.QUESTION_ACTIVE) {
            return false
        }
        if (questionIndex != currentQuestionIndex) {
            return false
        }
        if (optionIndex < 0 || optionIndex >= config.optionsPerQuestion) {
            return false
        }
        if (nowServerTimeMs > phaseDeadlineTimeMs) {
            return false
        }

        PlayerState player = playersById.get(userId)
        if (player == null || player.lockedOptionIndex != null) {
            return false
        }

        player.lockedOptionIndex = Integer.valueOf(optionIndex)
        player.lockedRemainingMs = scoreCalculator.calculateAuthoritativeRemainingMs(phaseDeadlineTimeMs, nowServerTimeMs)

        if (config.allowEarlyQuestionTransition && allPlayersLocked()) {
            completeCurrentQuestion(nowServerTimeMs)
        }
        return true
    }

    /**
     * Advances authoritative timers. Must be called every server tick with monotonic server time.
     * Never pauses even if a player disconnects or backgrounds the app.
     */
    void tick(long nowServerTimeMs) {
        if (phase == Phase.WAITING_FOR_PLAYERS || phase == Phase.MATCH_COMPLETED || phase == Phase.TERMINATED) {
            return
        }

        if (nowServerTimeMs < phaseDeadlineTimeMs) {
            return
        }

        if (phase == Phase.COUNTDOWN) {
            startQuestion(0, nowServerTimeMs)
        } else if (phase == Phase.QUESTION_ACTIVE) {
            completeCurrentQuestion(nowServerTimeMs)
        } else if (phase == Phase.QUESTION_COMPLETED) {
            int nextIndex = currentQuestionIndex + 1
            if (nextIndex >= config.questionsPerMatch) {
                completeMatch(nowServerTimeMs)
            } else {
                startQuestion(nextIndex, nowServerTimeMs)
            }
        }
    }

    void onPlayerDisconnected(long userId, long graceDeadlineMs, long nowServerTimeMs) {
        PlayerState p = playersById.get(userId)
        if (p == null) return
        p.connected = false

        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('disconnectedPlayerId', String.valueOf(userId))
        payload.put('graceDeadlineServerTimeMs', graceDeadlineMs)
        enqueue(EVT_PLAYER_DISCONNECTED, currentQuestionIndex, nowServerTimeMs, GSON.toJson(payload), null)
    }

    /**
     * Restores a reconnecting player with authoritative scores and active question window
     * (without exposing correctAnswerIndex if the question is still active).
     */
    void onPlayerReconnected(long userId, long nowServerTimeMs) {
        PlayerState p = playersById.get(userId)
        if (p == null) return
        p.connected = true

        Map<String, Object> reconPayload = new LinkedHashMap<>()
        reconPayload.put('reconnectedPlayerId', String.valueOf(userId))
        reconPayload.put('resyncedState', phaseToClientStateCode(phase))
        reconPayload.put('currentQuestionIndex', currentQuestionIndex)
        enqueue(EVT_PLAYER_RECONNECTED, currentQuestionIndex, nowServerTimeMs, GSON.toJson(reconPayload), null)

        // Send targeted score + active question snapshot to the reconnected player
        enqueue(EVT_SCORE_UPDATED, currentQuestionIndex, nowServerTimeMs, buildScoreUpdatedJson(), Long.valueOf(userId))

        if (phase == Phase.QUESTION_ACTIVE && currentQuestionIndex >= 0 && currentQuestionIndex < matchQuestions.size()) {
            QuestionRecord q = matchQuestions.get(currentQuestionIndex)
            enqueue(EVT_QUESTION_STARTED, currentQuestionIndex, nowServerTimeMs, buildQuestionStartedJson(currentQuestionIndex, q, phaseStartTimeMs, phaseDeadlineTimeMs), Long.valueOf(userId))
        }
    }

    void terminateMatch(String reason, boolean shouldAbortSkillzMatch, long nowServerTimeMs) {
        if (phase == Phase.MATCH_COMPLETED || phase == Phase.TERMINATED) {
            return
        }
        phase = Phase.TERMINATED
        matchCompleted = true

        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('reason', reason ?: 'Match terminated by server.')
        payload.put('shouldAbortSkillzMatch', shouldAbortSkillzMatch)
        enqueue(EVT_MATCH_TERMINATED, currentQuestionIndex, nowServerTimeMs, GSON.toJson(payload), null)
    }

    List<OutboundEvent> drainPendingEvents() {
        if (pendingEvents.isEmpty()) {
            return Collections.emptyList()
        }
        List<OutboundEvent> copy = new ArrayList<>(pendingEvents)
        pendingEvents.clear()
        return copy
    }

    private void beginCountdown(long nowServerTimeMs) {
        phase = Phase.COUNTDOWN
        phaseStartTimeMs = nowServerTimeMs
        phaseDeadlineTimeMs = nowServerTimeMs + config.countdownDurationMs

        List<Map<String, Object>> playerList = new ArrayList<>()
        for (PlayerState ps : playersById.values()) {
            Map<String, Object> entry = new LinkedHashMap<>()
            entry.put('playerId', String.valueOf(ps.userId))
            entry.put('displayName', ps.displayName)
            entry.put('avatarUrl', '')
            playerList.add(entry)
        }

        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('totalQuestions', config.questionsPerMatch)
        payload.put('questionDurationMs', config.questionDurationMs)
        payload.put('countdownDurationMs', config.countdownDurationMs)
        payload.put('players', playerList)

        enqueue(EVT_MATCH_STARTED, -1, nowServerTimeMs, GSON.toJson(payload), null)
    }

    private void startQuestion(int index, long nowServerTimeMs) {
        currentQuestionIndex = index
        phase = Phase.QUESTION_ACTIVE
        phaseStartTimeMs = nowServerTimeMs
        phaseDeadlineTimeMs = nowServerTimeMs + config.questionDurationMs

        for (PlayerState ps : playersById.values()) {
            ps.clearQuestionLock()
        }

        QuestionRecord q = matchQuestions.get(index)
        String json = buildQuestionStartedJson(index, q, phaseStartTimeMs, phaseDeadlineTimeMs)
        enqueue(EVT_QUESTION_STARTED, index, nowServerTimeMs, json, null)
    }

    private void completeCurrentQuestion(long nowServerTimeMs) {
        QuestionRecord q = matchQuestions.get(currentQuestionIndex)
        phase = Phase.QUESTION_COMPLETED
        phaseStartTimeMs = nowServerTimeMs
        phaseDeadlineTimeMs = nowServerTimeMs + config.revealDurationMs

        List<Map<String, Object>> results = new ArrayList<>()
        for (PlayerState ps : playersById.values()) {
            boolean answered = ps.lockedOptionIndex != null
            boolean isCorrect = answered && ps.lockedOptionIndex.intValue() == q.correctAnswerIndex
            int points = scoreCalculator.calculateQuestionScore(isCorrect, !answered, ps.lockedRemainingMs)
            ps.totalScore += points
            if (isCorrect) {
                ps.correctCount += 1
            }

            Map<String, Object> r = new LinkedHashMap<>()
            r.put('playerId', String.valueOf(ps.userId))
            r.put('hasSelectedOption', answered)
            r.put('selectedOptionIndex', answered ? ps.lockedOptionIndex.intValue() : -1)
            r.put('isCorrect', isCorrect)
            r.put('pointsAwarded', points)
            r.put('remainingTimeMs', answered ? ps.lockedRemainingMs : 0)
            results.add(r)
        }

        Map<String, Object> completedPayload = new LinkedHashMap<>()
        completedPayload.put('questionIndex', currentQuestionIndex)
        completedPayload.put('correctAnswerIndex', q.correctAnswerIndex)
        completedPayload.put('playerResults', results)
        enqueue(EVT_QUESTION_COMPLETED, currentQuestionIndex, nowServerTimeMs, GSON.toJson(completedPayload), null)

        enqueue(EVT_SCORE_UPDATED, currentQuestionIndex, nowServerTimeMs, buildScoreUpdatedJson(), null)
    }

    private void completeMatch(long nowServerTimeMs) {
        phase = Phase.MATCH_COMPLETED
        matchCompleted = true

        List<PlayerState> list = new ArrayList<>(playersById.values())
        PlayerState p0 = list.get(0)
        PlayerState p1 = list.get(1)

        boolean isTie = p0.totalScore == p1.totalScore
        String winnerId = ''
        if (!isTie) {
            winnerId = p0.totalScore > p1.totalScore ? String.valueOf(p0.userId) : String.valueOf(p1.userId)
        }

        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('finalScores', buildScoreEntriesList())
        payload.put('winnerPlayerId', winnerId)
        payload.put('isTie', isTie)

        enqueue(EVT_MATCH_COMPLETED, currentQuestionIndex, nowServerTimeMs, GSON.toJson(payload), null)
    }

    private boolean allPlayersLocked() {
        for (PlayerState ps : playersById.values()) {
            if (ps.lockedOptionIndex == null) {
                return false
            }
        }
        return true
    }

    private String buildQuestionStartedJson(int index, QuestionRecord q, long startMs, long deadlineMs) {
        // SECURITY: correctAnswerIndex is intentionally NEVER included here.
        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('questionIndex', index)
        payload.put('questionId', q.id)
        payload.put('category', q.category ?: '')
        payload.put('difficulty', q.difficulty ?: '')
        payload.put('questionText', q.effectiveQuestionText)
        payload.put('options', q.options)
        payload.put('startServerTimeMs', startMs)
        payload.put('deadlineServerTimeMs', deadlineMs)
        return GSON.toJson(payload)
    }

    private String buildScoreUpdatedJson() {
        Map<String, Object> payload = new LinkedHashMap<>()
        payload.put('scores', buildScoreEntriesList())
        return GSON.toJson(payload)
    }

    private List<Map<String, Object>> buildScoreEntriesList() {
        List<Map<String, Object>> list = new ArrayList<>()
        for (PlayerState ps : playersById.values()) {
            Map<String, Object> entry = new LinkedHashMap<>()
            entry.put('playerId', String.valueOf(ps.userId))
            entry.put('totalScore', ps.totalScore)
            entry.put('correctCount', ps.correctCount)
            list.add(entry)
        }
        return list
    }

    private void enqueue(short eventType, int questionIndex, long serverTimeMs, String payloadJson, Long targetUserId) {
        sequence += 1L
        pendingEvents.add(new OutboundEvent(sequence, eventType, questionIndex, serverTimeMs, payloadJson, targetUserId))
    }

    private static int phaseToClientStateCode(Phase p) {
        switch (p) {
            case Phase.WAITING_FOR_PLAYERS: return 0
            case Phase.COUNTDOWN: return 2
            case Phase.QUESTION_ACTIVE: return 3
            case Phase.QUESTION_COMPLETED: return 5
            case Phase.MATCH_COMPLETED: return 6
            case Phase.TERMINATED: return 9
            default: return 0
        }
    }
}
