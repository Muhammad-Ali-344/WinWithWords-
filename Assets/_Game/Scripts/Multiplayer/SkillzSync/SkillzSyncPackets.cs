using FlatBuffers;

namespace WinWithWords.Multiplayer.SkillzSync
{
    public struct SyncPacketHeader : IFlatbufferObject
    {
        private Table __p;
        public ByteBuffer ByteBuffer => __p.bb;
        public void __init(int i, ByteBuffer bb) { __p = new Table(i, bb); }
        public SyncPacketHeader __assign(int i, ByteBuffer bb) { __init(i, bb); return this; }
        public static SyncPacketHeader GetRoot(ByteBuffer bb) => new SyncPacketHeader().__assign(bb.GetInt(bb.Position) + bb.Position, bb);
        public short Opcode { get { int o = __p.__offset(4); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)0; } }
    }

    public struct MatchSuccessPacket : IFlatbufferObject
    {
        private Table __p;
        public ByteBuffer ByteBuffer => __p.bb;
        public void __init(int i, ByteBuffer bb) { __p = new Table(i, bb); }
        public MatchSuccessPacket __assign(int i, ByteBuffer bb) { __init(i, bb); return this; }
        public static MatchSuccessPacket GetRoot(ByteBuffer bb) => new MatchSuccessPacket().__assign(bb.GetInt(bb.Position) + bb.Position, bb);

        public short Opcode { get { int o = __p.__offset(4); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)SkillzSyncOpcode.MatchSuccess; } }
        public string RegisteredMatchId { get { int o = __p.__offset(6); return o != 0 ? __p.__string(o + __p.bb_pos) : null; } }
        public int TickRate { get { int o = __p.__offset(8); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : 0; } }
        public long OpponentUserId { get { int o = __p.__offset(10); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
        public string ServerVersion { get { int o = __p.__offset(12); return o != 0 ? __p.__string(o + __p.bb_pos) : null; } }
    }

    public struct MatchOverPacket : IFlatbufferObject
    {
        private Table __p;
        public ByteBuffer ByteBuffer => __p.bb;
        public void __init(int i, ByteBuffer bb) { __p = new Table(i, bb); }
        public MatchOverPacket __assign(int i, ByteBuffer bb) { __init(i, bb); return this; }
        public static MatchOverPacket GetRoot(ByteBuffer bb) => new MatchOverPacket().__assign(bb.GetInt(bb.Position) + bb.Position, bb);

        public short Opcode { get { int o = __p.__offset(4); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)SkillzSyncOpcode.MatchOver; } }
        public int PlayerScore { get { int o = __p.__offset(6); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : 0; } }
        public int OpponentScore { get { int o = __p.__offset(8); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : 0; } }
        public long AbortingPlayer { get { int o = __p.__offset(10); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
        public long ForfeitingPlayer { get { int o = __p.__offset(12); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
    }

    public struct ServerEventPacket : IFlatbufferObject
    {
        private Table __p;
        public ByteBuffer ByteBuffer => __p.bb;
        public void __init(int i, ByteBuffer bb) { __p = new Table(i, bb); }
        public ServerEventPacket __assign(int i, ByteBuffer bb) { __init(i, bb); return this; }
        public static ServerEventPacket GetRoot(ByteBuffer bb) => new ServerEventPacket().__assign(bb.GetInt(bb.Position) + bb.Position, bb);

        public short Opcode { get { int o = __p.__offset(4); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)SkillzSyncOpcode.ServerEvent; } }
        public long Sequence { get { int o = __p.__offset(6); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
        public short EventType { get { int o = __p.__offset(8); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)0; } }
        public int QuestionIndex { get { int o = __p.__offset(10); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : -1; } }
        public long ServerTimeMs { get { int o = __p.__offset(12); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
        public string PayloadJson { get { int o = __p.__offset(14); return o != 0 ? __p.__string(o + __p.bb_pos) : null; } }
    }

    public struct ClientEventPacket : IFlatbufferObject
    {
        private Table __p;
        public ByteBuffer ByteBuffer => __p.bb;
        public void __init(int i, ByteBuffer bb) { __p = new Table(i, bb); }
        public ClientEventPacket __assign(int i, ByteBuffer bb) { __init(i, bb); return this; }
        public static ClientEventPacket GetRoot(ByteBuffer bb) => new ClientEventPacket().__assign(bb.GetInt(bb.Position) + bb.Position, bb);

        public short Opcode { get { int o = __p.__offset(4); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)SkillzSyncOpcode.ClientEvent; } }
        public short EventType { get { int o = __p.__offset(6); return o != 0 ? __p.bb.GetShort(o + __p.bb_pos) : (short)0; } }
        public int QuestionIndex { get { int o = __p.__offset(8); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : -1; } }
        public int OptionIndex { get { int o = __p.__offset(10); return o != 0 ? __p.bb.GetInt(o + __p.bb_pos) : -1; } }
        public long Sequence { get { int o = __p.__offset(12); return o != 0 ? __p.bb.GetLong(o + __p.bb_pos) : 0L; } }
    }

    /// <summary>
    /// FlatBuffers 1.12.0 wire codec matching Skillz Sync Server SDK 1.4.4.
    /// ForceDefaults = true is mandatory so opcodes matching default values are always written on the wire.
    /// </summary>
    public static class SkillzSyncPacketCodec
    {
        private sealed class SkillzMessageBuilder : FlatBufferBuilder
        {
            public SkillzMessageBuilder(int initialSize = 64) : base(initialSize)
            {
                ForceDefaults = true;
            }
        }

        public static SkillzSyncOpcode ReadOpcode(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 8)
                return SkillzSyncOpcode.Invalid;

            return (SkillzSyncOpcode)SyncPacketHeader.GetRoot(new ByteBuffer(bytes)).Opcode;
        }

        public static byte[] BuildConnect(
            long userId,
            string matchId,
            string matchToken,
            string clientVersion = "1.0",
            short clientCode = 1,
            short clientPlatform = 0,
            bool reconnecting = false)
        {
            var builder = new SkillzMessageBuilder(128);
            var matchIdOff = builder.CreateString(matchId ?? string.Empty);
            var tokenOff = builder.CreateString(matchToken ?? string.Empty);
            var versionOff = builder.CreateString(clientVersion ?? "1.0");

            builder.StartTable(8);
            builder.AddShort(0, (short)SkillzSyncOpcode.Connect, (short)SkillzSyncOpcode.Connect);
            builder.AddLong(1, userId, 0L);
            builder.AddOffset(2, matchIdOff.Value, 0);
            builder.AddOffset(3, tokenOff.Value, 0);
            builder.AddOffset(4, versionOff.Value, 0);
            builder.AddShort(5, clientCode, 0);
            builder.AddShort(6, clientPlatform, 0);
            builder.AddBool(7, reconnecting, false);
            int root = builder.EndTable();
            builder.Finish(root);
            return builder.SizedByteArray();
        }

        public static byte[] BuildKeepAlive()
        {
            var builder = new SkillzMessageBuilder(32);
            builder.StartTable(1);
            builder.AddShort(0, (short)SkillzSyncOpcode.KeepAlive, (short)SkillzSyncOpcode.KeepAlive);
            int root = builder.EndTable();
            builder.Finish(root);
            return builder.SizedByteArray();
        }

        public static byte[] BuildForfeit()
        {
            var builder = new SkillzMessageBuilder(32);
            builder.StartTable(1);
            builder.AddShort(0, (short)SkillzSyncOpcode.ForfeitMatch, (short)SkillzSyncOpcode.ForfeitMatch);
            int root = builder.EndTable();
            builder.Finish(root);
            return builder.SizedByteArray();
        }

        public static byte[] BuildClientEvent(short eventType, int questionIndex, int optionIndex, long sequence)
        {
            var builder = new SkillzMessageBuilder(64);
            builder.StartTable(5);
            builder.AddShort(0, (short)SkillzSyncOpcode.ClientEvent, (short)SkillzSyncOpcode.ClientEvent);
            builder.AddShort(1, eventType, 0);
            builder.AddInt(2, questionIndex, -1);
            builder.AddInt(3, optionIndex, -1);
            builder.AddLong(4, sequence, 0L);
            int root = builder.EndTable();
            builder.Finish(root);
            return builder.SizedByteArray();
        }

        public static byte[] BuildServerEvent(long sequence, short eventType, int questionIndex, long serverTimeMs, string payloadJson)
        {
            var builder = new SkillzMessageBuilder(256);
            var jsonOff = builder.CreateString(payloadJson ?? "{}");
            builder.StartTable(6);
            builder.AddShort(0, (short)SkillzSyncOpcode.ServerEvent, (short)SkillzSyncOpcode.ServerEvent);
            builder.AddLong(1, sequence, 0L);
            builder.AddShort(2, eventType, 0);
            builder.AddInt(3, questionIndex, -1);
            builder.AddLong(4, serverTimeMs, 0L);
            builder.AddOffset(5, jsonOff.Value, 0);
            int root = builder.EndTable();
            builder.Finish(root);
            return builder.SizedByteArray();
        }
    }
}
