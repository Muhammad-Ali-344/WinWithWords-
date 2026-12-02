package com.winwithwords.sync

import com.skillz.server.MessageBuilder
import groovy.transform.CompileStatic
import groovy.util.logging.Slf4j
import messages.ServerEvent

@Slf4j
@CompileStatic
class MessageSender {
    private final TriviaPlayer player

    MessageSender(TriviaPlayer player) {
        this.player = player
    }

    void sendServerEvent(TriviaMatchEngine.OutboundEvent evt) {
        if (evt == null || !player.isConnected()) {
            return
        }

        MessageBuilder builder = new MessageBuilder()
        int payloadOffset = builder.createString(evt.payloadJson ?: '{}')

        ServerEvent.startServerEvent(builder)
        ServerEvent.addOpcode(builder, ServerEvent.OPCODE)
        ServerEvent.addSequence(builder, evt.sequence)
        ServerEvent.addEventType(builder, evt.eventType)
        ServerEvent.addQuestionIndex(builder, evt.questionIndex)
        ServerEvent.addServerTimeMs(builder, evt.serverTimeMs)
        ServerEvent.addPayloadJson(builder, payloadOffset)

        int rootOffset = ServerEvent.endServerEvent(builder)
        builder.finish(rootOffset)
        player.write(builder.sizedByteArray())
    }
}
