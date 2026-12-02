package com.winwithwords.sync

import groovy.transform.CompileStatic

@CompileStatic
class ScoreCalculator {
    private final ServerMatchConfig config

    ScoreCalculator(ServerMatchConfig config) {
        if (config == null) {
            throw new IllegalArgumentException('ServerMatchConfig is required.')
        }
        this.config = config
    }

    int calculateQuestionScore(boolean isCorrect, boolean isLateOrUnanswered, int remainingTimeMs) {
        if (!isCorrect || isLateOrUnanswered) {
            return 0
        }

        int clampedRemaining = Math.max(0, Math.min(remainingTimeMs, config.questionDurationMs))
        double ratio = ((double) clampedRemaining) / ((double) config.questionDurationMs)
        double rawBonus = ratio * config.maxSpeedBonusPoints

        int speedBonus
        switch (config.roundingPolicy) {
            case 'RoundNearest':
                speedBonus = (int) Math.floor(rawBonus + 0.5d)
                break
            case 'Ceiling':
                speedBonus = (int) Math.ceil(rawBonus)
                break
            case 'Floor':
            default:
                speedBonus = (int) Math.floor(rawBonus)
                break
        }

        speedBonus = Math.max(0, Math.min(speedBonus, config.maxSpeedBonusPoints))
        return config.baseCorrectPoints + speedBonus
    }

    int calculateAuthoritativeRemainingMs(long deadlineServerTimeMs, long receivedServerTimeMs) {
        long remaining = deadlineServerTimeMs - receivedServerTimeMs
        if (remaining <= 0L) {
            return 0
        }
        return remaining > config.questionDurationMs ? config.questionDurationMs : (int) remaining
    }
}
