using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using FlatBuffers;
using WinWithWords.Core;

namespace WinWithWords.Multiplayer.SkillzSync
{
    /// <summary>
    /// Official Skillz Sync Server SDK (v1.4.4) real-time transport implementing IMultiplayerTransport.
    /// Connects over TLS TCP to WinWithWordsSyncServer, performs Skillz Opcode 1 handshake,
    /// pumps authoritative Opcode 14 ServerEvents on the caller/main thread, and never trusts local scores.
    /// </summary>
    public sealed class SkillzSyncTransport : IMultiplayerTransport, IMultiplayerForfeitSender
    {
        private const int MaxReconnectAttempts = 3;
        private const int ReconnectBackoffMs = 2000;

        private readonly SkillzSyncEndpoint _endpoint;
        private readonly ConcurrentQueue<Action> _mainThreadCallbacks = new ConcurrentQueue<Action>();
        private readonly Stopwatch _localMonotonicClock = new Stopwatch();

        private EventSequencer _sequencer;
        private SkillzSyncTcpClient _tcpClient;
        private long _localUserId;
        private string _connectionToken;
        private long _lastSyncedServerTimeMs;
        private long _lastSyncLocalClockMs;
        private bool _hasServerTimeSync;
        private bool _matchOverReceived;
        private bool _manualDisconnect;
        private int _reconnectAttempts;
        private long _nextReconnectAtLocalMs;
        private bool _isDisposed;

        public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
        public string LocalPlayerId { get; private set; }
        public string ActiveMatchId { get; private set; }
        public long RemoteOpponentUserId { get; private set; }
        public int ServerTickRateMs { get; private set; }
        public bool HasMatchSuccess { get; private set; }

        /// <summary>
        /// Monotonic authoritative server time estimated from the last ServerEvent timestamp
        /// plus local Stopwatch delta (immune to device wall-clock tampering).
        /// </summary>
        public long EstimatedServerTimeMs
        {
            get
            {
                if (!_hasServerTimeSync)
                    return _localMonotonicClock.ElapsedMilliseconds;

                long delta = _localMonotonicClock.ElapsedMilliseconds - _lastSyncLocalClockMs;
                return _lastSyncedServerTimeMs + (delta > 0 ? delta : 0);
            }
        }

        public event Action<ConnectionState> ConnectionStateChanged;
        public event Action<MatchEventEnvelope> EventReceived;
        public event Action<string> TransportError;
        public event Action<MatchSuccessPacket> MatchHandshakeSucceeded;
        public event Action<MatchOverPacket> SkillzMatchOverReceived;

        public SkillzSyncTransport(SkillzSyncEndpoint endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public void Connect(string matchId, string localPlayerId, string connectionToken)
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(SkillzSyncTransport));
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("MatchId is required.", nameof(matchId));
            if (string.IsNullOrWhiteSpace(localPlayerId))
                throw new ArgumentException("LocalPlayerId is required.", nameof(localPlayerId));

            Disconnect();

            ActiveMatchId = matchId;
            LocalPlayerId = localPlayerId;
            _connectionToken = connectionToken ?? string.Empty;
            _localUserId = ParseOrHashUserId(localPlayerId);
            HasMatchSuccess = false;
            _matchOverReceived = false;
            _manualDisconnect = false;
            _reconnectAttempts = 0;
            _nextReconnectAtLocalMs = 0;
            _hasServerTimeSync = false;
            _sequencer = new EventSequencer(matchId, new[] { "SERVER" });
            _localMonotonicClock.Restart();

            OpenSocket(reconnecting: false);
        }

        private void OpenSocket(bool reconnecting)
        {
            if (_tcpClient != null)
            {
                _tcpClient.Dispose();
                _tcpClient = null;
            }

            SetState(reconnecting ? ConnectionState.Reconnecting : ConnectionState.Connecting);

            _tcpClient = new SkillzSyncTcpClient(_endpoint);
            _tcpClient.Connected += () => _mainThreadCallbacks.Enqueue(() =>
            {
                _reconnectAttempts = 0;
                SetState(ConnectionState.Connected);
            });
            _tcpClient.Error += err => _mainThreadCallbacks.Enqueue(() =>
            {
                if (_manualDisconnect || _matchOverReceived)
                    return;

                TransportError?.Invoke(err);
                ScheduleReconnectOrFault(err);
            });
            _tcpClient.Disconnected += reason => _mainThreadCallbacks.Enqueue(() =>
            {
                if (_manualDisconnect || _matchOverReceived)
                    return;

                ScheduleReconnectOrFault(reason);
            });

            _tcpClient.Connect(_localUserId, ActiveMatchId, _connectionToken, reconnecting: reconnecting);
        }

        private void ScheduleReconnectOrFault(string reason)
        {
            if (HasMatchSuccess && _reconnectAttempts < MaxReconnectAttempts)
            {
                _reconnectAttempts++;
                _nextReconnectAtLocalMs = _localMonotonicClock.ElapsedMilliseconds + ReconnectBackoffMs;
                SetState(ConnectionState.Reconnecting);
                return;
            }

            SetState(ConnectionState.Faulted);
            TransportError?.Invoke(reason);
        }

        public void SendEvent(MatchEventEnvelope envelope)
        {
            if (_isDisposed || envelope == null || _tcpClient == null)
                return;

            int optionIndex = -1;
            if (envelope.Payload is AnswerSubmittedPayload answer)
                optionIndex = answer.SelectedOptionIndex;

            byte[] packet = SkillzSyncPacketCodec.BuildClientEvent(
                (short)envelope.EventType,
                envelope.QuestionIndex,
                optionIndex,
                envelope.SequenceNumber);

            _tcpClient.EnqueueSend(packet);
        }

        public void SendForfeit()
        {
            if (_isDisposed || _tcpClient == null)
                return;

            _manualDisconnect = true;
            _tcpClient.EnqueueSend(SkillzSyncPacketCodec.BuildForfeit());
        }

        /// <summary>
        /// Must be called regularly (e.g. from Unity Update) to dispatch inbound TLS packets
        /// and connection state transitions onto the main thread.
        /// </summary>
        public void PumpEvents()
        {
            if (_isDisposed)
                return;

            while (_mainThreadCallbacks.TryDequeue(out Action cb))
                cb?.Invoke();

            if (State == ConnectionState.Reconnecting &&
                !_manualDisconnect &&
                !_matchOverReceived &&
                _nextReconnectAtLocalMs > 0 &&
                _localMonotonicClock.ElapsedMilliseconds >= _nextReconnectAtLocalMs)
            {
                _nextReconnectAtLocalMs = 0;
                OpenSocket(reconnecting: true);
                return;
            }

            if (_tcpClient == null)
                return;

            while (_tcpClient.TryDequeueInbound(out byte[] rawBytes))
                ProcessInboundPacket(rawBytes);
        }

        public void Disconnect()
        {
            _manualDisconnect = true;
            _nextReconnectAtLocalMs = 0;
            if (_tcpClient != null)
            {
                _tcpClient.Dispose();
                _tcpClient = null;
            }

            while (_mainThreadCallbacks.TryDequeue(out _)) { }
            SetState(ConnectionState.Disconnected);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Disconnect();
            _isDisposed = true;
        }

        private void ProcessInboundPacket(byte[] rawBytes)
        {
            SkillzSyncOpcode opcode = SkillzSyncPacketCodec.ReadOpcode(rawBytes);
            var bb = new ByteBuffer(rawBytes);

            switch (opcode)
            {
                case SkillzSyncOpcode.MatchSuccess:
                    var matchSuccess = MatchSuccessPacket.GetRoot(bb);
                    HasMatchSuccess = true;
                    RemoteOpponentUserId = matchSuccess.OpponentUserId;
                    ServerTickRateMs = matchSuccess.TickRate;
                    MatchHandshakeSucceeded?.Invoke(matchSuccess);
                    break;

                case SkillzSyncOpcode.ServerEvent:
                    var serverEvt = ServerEventPacket.GetRoot(bb);
                    SyncServerClock(serverEvt.ServerTimeMs);
                    var envelope = SkillzSyncJsonPayloads.DeserializeServerEvent(
                        ActiveMatchId,
                        serverEvt.Sequence,
                        serverEvt.EventType,
                        serverEvt.QuestionIndex,
                        serverEvt.ServerTimeMs,
                        serverEvt.PayloadJson);

                    if (_sequencer != null && _sequencer.ValidateInbound(envelope) == EventValidationStatus.Accepted)
                    {
                        EventReceived?.Invoke(envelope);
                    }
                    break;

                case SkillzSyncOpcode.MatchOver:
                    _matchOverReceived = true;
                    var matchOver = MatchOverPacket.GetRoot(bb);
                    SkillzMatchOverReceived?.Invoke(matchOver);
                    break;

                case SkillzSyncOpcode.KeepAlive:
                case SkillzSyncOpcode.OpponentPaused:
                case SkillzSyncOpcode.OpponentResumed:
                case SkillzSyncOpcode.OpponentConnectionStatus:
                case SkillzSyncOpcode.PlayerReconnected:
                    // Handled natively by Sync Server; authoritative match state flows via Opcode 14 ServerEvent.
                    break;
            }
        }

        private void SyncServerClock(long serverTimeMs)
        {
            _lastSyncedServerTimeMs = serverTimeMs;
            _lastSyncLocalClockMs = _localMonotonicClock.ElapsedMilliseconds;
            _hasServerTimeSync = true;
        }

        private void SetState(ConnectionState next)
        {
            if (State == next)
                return;

            State = next;
            ConnectionStateChanged?.Invoke(next);
        }

        private static long ParseOrHashUserId(string playerId)
        {
            if (long.TryParse(playerId, out long parsed) && parsed > 0)
                return parsed;

            // Deterministic positive 63-bit hash fallback for non-numeric test IDs.
            unchecked
            {
                long hash = 1469598103934665603L;
                for (int i = 0; i < playerId.Length; i++)
                {
                    hash ^= playerId[i];
                    hash *= 1099511628211L;
                }
                long positive = hash & long.MaxValue;
                return positive == 0 ? 1L : positive;
            }
        }
    }
}
