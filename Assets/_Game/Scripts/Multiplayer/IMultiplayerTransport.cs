using System;
using WinWithWords.Core;

namespace WinWithWords.Multiplayer
{
    public enum ConnectionState
    {
        Disconnected = 0,
        Connecting = 1,
        Connected = 2,
        Reconnecting = 3,
        Faulted = 4
    }

    /// <summary>
    /// Transport abstraction isolating Win With Words gameplay from the specific real-time backend
    /// (Skillz Sync Server, Custom Authoritative Server, Photon, or Local Simulation).
    /// </summary>
    public interface IMultiplayerTransport : IDisposable
    {
        ConnectionState State { get; }
        string LocalPlayerId { get; }
        string ActiveMatchId { get; }

        event Action<ConnectionState> ConnectionStateChanged;
        event Action<MatchEventEnvelope> EventReceived;
        event Action<string> TransportError;

        void Connect(string matchId, string localPlayerId, string connectionToken);
        void SendEvent(MatchEventEnvelope envelope);
        void Disconnect();
    }

    /// <summary>
    /// Optional capability for authoritative transports (such as Skillz Sync Server)
    /// that support explicit forfeit signaling (Opcode 3) before closing the socket.
    /// </summary>
    public interface IMultiplayerForfeitSender
    {
        void SendForfeit();
    }
}
