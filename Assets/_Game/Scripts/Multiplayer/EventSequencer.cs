using System;
using System.Collections.Generic;
using WinWithWords.Core;

namespace WinWithWords.Multiplayer
{
    /// <summary>
    /// Validates incoming match events using matchId, senderPlayerId, and strictly increasing
    /// per-sender sequence numbers (Section 07). Rejects duplicate, stale, and spoofed events.
    /// </summary>
    public sealed class EventSequencer
    {
        private readonly string _expectedMatchId;
        private readonly HashSet<string> _authorizedPlayerIds;
        private readonly Dictionary<string, long> _lastSequenceBySender = new Dictionary<string, long>();
        private long _outboundSequence;

        public EventSequencer(string expectedMatchId, IEnumerable<string> authorizedPlayerIds)
        {
            if (string.IsNullOrWhiteSpace(expectedMatchId))
                throw new ArgumentException("Expected match ID is required.", nameof(expectedMatchId));
            if (authorizedPlayerIds == null)
                throw new ArgumentNullException(nameof(authorizedPlayerIds));

            _expectedMatchId = expectedMatchId;
            _authorizedPlayerIds = new HashSet<string>(authorizedPlayerIds, StringComparer.Ordinal);
        }

        public long NextOutboundSequence()
        {
            _outboundSequence++;
            return _outboundSequence;
        }

        public EventValidationStatus ValidateInbound(MatchEventEnvelope envelope)
        {
            if (envelope == null)
                return EventValidationStatus.RejectedInvalidMatchId;

            if (!string.Equals(envelope.MatchId, _expectedMatchId, StringComparison.Ordinal))
                return EventValidationStatus.RejectedInvalidMatchId;

            if (!_authorizedPlayerIds.Contains(envelope.SenderPlayerId))
                return EventValidationStatus.RejectedInvalidPlayerId;

            if (_lastSequenceBySender.TryGetValue(envelope.SenderPlayerId, out long lastSeq)
                && envelope.SequenceNumber <= lastSeq)
            {
                return EventValidationStatus.RejectedDuplicateOrStaleSequence;
            }

            _lastSequenceBySender[envelope.SenderPlayerId] = envelope.SequenceNumber;
            return EventValidationStatus.Accepted;
        }
    }
}
