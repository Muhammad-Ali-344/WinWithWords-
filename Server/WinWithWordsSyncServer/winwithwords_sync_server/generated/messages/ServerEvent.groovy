package messages;

import com.skillz.server.Message;
import java.nio.*;
import com.google.flatbuffers.*;

@SuppressWarnings("unused")
public final class ServerEvent extends Message {
    public static final short OPCODE = 14;

    public static void ValidateVersion() { Constants.FLATBUFFERS_1_12_0(); }

    public ServerEvent get(ByteBuffer _bb) { return get(_bb, new ServerEvent()); }
    public ServerEvent get(ByteBuffer _bb, ServerEvent obj) {
        _bb.order(ByteOrder.LITTLE_ENDIAN);
        return (obj.__assign(_bb.getInt(_bb.position()) + _bb.position(), _bb));
    }

    public void __init(int _i, ByteBuffer _bb) { __reset(_i, _bb); }
    public ServerEvent __assign(int _i, ByteBuffer _bb) { __init(_i, _bb); return this; }

    public short opcode() { int o = __offset(4); return o != 0 ? bb.getShort(o + bb_pos) : OPCODE; }
    public long sequence() { int o = __offset(6); return o != 0 ? bb.getLong(o + bb_pos) : 0L; }
    public short eventType() { int o = __offset(8); return o != 0 ? bb.getShort(o + bb_pos) : (short) 0; }
    public int questionIndex() { int o = __offset(10); return o != 0 ? bb.getInt(o + bb_pos) : -1; }
    public long serverTimeMs() { int o = __offset(12); return o != 0 ? bb.getLong(o + bb_pos) : 0L; }
    public String payloadJson() { int o = __offset(14); return o != 0 ? __string(o + bb_pos) : null; }

    public static void startServerEvent(FlatBufferBuilder builder) { builder.startTable(6); }
    public static void addOpcode(FlatBufferBuilder builder, short opcode) { builder.addShort(0, opcode, OPCODE); }
    public static void addSequence(FlatBufferBuilder builder, long sequence) { builder.addLong(1, sequence, 0L); }
    public static void addEventType(FlatBufferBuilder builder, short eventType) { builder.addShort(2, eventType, 0); }
    public static void addQuestionIndex(FlatBufferBuilder builder, int questionIndex) { builder.addInt(3, questionIndex, -1); }
    public static void addServerTimeMs(FlatBufferBuilder builder, long serverTimeMs) { builder.addLong(4, serverTimeMs, 0L); }
    public static void addPayloadJson(FlatBufferBuilder builder, int payloadJsonOffset) { builder.addOffset(5, payloadJsonOffset, 0); }
    public static int endServerEvent(FlatBufferBuilder builder) { return builder.endTable(); }
}
