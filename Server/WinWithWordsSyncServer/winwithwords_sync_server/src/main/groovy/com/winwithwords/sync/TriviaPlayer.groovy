package com.winwithwords.sync

import com.skillz.server.Client
import groovy.transform.CompileStatic
import groovy.util.logging.Slf4j

@Slf4j
@CompileStatic
class TriviaPlayer extends Client<WinWithWordsGame> {
    final MessageSender messageSender = new MessageSender(this)
    final ArrayDeque<TriviaMatchEngine.OutboundEvent> outboundQueue = new ArrayDeque<>()
    boolean lastKnownConnected = true

    @Override
    def start() {
        lastKnownConnected = true
        log.info("[WinWithWordsSync] Player connected and started: userId={}, matchId={}", this.userId, this.matchId)
    }

    @Override
    def process() {
        // Track connection drop transitions without pausing the match clock.
        boolean currentlyConnected = this.isConnected()
        if (lastKnownConnected && !currentlyConnected) {
            lastKnownConnected = false
            this.game?.handlePlayerDisconnected(this)
        }
    }

    @Override
    def reconnect(Client existingPlayer) {
        TriviaPlayer previous = existingPlayer as TriviaPlayer
        if (previous != null) {
            this.score = previous.score
            this.outboundQueue.clear()
        }
        this.lastKnownConnected = true
        log.info("[WinWithWordsSync] Player reconnected: userId={}, restoredScore={}", this.userId, this.score)
        this.game?.handlePlayerReconnected(this)
    }

    void enqueueOutbound(TriviaMatchEngine.OutboundEvent evt) {
        if (evt != null) {
            outboundQueue.addLast(evt)
        }
    }

    void flushOneOutbound() {
        if (!this.isConnected() || outboundQueue.isEmpty()) {
            return
        }
        TriviaMatchEngine.OutboundEvent next = outboundQueue.pollFirst()
        if (next != null) {
            messageSender.sendServerEvent(next)
        }
    }
}
