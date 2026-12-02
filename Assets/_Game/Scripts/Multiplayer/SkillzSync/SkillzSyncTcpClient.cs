using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Threading;

namespace WinWithWords.Multiplayer.SkillzSync
{
    /// <summary>
    /// Low-level TLS TCP client implementing the Skillz Sync Server SDK (v1.4.x) wire handshake,
    /// certificate public-key pinning, spaced outbound packet transmission, and keep-alive heartbeats.
    /// Runs socket I/O off the main thread and queues inbound packets for deterministic main-thread pumping.
    /// </summary>
    public sealed class SkillzSyncTcpClient : IDisposable
    {
        private const int MaxPacketBytes = 65535;
        private const int KeepAliveIntervalMs = 2000;
        private const int OutboundSpacingMs = 35;

        private readonly SkillzSyncEndpoint _endpoint;
        private readonly ConcurrentQueue<byte[]> _inboundPackets = new ConcurrentQueue<byte[]>();
        private readonly ConcurrentQueue<byte[]> _outboundPackets = new ConcurrentQueue<byte[]>();
        private readonly AutoResetEvent _outboundSignal = new AutoResetEvent(false);

        private TcpClient _tcpClient;
        private SslStream _sslStream;
        private Thread _ioThread;
        private Thread _writeThread;
        private volatile bool _stopRequested;
        private volatile bool _isConnected;
        private bool _isDisposed;

        public bool IsConnected => _isConnected;

        public event Action Connected;
        public event Action<string> Disconnected;
        public event Action<string> Error;

        public SkillzSyncTcpClient(SkillzSyncEndpoint endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public void Connect(long userId, string matchId, string matchToken, bool reconnecting = false)
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(SkillzSyncTcpClient));

            Disconnect();
            _stopRequested = false;

            _ioThread = new Thread(() => RunConnectionLoop(userId, matchId, matchToken, reconnecting))
            {
                IsBackground = true,
                Name = $"SkillzSyncIO-{userId}"
            };
            _ioThread.Start();
        }

        public void EnqueueSend(byte[] packetBytes)
        {
            if (_isDisposed || packetBytes == null || packetBytes.Length == 0)
                return;

            _outboundPackets.Enqueue(packetBytes);
            _outboundSignal.Set();
        }

        public bool TryDequeueInbound(out byte[] packetBytes)
        {
            return _inboundPackets.TryDequeue(out packetBytes);
        }

        public void Disconnect()
        {
            _stopRequested = true;
            _isConnected = false;
            _outboundSignal.Set();

            try { _sslStream?.Close(); } catch { }
            try { _tcpClient?.Close(); } catch { }
            _sslStream = null;
            _tcpClient = null;
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Disconnect();
            _outboundSignal.Dispose();
            _isDisposed = true;
        }

        private void RunConnectionLoop(long userId, string matchId, string matchToken, bool reconnecting)
        {
            try
            {
                var tcp = new TcpClient
                {
                    NoDelay = true,
                    ReceiveBufferSize = MaxPacketBytes,
                    SendBufferSize = MaxPacketBytes
                };
                tcp.Connect(_endpoint.Host, _endpoint.Port);
                _tcpClient = tcp;

                var ssl = new SslStream(
                    tcp.GetStream(),
                    leaveInnerStreamOpen: false,
                    userCertificateValidationCallback: ValidateServerCertificate);
                ssl.ReadTimeout = 10_000;
                ssl.WriteTimeout = 10_000;
                ssl.AuthenticateAsClient(_endpoint.TlsConfig.TargetHost);
                _sslStream = ssl;

                // Send mandatory Skillz Connect handshake (Opcode 1)
                byte[] connectPacket = SkillzSyncPacketCodec.BuildConnect(
                    userId,
                    matchId,
                    matchToken,
                    reconnecting: reconnecting);
                ssl.Write(connectPacket, 0, connectPacket.Length);
                ssl.Flush();

                _isConnected = true;
                Connected?.Invoke();

                _writeThread = new Thread(() => RunWriteLoop(ssl))
                {
                    IsBackground = true,
                    Name = $"SkillzSyncWrite-{userId}"
                };
                _writeThread.Start();

                RunReadLoop(ssl);
            }
            catch (Exception ex)
            {
                if (!_stopRequested)
                {
                    Error?.Invoke($"SkillzSync TLS connection error: {ex.Message}");
                }
            }
            finally
            {
                _isConnected = false;
                _outboundSignal.Set();
                if (!_stopRequested)
                {
                    Disconnected?.Invoke("Connection closed by remote Sync Server.");
                }
            }
        }

        private void RunWriteLoop(SslStream ssl)
        {
            try
            {
                while (!_stopRequested && _isConnected)
                {
                    bool signaled = _outboundSignal.WaitOne(KeepAliveIntervalMs);
                    if (_stopRequested || !_isConnected)
                        break;

                    bool sentAny = false;
                    while (!_stopRequested && _isConnected && _outboundPackets.TryDequeue(out byte[] pkt))
                    {
                        ssl.Write(pkt, 0, pkt.Length);
                        ssl.Flush();
                        sentAny = true;
                        // Small spacing prevents raw FlatBuffer TCP coalescing on Netty MessageDecoder.
                        if (!_outboundPackets.IsEmpty)
                            Thread.Sleep(OutboundSpacingMs);
                    }

                    if (!signaled && !sentAny && _isConnected && !_stopRequested)
                    {
                        byte[] keepAlive = SkillzSyncPacketCodec.BuildKeepAlive();
                        ssl.Write(keepAlive, 0, keepAlive.Length);
                        ssl.Flush();
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_stopRequested)
                {
                    Error?.Invoke($"SkillzSync write error: {ex.Message}");
                }
            }
        }

        private void RunReadLoop(SslStream ssl)
        {
            var buffer = new byte[MaxPacketBytes];
            while (!_stopRequested && _isConnected)
            {
                int bytesRead;
                try
                {
                    bytesRead = ssl.Read(buffer, 0, buffer.Length);
                }
                catch (IOException ioEx) when (ioEx.InnerException is SocketException sockEx && sockEx.SocketErrorCode == SocketError.TimedOut)
                {
                    // Normal read timeout while idle; keep waiting while KeepAlive runs.
                    continue;
                }

                if (bytesRead <= 0)
                    break;

                var packetCopy = new byte[bytesRead];
                Buffer.BlockCopy(buffer, 0, packetCopy, 0, bytesRead);
                _inboundPackets.Enqueue(packetCopy);
            }
        }

        private bool ValidateServerCertificate(
            object sender,
            X509Certificate certificate,
            X509Chain chain,
            SslPolicyErrors sslPolicyErrors)
        {
            if (sslPolicyErrors == SslPolicyErrors.None)
                return true;

            if (certificate == null)
            {
                Error?.Invoke($"TLS validation failed for host '{_endpoint.TlsConfig.TargetHost}': server presented no certificate.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(_endpoint.TlsConfig.PinnedPublicKeyHex))
            {
                Error?.Invoke($"TLS validation failed for host '{_endpoint.TlsConfig.TargetHost}': no pinned public key configured (SslPolicyErrors={sslPolicyErrors}).");
                return false;
            }

            string serverKeyHex = certificate.GetPublicKeyString();
            bool matched = string.Equals(serverKeyHex, _endpoint.TlsConfig.PinnedPublicKeyHex, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                Error?.Invoke($"TLS pinned public key mismatch for host '{_endpoint.TlsConfig.TargetHost}'. Verify client TLS config matches deployed Sync.crt.");
            }
            return matched;
        }
    }
}
