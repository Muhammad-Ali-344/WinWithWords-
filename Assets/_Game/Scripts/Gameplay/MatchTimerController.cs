using System;

namespace WinWithWords.Gameplay
{
    /// <summary>
    /// Pure C# countdown timer driven by an authoritative monotonic timestamp in milliseconds.
    /// Completely independent from Unity UI and immune to device wall-clock tampering or pause drift.
    /// </summary>
    public sealed class MatchTimerController
    {
        public const int DefaultLowTimeThresholdMs = 3_000;

        private readonly int _lowTimeThresholdMs;
        private long _startTimeMs;
        private long _deadlineTimeMs;
        private int _durationMs;
        private bool _lowTimeWarningEmitted;
        private bool _expiredEmitted;

        public bool IsRunning { get; private set; }
        public int DurationMs => _durationMs;
        public int RemainingMs { get; private set; }
        public float NormalizedRemaining => _durationMs > 0 ? (float)RemainingMs / _durationMs : 0f;
        public int RemainingSecondsCeil => RemainingMs <= 0 ? 0 : (int)Math.Ceiling(RemainingMs / 1000.0);
        public bool IsInLowTimeWarning => IsRunning && RemainingMs > 0 && RemainingMs <= _lowTimeThresholdMs;

        public event Action<int, float> TimerUpdated;
        public event Action LowTimeWarningTriggered;
        public event Action TimerExpired;

        public MatchTimerController(int lowTimeThresholdMs = DefaultLowTimeThresholdMs)
        {
            if (lowTimeThresholdMs < 0)
                throw new ArgumentOutOfRangeException(nameof(lowTimeThresholdMs), "Cannot be negative.");

            _lowTimeThresholdMs = lowTimeThresholdMs;
        }

        public void StartWindow(long startTimeMs, long deadlineTimeMs)
        {
            if (deadlineTimeMs <= startTimeMs)
                throw new ArgumentException("Deadline must be strictly after start time.");

            _startTimeMs = startTimeMs;
            _deadlineTimeMs = deadlineTimeMs;
            _durationMs = (int)(deadlineTimeMs - startTimeMs);
            RemainingMs = _durationMs;
            IsRunning = true;
            _lowTimeWarningEmitted = false;
            _expiredEmitted = false;

            TimerUpdated?.Invoke(RemainingMs, NormalizedRemaining);
        }

        public void Stop()
        {
            IsRunning = false;
        }

        /// <summary>
        /// Advances timer evaluation to the authoritative current timestamp in milliseconds.
        /// Never goes backwards even if a stale timestamp is passed.
        /// </summary>
        public void Update(long currentServerTimeMs)
        {
            if (!IsRunning)
                return;

            long clampedNow = currentServerTimeMs < _startTimeMs ? _startTimeMs : currentServerTimeMs;
            long remaining = _deadlineTimeMs - clampedNow;
            int nextRemainingMs = remaining <= 0 ? 0 : (int)Math.Min(remaining, _durationMs);

            if (nextRemainingMs > RemainingMs)
                nextRemainingMs = RemainingMs;

            RemainingMs = nextRemainingMs;
            TimerUpdated?.Invoke(RemainingMs, NormalizedRemaining);

            if (!_lowTimeWarningEmitted && RemainingMs > 0 && RemainingMs <= _lowTimeThresholdMs)
            {
                _lowTimeWarningEmitted = true;
                LowTimeWarningTriggered?.Invoke();
            }

            if (!_expiredEmitted && RemainingMs <= 0)
            {
                _expiredEmitted = true;
                IsRunning = false;
                TimerExpired?.Invoke();
            }
        }
    }
}
