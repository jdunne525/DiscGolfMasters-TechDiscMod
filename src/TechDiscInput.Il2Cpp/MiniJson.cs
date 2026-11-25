// The smallest JSON reader that is enough for the TechDisc API, and enough for it to be
// worth writing rather than depending on one.
//
// Why hand-rolled: the shipped game's IL2CPP metadata contains no System.Text.Json
// (grep global-metadata.dat for it: zero hits), and pulling a third-party JSON dll into
// an IL2CPP plugin domain is a second thing to break on every game update. The API's own
// responses are flat objects with at most one level of nesting (releaseState,
// flightNumbers) plus one array of strings, so a hundred lines of recursive descent
// covers them, and it is the same file the standalone reader compiles - so the parser the
// plugin uses is the one the tests run against real payloads.
//
// Numbers come back as double. Throw timestamps are epoch milliseconds (~1.7e12), well
// inside double's exact-integer range, so a timestamp survives the round trip and
// LongOf reads it back as an integer.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TechDiscInput
{
    public static class MiniJson
    {
        /// <summary>Parse a JSON object; null when the text is not an object (or is broken).</summary>
        public static Dictionary<string, object> ParseObject(string json) => Parse(json) as Dictionary<string, object>;

        /// <summary>Parse any JSON value; null when the text is broken (null literal included).</summary>
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var p = new Reader(json);
                p.SkipWhitespace();
                var v = p.Value();
                p.SkipWhitespace();
                return p.End ? v : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static bool TryDouble(Dictionary<string, object> o, string key, out double value)
        {
            value = 0;
            if (o == null || !o.TryGetValue(key, out var v) || v is not double d) return false;
            if (double.IsNaN(d) || double.IsInfinity(d)) return false;
            value = d;
            return true;
        }

        public static bool TryLong(Dictionary<string, object> o, string key, out long value)
        {
            value = 0;
            if (!TryDouble(o, key, out var d)) return false;
            if (d < long.MinValue || d > long.MaxValue) return false;
            value = (long)Math.Round(d);
            return true;
        }

        public static string Text(Dictionary<string, object> o, string key)
        {
            if (o == null) return null;
            o.TryGetValue(key, out var v);
            return v as string;
        }

        public static bool? Flag(Dictionary<string, object> o, string key)
        {
            if (o == null) return null;
            o.TryGetValue(key, out var v);
            return v is bool b ? b : (bool?)null;
        }

        public static Dictionary<string, object> Child(Dictionary<string, object> o, string key)
        {
            if (o == null) return null;
            o.TryGetValue(key, out var v);
            return v as Dictionary<string, object>;
        }

        public static List<string> TextList(Dictionary<string, object> o, string key)
        {
            var list = new List<string>();
            if (o == null || !o.TryGetValue(key, out var v)) return list;
            if (v is List<object> items)
                foreach (var i in items)
                    if (i is string s) list.Add(s);
            return list;
        }

        private sealed class Reader
        {
            private readonly string _s;
            private int _i;

            public Reader(string s) { _s = s; }

            public bool End => _i >= _s.Length;

            public void SkipWhitespace()
            {
                while (!End)
                {
                    var c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _i++;
                    else break;
                }
            }

            public object Value()
            {
                if (End) throw new FormatException("unexpected end of JSON");
                var c = _s[_i];
                switch (c)
                {
                    case '{': return Object();
                    case '[': return Array();
                    case '"': return String();
                    case 't': Literal("true"); return true;
                    case 'f': Literal("false"); return false;
                    case 'n': Literal("null"); return null;
                    default: return Number();
                }
            }

            private Dictionary<string, object> Object()
            {
                var o = new Dictionary<string, object>();
                Expect('{');
                SkipWhitespace();
                if (!End && _s[_i] == '}') { _i++; return o; }
                while (true)
                {
                    SkipWhitespace();
                    var key = String();
                    SkipWhitespace();
                    Expect(':');
                    SkipWhitespace();
                    o[key] = Value();
                    SkipWhitespace();
                    if (End) throw new FormatException("unterminated object");
                    var c = _s[_i++];
                    if (c == '}') return o;
                    if (c != ',') throw new FormatException("expected , or } in object");
                }
            }

            private List<object> Array()
            {
                var list = new List<object>();
                Expect('[');
                SkipWhitespace();
                if (!End && _s[_i] == ']') { _i++; return list; }
                while (true)
                {
                    SkipWhitespace();
                    list.Add(Value());
                    SkipWhitespace();
                    if (End) throw new FormatException("unterminated array");
                    var c = _s[_i++];
                    if (c == ']') return list;
                    if (c != ',') throw new FormatException("expected , or ] in array");
                }
            }

            private string String()
            {
                Expect('"');
                var sb = new System.Text.StringBuilder();
                while (true)
                {
                    if (End) throw new FormatException("unterminated string");
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw new FormatException("unterminated escape");
                    var e = _s[_i++];
                    switch (e)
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
                            if (_i + 4 > _s.Length) throw new FormatException("short \\u escape");
                            var code = int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            _i += 4;
                            sb.Append((char)code);
                            break;
                        default: throw new FormatException($"bad escape \\{e}");
                    }
                }
            }

            private double Number()
            {
                var start = _i;
                if (!End && (_s[_i] == '-' || _s[_i] == '+')) _i++;
                while (!End)
                {
                    var c = _s[_i];
                    if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '-' || c == '+') _i++;
                    else break;
                }
                var text = _s.Substring(start, _i - start);
                if (text.Length == 0) throw new FormatException("no number at this position");
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    throw new FormatException($"unreadable number '{text}'");
                return d;
            }

            private void Literal(string word)
            {
                if (_i + word.Length > _s.Length || _s.Substring(_i, word.Length) != word)
                    throw new FormatException($"expected {word}");
                _i += word.Length;
            }

            private void Expect(char c)
            {
                if (End || _s[_i] != c) throw new FormatException($"expected {c} at {_i}");
                _i++;
            }
        }
    }
}
