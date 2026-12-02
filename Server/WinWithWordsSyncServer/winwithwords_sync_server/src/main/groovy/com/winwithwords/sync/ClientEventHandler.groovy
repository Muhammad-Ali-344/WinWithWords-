package com.winwithwords.sync

import com.skillz.server.MessageHandler
import groovy.transform.CompileStatic
import groovy.util.logging.Slf4j
import messages.ClientEvent

/**
 * Validates and handles inbound Win With Words ClientEvent messages (Opcode 13).
 * Rejects malformed opcodes, out-of-range options, duplicate answers, and late submissions.
 */
@Slf4j
@CompileStatic
class ClientEventHandler extends MessageHandler<TriviaPlayer> {
    def validate(ClientEvent message) {
        if (message == null || player == null || player.game == null) {
            return false
        }

        short evtType = message.eventType()
        if (evtType == TriviaMatchEngine.EVT_PLAYER_CONNECTED || evtType == TriviaMatchEngine.EVT_PLAYER_READY) {
            return true
        }

        if (evtType == TriviaMatchEngine.EVT_ANSWER_SUBMITTED) {
            int opt = message.optionIndex()
            int qIdx = message.questionIndex()
            if (opt < 0 || opt >= 4 || qIdx < 0) {
                log.warn("[WinWithWordsSync] Rejected invalid AnswerSubmitted from userId={}: q={}, opt={}", player.userId, qIdx, opt)
                return false
            }
            return true
        }

        log.warn("[WinWithWordsSync] Rejected unsupported client eventType={} from userId={}", evtType, player.userId)
        return false
    }

    def on(ClientEvent message) {
        short evtType = message.eventType()
        if (evtType == TriviaMatchEngine.EVT_PLAYER_READY) {
            player.game.handleClientReady(player)
        } else if (evtType == TriviaMatchEngine.EVT_ANSWER_SUBMITTED) {
            boolean accepted = player.game.handleClientAnswer(player, message.questionIndex(), message.optionIndex())
            log.info("[WinWithWordsSync] AnswerSubmitted userId={} q={} opt={} accepted={}",
                    player.userId, message.questionIndex(), message.optionIndex(), accepted)
        }
    }
}
