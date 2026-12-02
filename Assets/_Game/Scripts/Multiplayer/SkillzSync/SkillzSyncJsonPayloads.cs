using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WinWithWords.Core;

namespace WinWithWords.Multiplayer.SkillzSync
{
    /// <summary>
    /// Zero-dependency pure-C# JSON payload parser translating Skillz Sync Server Opcode 14
    /// ServerEvent payloads directly into WinWithWords.Core MatchEventEnvelope instances.
    /// </summary>
    public static class SkillzSyncJsonPayloads
    {
        public static MatchEventEnvelope DeserializeServerEvent(
            string matchId,
            long sequence,
            short eventTypeCode,
            int questionIndex,
            long serverTimeMs,
            string payloadJson)
        {
            var eventType = (MatchEventType)eventTypeCode;
            var root = MiniJson.Parse(payloadJson) as Dictionary<string, object>;
            object payload = null;

            switch (eventType)
            {
                case MatchEventType.MatchStarted:
                    payload = ParseMatchStarted(root);
                    break;
                case MatchEventType.QuestionStarted:
                    payload = ParseQuestionStarted(root, questionIndex);
                    break;
                case MatchEventType.QuestionCompleted:
                    payload = ParseQuestionCompleted(root, questionIndex);
                    break;
                case MatchEventType.ScoreUpdated:
                    payload = ParseScoreUpdated(root);
                    break;
                case MatchEventType.PlayerDisconnected:
                    payload = ParsePlayerDisconnected(root);
                    break;
                case MatchEventType.PlayerReconnected:
                    payload = ParsePlayerReconnected(root, questionIndex);
                    break;
                case MatchEventType.MatchCompleted:
                    payload = ParseMatchCompleted(root);
                    break;
                case MatchEventType.MatchTerminated:
                    payload = ParseMatchTerminated(root);
                    break;
            }

            string resolvedMatchId = string.IsNullOrWhiteSpace(matchId) ? "SYNC_MATCH" : matchId;
            return new MatchEventEnvelope(
                eventType,
                resolvedMatchId,
                "SERVER",
                questionIndex,
                sequence < 0 ? 0 : sequence,
                serverTimeMs,
                payload);
        }

        private static MatchStartedPayload ParseMatchStarted(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            int totalQuestions = GetInt(obj, "totalQuestions", 8);
            int questionDurationMs = GetInt(obj, "questionDurationMs", 10_000);
            int countdownDurationMs = GetInt(obj, "countdownDurationMs", 3_000);
            var players = new List<PlayerSummary>();

            if (obj.TryGetValue("players", out object rawPlayers) && rawPlayers is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Dictionary<string, object> p)
                    {
                        players.Add(new PlayerSummary(
                            GetString(p, "playerId", string.Empty),
                            GetString(p, "displayName", "Player"),
                            GetString(p, "avatarUrl", string.Empty)));
                    }
                }
            }

            return new MatchStartedPayload(totalQuestions, questionDurationMs, countdownDurationMs, players);
        }

        private static QuestionStartedPayload ParseQuestionStarted(Dictionary<string, object> obj, int fallbackIndex)
        {
            if (obj == null) return null;
            int qIndex = GetInt(obj, "questionIndex", fallbackIndex);
            string qId = GetString(obj, "questionId", $"Q{qIndex + 1}");
            string category = GetString(obj, "category", string.Empty);
            string difficulty = GetString(obj, "difficulty", string.Empty);
            string questionText = GetString(obj, "questionText", string.Empty);
            long startMs = GetLong(obj, "startServerTimeMs", 0L);
            long deadlineMs = GetLong(obj, "deadlineServerTimeMs", 0L);

            var options = new List<string>(4);
            if (obj.TryGetValue("options", out object rawOpts) && rawOpts is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                    options.Add(list[i]?.ToString() ?? string.Empty);
            }

            return new QuestionStartedPayload(qIndex, qId, category, difficulty, questionText, options, startMs, deadlineMs);
        }

        private static QuestionCompletedPayload ParseQuestionCompleted(Dictionary<string, object> obj, int fallbackIndex)
        {
            if (obj == null) return null;
            int qIndex = GetInt(obj, "questionIndex", fallbackIndex);
            int correctIdx = GetInt(obj, "correctAnswerIndex", 0);
            var results = new List<PlayerQuestionResult>();

            if (obj.TryGetValue("playerResults", out object rawResults) && rawResults is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Dictionary<string, object> r)
                    {
                        bool hasSelected = GetBool(r, "hasSelectedOption", false);
                        int selectedOpt = GetInt(r, "selectedOptionIndex", -1);
                        int? nullableOpt = hasSelected && selectedOpt >= 0 ? selectedOpt : (int?)null;

                        results.Add(new PlayerQuestionResult(
                            GetString(r, "playerId", string.Empty),
                            nullableOpt,
                            GetBool(r, "isCorrect", false),
                            GetInt(r, "pointsAwarded", 0),
                            GetInt(r, "remainingTimeMs", 0)));
                    }
                }
            }

            return new QuestionCompletedPayload(qIndex, correctIdx, results);
        }

        private static ScoreUpdatedPayload ParseScoreUpdated(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            return new ScoreUpdatedPayload(ParseScoreEntries(obj, "scores"));
        }

        private static PlayerDisconnectedPayload ParsePlayerDisconnected(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            return new PlayerDisconnectedPayload(
                GetString(obj, "disconnectedPlayerId", string.Empty),
                GetLong(obj, "graceDeadlineServerTimeMs", 0L));
        }

        private static PlayerReconnectedPayload ParsePlayerReconnected(Dictionary<string, object> obj, int fallbackIndex)
        {
            if (obj == null) return null;
            return new PlayerReconnectedPayload(
                GetString(obj, "reconnectedPlayerId", string.Empty),
                (MatchState)GetInt(obj, "resyncedState", 0),
                GetInt(obj, "currentQuestionIndex", fallbackIndex));
        }

        private static MatchCompletedPayload ParseMatchCompleted(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            return new MatchCompletedPayload(
                ParseScoreEntries(obj, "finalScores"),
                GetString(obj, "winnerPlayerId", string.Empty),
                GetBool(obj, "isTie", false));
        }

        private static MatchTerminatedPayload ParseMatchTerminated(Dictionary<string, object> obj)
        {
            if (obj == null) return null;
            return new MatchTerminatedPayload(
                GetString(obj, "reason", "Match terminated by server."),
                GetBool(obj, "shouldAbortSkillzMatch", true));
        }

        private static List<PlayerScoreEntry> ParseScoreEntries(Dictionary<string, object> obj, string key)
        {
            var scores = new List<PlayerScoreEntry>();
            if (obj != null && obj.TryGetValue(key, out object raw) && raw is List<object> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Dictionary<string, object> e)
                    {
                        scores.Add(new PlayerScoreEntry(
                            GetString(e, "playerId", string.Empty),
                            GetInt(e, "totalScore", 0),
                            GetInt(e, "correctCount", 0)));
                    }
                }
            }
            return scores;
        }

        private static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            return d != null && d.TryGetValue(key, out object v) && v != null ? v.ToString() : fallback;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l) return (int)l;
            if (v is double dbl) return (int)dbl;
            return int.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback;
        }

        private static long GetLong(Dictionary<string, object> d, string key, long fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is long l) return l;
            if (v is double dbl) return (long)dbl;
            return long.TryParse(v.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : fallback;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.TryGetValue(key, out object v) || v == null) return fallback;
            if (v is bool b) return b;
            return bool.TryParse(v.ToString(), out bool parsed) ? parsed : fallback;
        }

        private sealed class MiniJson
        {
            private readonly string _json;
            private int _pos;

            private MiniJson(string json)
            {
                _json = json;
                _pos = 0;
            }

            public static object Parse(string json)
            {
                if (string.IsNullOrWhiteSpace(json))
                    return null;

                var parser = new MiniJson(json);
                return parser.ParseValue();
            }

            private object ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _json.Length) return null;

                char c = _json[_pos];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't' && MatchLiteral("true")) return true;
                if (c == 'f' && MatchLiteral("false")) return false;
                if (c == 'n' && MatchLiteral("null")) return null;
                return ParseNumber();
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                _pos++; // '{'
                SkipWhitespace();
                if (_pos < _json.Length && _json[_pos] == '}')
                {
                    _pos++;
                    return dict;
                }

                while (_pos < _json.Length)
                {
                    SkipWhitespace();
                    string key = ParseString();
                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ':') _pos++;
                    object value = ParseValue();
                    if (key != null) dict[key] = value;

                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_pos < _json.Length && _json[_pos] == '}')
                    {
                        _pos++;
                        break;
                    }
                    break;
                }
                return dict;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _pos++; // '['
                SkipWhitespace();
                if (_pos < _json.Length && _json[_pos] == ']')
                {
                    _pos++;
                    return list;
                }

                while (_pos < _json.Length)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (_pos < _json.Length && _json[_pos] == ',')
                    {
                        _pos++;
                        continue;
                    }
                    if (_pos < _json.Length && _json[_pos] == ']')
                    {
                        _pos++;
                        break;
                    }
                    break;
                }
                return list;
            }

            private string ParseString()
            {
                if (_pos >= _json.Length || _json[_pos] != '"') return null;
                _pos++; // opening quote
                var sb = new StringBuilder();
                while (_pos < _json.Length)
                {
                    char c = _json[_pos++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && _pos < _json.Length)
                    {
                        char esc = _json[_pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (_pos + 4 <= _json.Length)
                                {
                                    string hex = _json.Substring(_pos, 4);
                                    if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                                        sb.Append((char)code);
                                    _pos += 4;
                                }
                                break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private object ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;
                if (_pos < _json.Length && _json[_pos] == '-') _pos++;
                while (_pos < _json.Length)
                {
                    char c = _json[_pos];
                    if (char.IsDigit(c)) { _pos++; continue; }
                    if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        isFloat = true;
                        _pos++;
                        continue;
                    }
                    break;
                }

                string token = _json.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                    return l;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return d;
                return 0L;
            }

            private bool MatchLiteral(string literal)
            {
                if (_pos + literal.Length > _json.Length) return false;
                for (int i = 0; i < literal.Length; i++)
                {
                    if (_json[_pos + i] != literal[i]) return false;
                }
                _pos += literal.Length;
                return true;
            }

            private void SkipWhitespace()
            {
                while (_pos < _json.Length && char.IsWhiteSpace(_json[_pos]))
                    _pos++;
            }
        }
    }
}
