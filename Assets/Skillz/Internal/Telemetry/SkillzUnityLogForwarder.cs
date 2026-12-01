using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkillzSDK.Telemetry
{
    /// <summary>
    /// Optional drop-in MonoBehaviour. Subscribes to Unity's global log stream
    /// (Application.logMessageReceived) and forwards qualifying entries to the
    /// Skillz telemetry pipeline via SkillzCrossPlatform.LogTelemetry.
    ///
    /// Usage: drag this script onto a persistent GameObject in your boot scene,
    /// configure the forwarding flags in the Inspector, and forget about it.
    /// Studios who already pipe logs to Sentry/Bugsnag/etc. can leave this
    /// inert (don't add the GameObject) — the SDK never auto-installs it.
    ///
    /// Defaults are conservative: errors only, warnings/info off, 30 logs/10s
    /// ceiling per script instance to bound burst volume even if the studio
    /// misconfigures. The fan-out also has its own native-side rate limit,
    /// so duplicate dropping is intentional defense in depth.
    ///
    /// Thread-safety: Application.logMessageReceived can fire from background
    /// threads (e.g., when studios call Debug.LogError from async/Task code).
    /// Unity main-thread-only APIs (Time.realtimeSinceStartup, SceneManager,
    /// JNI/DllImport calls behind LogTelemetry) cannot be touched from a
    /// background thread without crashing or attaching threads to the JVM.
    /// We therefore enqueue raw log entries onto a thread-safe ConcurrentQueue
    /// in OnLog (the only thread-safe step), and drain + dispatch them on the
    /// main thread inside Update().
    /// </summary>
    public class SkillzUnityLogForwarder : MonoBehaviour
    {
        [Header("Severity filtering")]
        [SerializeField] private bool forwardErrors = true;
        [SerializeField] private bool forwardWarnings = false;
        [SerializeField] private bool forwardInfo = false;

        [Header("Throttling")]
        [Tooltip("Max forwarded logs per 10-second window. 0 disables throttling.")]
        [SerializeField] private int maxLogsPer10Seconds = 30;

        [Header("Truncation")]
        [SerializeField] private int messageMaxChars = 1024;
        [SerializeField] private int stackMaxChars = 4096;

        // Cap the queue so a runaway burst from a background thread can't
        // exhaust memory before Update() drains it.
        private const int MaxPendingQueueDepth = 1024;

        private struct LogEntry
        {
            public string Message;
            public string StackTrace;
            public LogType Type;
        }

        private ConcurrentQueue<LogEntry> _pendingLogs;
        private Queue<float> _emitTimestamps;

        private void OnEnable()
        {
            _pendingLogs = new ConcurrentQueue<LogEntry>();
            _emitTimestamps = new Queue<float>(Mathf.Max(8, maxLogsPer10Seconds));
            Application.logMessageReceived += OnLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            _pendingLogs = null;
            _emitTimestamps = null;
        }

        // Called from any thread. Only thread-safe operations allowed here:
        // a ConcurrentQueue.Enqueue plus a count check. No Unity APIs.
        private void OnLog(string message, string stackTrace, LogType type)
        {
            var queue = _pendingLogs;
            if (queue == null)
            {
                return;
            }
            if (queue.Count >= MaxPendingQueueDepth)
            {
                // Drop on the floor instead of growing unbounded. The drop is
                // silent — by definition this only happens during a burst, and
                // we'd rather lose a few log lines than OOM the game.
                return;
            }
            queue.Enqueue(new LogEntry
            {
                Message = message,
                StackTrace = stackTrace,
                Type = type,
            });
        }

        // Main thread only — Unity guarantees Update() is on the main thread.
        // Drain at most a small batch per frame so we don't stall rendering
        // if a huge burst landed.
        private void Update()
        {
            var queue = _pendingLogs;
            if (queue == null) return;

            const int MaxDrainPerFrame = 16;
            for (int i = 0; i < MaxDrainPerFrame; i++)
            {
                if (!queue.TryDequeue(out var entry))
                {
                    break;
                }
                ProcessOnMainThread(entry);
            }
        }

        private void ProcessOnMainThread(LogEntry entry)
        {
            if (!ShouldForward(entry.Type)) return;
            if (!AllowEmit()) return;

            var attrs = new Dictionary<string, string>
            {
                { "level", entry.Type.ToString() },
                { "message", Truncate(entry.Message, messageMaxChars) },
                { "stack",   Truncate(entry.StackTrace, stackMaxChars) },
                { "scene",   SafeActiveSceneName() },
            };
            SkillzCrossPlatform.LogTelemetry("unity.log", attrs, SeverityFor(entry.Type));
        }

        private bool ShouldForward(LogType type)
        {
            switch (type)
            {
                case LogType.Exception:
                case LogType.Error:
                case LogType.Assert:
                    return forwardErrors;
                case LogType.Warning:
                    return forwardWarnings;
                case LogType.Log:
                    return forwardInfo;
            }
            return false;
        }

        private static string SeverityFor(LogType type)
        {
            switch (type)
            {
                case LogType.Exception:
                case LogType.Error:
                case LogType.Assert:
                    return "error";
                case LogType.Warning:
                    return "warn";
                default:
                    return "info";
            }
        }

        // Main thread only — uses Time.realtimeSinceStartup and a non-thread-safe Queue.
        private bool AllowEmit()
        {
            if (maxLogsPer10Seconds <= 0)
            {
                return true;
            }
            float now = Time.realtimeSinceStartup;
            float windowStart = now - 10f;
            while (_emitTimestamps.Count > 0 && _emitTimestamps.Peek() < windowStart)
            {
                _emitTimestamps.Dequeue();
            }
            if (_emitTimestamps.Count >= maxLogsPer10Seconds)
            {
                return false;
            }
            _emitTimestamps.Enqueue(now);
            return true;
        }

        private static string Truncate(string s, int maxChars)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (maxChars <= 0 || s.Length <= maxChars) return s;
            return s.Substring(0, maxChars);
        }

        // Main thread only — SceneManager APIs are not thread-safe.
        private static string SafeActiveSceneName()
        {
            try
            {
                return SceneManager.GetActiveScene().name ?? "(unknown)";
            }
            catch
            {
                return "(unknown)";
            }
        }
    }
}
