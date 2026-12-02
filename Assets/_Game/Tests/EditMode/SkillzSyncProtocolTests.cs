using FlatBuffers;
using NUnit.Framework;
using WinWithWords.Core;
using WinWithWords.Multiplayer.SkillzSync;

namespace WinWithWords.Tests.EditMode
{
    public sealed class SkillzSyncProtocolTests
    {
        [Test]
        public void FlatBuffersCodec_RoundTripsConnectAndKeepAliveAndClientEvent()
        {
            byte[] connectBytes = SkillzSyncPacketCodec.BuildConnect(111111L, "MATCH_99", "TOKEN_XYZ");
            Assert.AreEqual(SkillzSyncOpcode.Connect, SkillzSyncPacketCodec.ReadOpcode(connectBytes));

            byte[] reconnectBytes = SkillzSyncPacketCodec.BuildConnect(111111L, "MATCH_99", "TOKEN_XYZ", reconnecting: true);
            Assert.AreEqual(SkillzSyncOpcode.Connect, SkillzSyncPacketCodec.ReadOpcode(reconnectBytes));

            byte[] keepAliveBytes = SkillzSyncPacketCodec.BuildKeepAlive();
            Assert.AreEqual(SkillzSyncOpcode.KeepAlive, SkillzSyncPacketCodec.ReadOpcode(keepAliveBytes));

            byte[] clientEvtBytes = SkillzSyncPacketCodec.BuildClientEvent(
                (short)MatchEventType.AnswerSubmitted,
                questionIndex: 3,
                optionIndex: 2,
                sequence: 42L);
            Assert.AreEqual(SkillzSyncOpcode.ClientEvent, SkillzSyncPacketCodec.ReadOpcode(clientEvtBytes));

            var decoded = ClientEventPacket.GetRoot(new ByteBuffer(clientEvtBytes));
            Assert.AreEqual((short)MatchEventType.AnswerSubmitted, decoded.EventType);
            Assert.AreEqual(3, decoded.QuestionIndex);
            Assert.AreEqual(2, decoded.OptionIndex);
            Assert.AreEqual(42L, decoded.Sequence);
        }

        [Test]
        public void FlatBuffersCodec_RoundTripsServerEventWithQuestionJsonWithoutCorrectIndex()
        {
            const string json =
                "{\"questionIndex\":0,\"questionId\":\"Q001\",\"category\":\"Synonyms\",\"difficulty\":\"Easy\"," +
                "\"questionText\":\"Which word is a synonym for Happy?\",\"options\":[\"Angry\",\"Joyful\",\"Nervous\",\"Tired\"]," +
                "\"startServerTimeMs\":3000,\"deadlineServerTimeMs\":13000}";

            byte[] serverBytes = SkillzSyncPacketCodec.BuildServerEvent(
                sequence: 2L,
                eventType: (short)MatchEventType.QuestionStarted,
                questionIndex: 0,
                serverTimeMs: 3000L,
                payloadJson: json);

            Assert.AreEqual(SkillzSyncOpcode.ServerEvent, SkillzSyncPacketCodec.ReadOpcode(serverBytes));
            var pkt = ServerEventPacket.GetRoot(new ByteBuffer(serverBytes));
            Assert.AreEqual(2L, pkt.Sequence);
            Assert.AreEqual(3000L, pkt.ServerTimeMs);

            MatchEventEnvelope env = SkillzSyncJsonPayloads.DeserializeServerEvent(
                "MATCH_1",
                pkt.Sequence,
                pkt.EventType,
                pkt.QuestionIndex,
                pkt.ServerTimeMs,
                pkt.PayloadJson);

            Assert.AreEqual(MatchEventType.QuestionStarted, env.EventType);
            var q = env.Payload as QuestionStartedPayload;
            Assert.IsNotNull(q);
            Assert.AreEqual("Q001", q.QuestionId);
            Assert.AreEqual(4, q.Options.Count);
            Assert.AreEqual("Joyful", q.Options[1]);
            Assert.AreEqual(13000L, q.DeadlineServerTimeMs);
        }

        [Test]
        public void JsonPayloads_ParsesQuestionCompletedAndMatchCompletedAuthoritatively()
        {
            const string qDoneJson =
                "{\"questionIndex\":0,\"correctAnswerIndex\":1,\"playerResults\":[" +
                "{\"playerId\":\"111111\",\"hasSelectedOption\":true,\"selectedOptionIndex\":1,\"isCorrect\":true,\"pointsAwarded\":1080,\"remainingTimeMs\":8000}," +
                "{\"playerId\":\"222222\",\"hasSelectedOption\":false,\"selectedOptionIndex\":-1,\"isCorrect\":false,\"pointsAwarded\":0,\"remainingTimeMs\":0}]}";

            MatchEventEnvelope qDoneEnv = SkillzSyncJsonPayloads.DeserializeServerEvent(
                "MATCH_1", 5L, (short)MatchEventType.QuestionCompleted, 0, 13000L, qDoneJson);
            var qDone = qDoneEnv.Payload as QuestionCompletedPayload;
            Assert.IsNotNull(qDone);
            Assert.AreEqual(1, qDone.CorrectAnswerIndex);
            Assert.AreEqual(2, qDone.PlayerResults.Count);
            Assert.AreEqual(1080, qDone.PlayerResults[0].PointsAwarded);
            Assert.IsNull(qDone.PlayerResults[1].SelectedOptionIndex);

            const string matchDoneJson =
                "{\"finalScores\":[{\"playerId\":\"111111\",\"totalScore\":8640,\"correctCount\":8}," +
                "{\"playerId\":\"222222\",\"totalScore\":4200,\"correctCount\":4}]," +
                "\"winnerPlayerId\":\"111111\",\"isTie\":false}";

            MatchEventEnvelope mDoneEnv = SkillzSyncJsonPayloads.DeserializeServerEvent(
                "MATCH_1", 25L, (short)MatchEventType.MatchCompleted, 7, 99000L, matchDoneJson);
            var mDone = mDoneEnv.Payload as MatchCompletedPayload;
            Assert.IsNotNull(mDone);
            Assert.AreEqual("111111", mDone.WinnerPlayerId);
            Assert.IsFalse(mDone.IsTie);
            Assert.AreEqual(8640, mDone.FinalScores[0].TotalScore);
        }

        [Test]
        public void EndpointParser_ValidatesHostAndPort()
        {
            var tls = SkillzSyncTlsConfig.CreateDevExample();
            Assert.IsTrue(SkillzSyncEndpoint.TryParse("127.0.0.1:10140", tls, out SkillzSyncEndpoint ep));
            Assert.AreEqual("127.0.0.1", ep.Host);
            Assert.AreEqual(10140, ep.Port);

            Assert.IsFalse(SkillzSyncEndpoint.TryParse("", tls, out _));
            Assert.IsFalse(SkillzSyncEndpoint.TryParse("localhost:99999", tls, out _));
            Assert.IsFalse(SkillzSyncEndpoint.TryParse("missingport", tls, out _));
        }
    }
}
