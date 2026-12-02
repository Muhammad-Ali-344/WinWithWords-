package com.winwithwords.sync

import com.skillz.server.Game
import groovy.transform.CompileStatic
import groovy.util.logging.Slf4j

/**
 * Authoritative Win With Words 1v1 Trivia Game running on Skillz Sync Server SDK 1.4.4.
 *
 * Key guarantees:
 * - Both players receive identical 8 questions and option ordering.
 * - correctAnswerIndex is never disclosed before the question window ends.
 * - Authoritative monotonic clock (System.nanoTime) prevents device clock tampering.
 * - Match timer NEVER pauses on app minimize or disconnect (Spec Sec 05, 06, 10).
 * - Flushes at most 1 FlatBuffers packet per 100ms tick per player to prevent raw TCP frame coalescing.
 */
@Slf4j
@CompileStatic
class WinWithWordsGame extends Game<TriviaPlayer> {
    // Required Skillz Sync Server SDK Configuration Vars
    public static final int TICK_RATE = 100
    public static final String VERSION = "1.0"
    public static final int VERSION_NUMBER = 1

    // Optional Skillz Sync Server SDK Configuration Vars (Configurable pending Section 28 sign-off)
    public static final int WARNING_SECONDS = 4
    public static final int DISCONNECT_SECONDS = 15
    public static final int MAX_RECONNECTS = -1
    public static final int MAX_ALLOWED_APP_PAUSES = -1
    public static final int MAX_ALLOWED_APP_CONNECTION_WARNINGS = -1
    public static final int MIN_TIME_IN_SECONDS_FOR_NEW_PAUSE = 1
    public static final boolean USE_CUMULATIVE_PAUSE_DISCONNECT_TIMER = true
    public static final boolean ABORT_ON_DISCONNECT = false
    public static final int FORFEIT_SCORE_VALUE = 0
    public static final boolean IS_EPHEMERAL = true

    private static volatile List<QuestionRecord> cachedQuestionBank

    private TriviaMatchEngine engine
    private long monotonicStartNanos = 0L
    private int completionDrainTicksRemaining = -1

    TriviaMatchEngine getEngine() { return engine }

    long currentServerTimeMs() {
        if (monotonicStartNanos == 0L) {
            monotonicStartNanos = System.nanoTime()
            return 0L
        }
        return (long) ((System.nanoTime() - monotonicStartNanos).intdiv(1_000_000L))
    }

    @Override
    def start() {
        monotonicStartNanos = System.nanoTime()
        ServerMatchConfig config = ServerMatchConfig.fromEnvironmentAndParams(this.gameParams)
        List<QuestionRecord> bank = getOrLoadBank()
        List<QuestionRecord> matchQuestions = QuestionBankLoader.selectMatchQuestions(bank, config.questionsPerMatch, this.random)

        String resolvedMatchId = (this.matchId != null && !this.matchId.trim().isEmpty()) ? this.matchId : 'LOCAL_MATCH'
        engine = new TriviaMatchEngine(resolvedMatchId, config, matchQuestions)

        List<Long> userIds = new ArrayList<>()
        for (TriviaPlayer p : this.players) {
            userIds.add(Long.valueOf(p.userId))
        }

        engine.registerPlayers(userIds, currentServerTimeMs())
        dispatchEngineEvents()

        log.info("[WinWithWordsSync] Match started: matchId={}, players={}, questions={}, questionDurationMs={}",
                resolvedMatchId, userIds, config.questionsPerMatch, config.questionDurationMs)
    }

    @Override
    def process() {
        if (engine == null) {
            return
        }

        long nowMs = currentServerTimeMs()
        engine.tick(nowMs)
        syncAuthoritativeScoresToSkillzPlayers()
        dispatchEngineEvents()

        if (engine.isMatchCompleted()) {
            if (completionDrainTicksRemaining < 0) {
                // Allow pending MatchCompleted event(s) to flush cleanly before Skillz sends MatchOver.
                completionDrainTicksRemaining = 4
            } else if (completionDrainTicksRemaining == 0) {
                if (!this.isCompleted()) {
                    log.info("[WinWithWordsSync] Completing matchId={} with authoritative scores: {}",
                            this.matchId, this.players.collect { "${it.userId}=${it.score}" })
                    this.setCompleted()
                }
            } else {
                completionDrainTicksRemaining--
            }
        }
    }

    @Override
    def broadcast() {
        for (TriviaPlayer p : this.players) {
            p.flushOneOutbound()
        }
    }

    boolean handleClientAnswer(TriviaPlayer player, int questionIndex, int optionIndex) {
        if (engine == null || player == null) {
            return false
        }
        boolean accepted = engine.submitAnswer(player.userId, questionIndex, optionIndex, currentServerTimeMs())
        syncAuthoritativeScoresToSkillzPlayers()
        dispatchEngineEvents()
        return accepted
    }

    void handleClientReady(TriviaPlayer player) {
        if (engine == null || player == null) {
            return
        }
        engine.markPlayerReady(player.userId)
    }

    void handlePlayerDisconnected(TriviaPlayer player) {
        if (engine == null || player == null) {
            return
        }
        long nowMs = currentServerTimeMs()
        long graceDeadlineMs = nowMs + (DISCONNECT_SECONDS * 1_000L)
        engine.onPlayerDisconnected(player.userId, graceDeadlineMs, nowMs)
        dispatchEngineEvents()
    }

    void handlePlayerReconnected(TriviaPlayer player) {
        if (engine == null || player == null) {
            return
        }
        engine.onPlayerReconnected(player.userId, currentServerTimeMs())
        dispatchEngineEvents()
    }

    private void syncAuthoritativeScoresToSkillzPlayers() {
        for (TriviaPlayer p : this.players) {
            TriviaMatchEngine.PlayerState ps = engine.getPlayer(p.userId)
            if (ps != null) {
                p.score = ps.totalScore
            }
        }
    }

    private void dispatchEngineEvents() {
        List<TriviaMatchEngine.OutboundEvent> events = engine.drainPendingEvents()
        if (events.isEmpty()) {
            return
        }
        for (TriviaMatchEngine.OutboundEvent evt : events) {
            for (TriviaPlayer p : this.players) {
                if (evt.targetUserId == null || evt.targetUserId.longValue() == p.userId) {
                    p.enqueueOutbound(evt)
                }
            }
        }
    }

    private static List<QuestionRecord> getOrLoadBank() {
        if (cachedQuestionBank == null) {
            synchronized (WinWithWordsGame) {
                if (cachedQuestionBank == null) {
                    cachedQuestionBank = QuestionBankLoader.loadDefaultBank()
                }
            }
        }
        return cachedQuestionBank
    }
}
