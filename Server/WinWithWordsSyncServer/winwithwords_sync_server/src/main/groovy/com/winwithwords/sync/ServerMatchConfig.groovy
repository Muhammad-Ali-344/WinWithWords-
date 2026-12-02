package com.winwithwords.sync

import groovy.transform.CompileStatic

/**
 * Configurable match settings for Win With Words Sync Server.
 * Defaults reflect the proposed Section 28 specification values and may be overridden via
 * Skillz gameParams or environment variables prior to client sign-off.
 */
@CompileStatic
class ServerMatchConfig {
    int questionsPerMatch = 8
    int optionsPerQuestion = 4
    int countdownDurationMs = 3_000
    int questionDurationMs = 10_000
    int revealDurationMs = 2_000
    int baseCorrectPoints = 1_000
    int maxSpeedBonusPoints = 100
    boolean allowEarlyQuestionTransition = false
    String roundingPolicy = 'Floor' // Floor | RoundNearest | Ceiling

    static ServerMatchConfig fromEnvironmentAndParams(Map<String, Float> gameParams = null) {
        ServerMatchConfig cfg = new ServerMatchConfig()

        cfg.questionsPerMatch = clamp(readInt(gameParams, 'questionsPerMatch', 'WWW_QUESTIONS_PER_MATCH', cfg.questionsPerMatch), 1, 50)
        cfg.countdownDurationMs = clamp(readInt(gameParams, 'countdownDurationMs', 'WWW_COUNTDOWN_MS', cfg.countdownDurationMs), 500, 15_000)
        cfg.questionDurationMs = clamp(readInt(gameParams, 'questionDurationMs', 'WWW_QUESTION_DURATION_MS', cfg.questionDurationMs), 1_000, 60_000)
        cfg.revealDurationMs = clamp(readInt(gameParams, 'revealDurationMs', 'WWW_REVEAL_MS', cfg.revealDurationMs), 250, 10_000)
        cfg.baseCorrectPoints = clamp(readInt(gameParams, 'baseCorrectPoints', 'WWW_BASE_POINTS', cfg.baseCorrectPoints), 1, 100_000)
        cfg.maxSpeedBonusPoints = clamp(readInt(gameParams, 'maxSpeedBonusPoints', 'WWW_MAX_SPEED_BONUS', cfg.maxSpeedBonusPoints), 0, 10_000)
        cfg.allowEarlyQuestionTransition = readBool(gameParams, 'allowEarlyTransition', 'WWW_EARLY_TRANSITION', cfg.allowEarlyQuestionTransition)

        String envRounding = System.getenv('WWW_ROUNDING_POLICY')
        if (envRounding != null && !envRounding.trim().isEmpty()) {
            cfg.roundingPolicy = envRounding.trim()
        }

        return cfg
    }

    private static int readInt(Map<String, Float> params, String paramKey, String envKey, int fallback) {
        if (params != null && params.containsKey(paramKey) && params.get(paramKey) != null) {
            int val = params.get(paramKey).intValue()
            if (val > 0) return val
        }
        String env = System.getenv(envKey)
        if (env != null && !env.trim().isEmpty()) {
            try {
                int parsed = Integer.parseInt(env.trim())
                if (parsed > 0) return parsed
            } catch (NumberFormatException ignored) {
            }
        }
        return fallback
    }

    private static int clamp(int value, int min, int max) {
        return Math.max(min, Math.min(value, max))
    }

    private static boolean readBool(Map<String, Float> params, String paramKey, String envKey, boolean fallback) {
        if (params != null && params.containsKey(paramKey) && params.get(paramKey) != null) {
            return params.get(paramKey).floatValue() >= 0.5f
        }
        String env = System.getenv(envKey)
        if (env != null && !env.trim().isEmpty()) {
            return Boolean.parseBoolean(env.trim())
        }
        return fallback
    }
}
