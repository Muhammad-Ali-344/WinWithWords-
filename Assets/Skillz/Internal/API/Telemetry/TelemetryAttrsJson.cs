using System.Collections.Generic;
using System.Text;

namespace SkillzSDK.Internal.API
{
    /// <summary>
    /// Minimal JSON serializer for the SkillzCrossPlatform.LogTelemetry attribute
    /// dictionary. Avoids pulling in a JSON library dependency just for the bridge.
    /// Output is always a flat object: {"key":"value", ...} with strings only.
    /// </summary>
    internal static class TelemetryAttrsJson
    {
        /// <summary>
        /// Returns null if attrs is null or empty so the bridge can pass null
        /// through to native (where the JSON parser treats it as no attrs).
        /// </summary>
        public static string Serialize(IDictionary<string, string> attrs)
        {
            if (attrs == null || attrs.Count == 0)
            {
                return null;
            }
            var sb = new StringBuilder();
            sb.Append('{');
            bool first = true;
            foreach (var kv in attrs)
            {
                if (string.IsNullOrEmpty(kv.Key))
                {
                    continue;
                }
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(Escape(kv.Key)).Append("\":\"")
                    .Append(Escape(kv.Value ?? string.Empty)).Append('"');
            }
            sb.Append('}');
            return sb.ToString();
        }

        // JSON spec (RFC 8259 §7) requires all U+0000..U+001F control characters
        // to be escaped, plus reverse-solidus and quote. The previous chained
        // String.Replace approach only handled \n, \r, \t — it would emit invalid
        // JSON when a value contained \b, \f, or any other control char (e.g.
        // a stack-trace fragment with U+0008, a raw NUL byte from native, etc.).
        // Walk the string once and emit escapes per spec.
        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"':  sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            // Other control chars: \u00XX hex escape.
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
