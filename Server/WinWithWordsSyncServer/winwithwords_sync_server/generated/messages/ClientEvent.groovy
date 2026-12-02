package messages;

import com.skillz.server.Message;
import java.nio.*;
import com.google.flatbuffers.*;

@SuppressWarnings("unused")
public final class ClientEvent extends Message {
    public static final short OPCODE = 13;

    public static void ValidateVersion() { Constants.FLATBUFFERS_1_12_0(); }

    public ClientEvent get(ByteBuffer _bb) { return get(_bb, new ClientEvent()); }
    public ClientEvent get(ByteBuffer _bb, ClientEvent obj) {
        _bb.order(ByteOrder.LITTLE_ENDIAN);
        return (obj.__assign(_bb.getInt(_bb.position()) + _bb.position(), _bb));
    }

    public void __init(int _i, ByteBuffer _bb) { __reset(_i, _bb); }
    public ClientEvent __assign(int _i, ByteBuffer _bb) { __init(_i, _bb); return this; }

    public short opcode() { int o = __offset(4); return o != 0 ? bb.getShort(o + bb_pos) : OPCODE; }
    public short eventType() { int o = __offset(6); return o != 0 ? bb.getShort(o + bb_pos) : (short) 0; }
    public int questionIndex() { int o = __offset(8); return o != 0 ? bb.getInt(o + bb_pos) : -1; }
    public int optionIndex() { int o = __offset(10); return o != 0 ? bb.getInt(o + bb_pos) : -1; }
    public long sequence() { int o = __offset(12); return o != 0 ? bb.getLong(o + bb_pos) : 0L; }

    public static void startClientEvent(FlatBufferBuilder builder) { builder.startTable(5); }
    public static void addOpcode(FlatBufferBuilder builder, short opcode) { builder.addShort(0, opcode, OPCODE); }
    public static void addEventType(FlatBufferBuilder builder, short eventType) { builder.addShort(1, eventType, 0); }
    public static void addQuestionIndex(FlatBufferBuilder builder, int questionIndex) { builder.addInt(2, questionIndex, -1); }
    public static void addOptionIndex(FlatBufferBuilder builder, int optionIndex) { builder.addInt(3, optionIndex, -1); }
    public static void addSequence(FlatBufferBuilder builder, long sequence) { builder.addLong(4, sequence, 0L); }
    public static int endClientEvent(FlatBufferBuilder builder) { return builder.endTable(); }
}
