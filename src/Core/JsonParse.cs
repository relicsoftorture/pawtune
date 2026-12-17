// Minimal JSON reader (no external libraries). Objects become Dictionary<string,object>, arrays List<object>,
// numbers double, plus string, bool and null. Never throws: TryParse reports a message instead.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PawTune.Core
{
    public static class JsonParse
    {
        const int MaxDepth = 32;

        public static bool TryParse(string text, out object value, out string error)
        {
            value = null;
            if (string.IsNullOrEmpty(text)) { error = "empty input"; return false; }
            Reader r = new Reader(text);
            try
            {
                value = r.Value(0);
                r.SkipWs();
                if (r.Pos != text.Length) throw new FormatException("unexpected text after the value at " + r.Pos);
                error = null;
                return true;
            }
            catch (FormatException e) { value = null; error = e.Message; return false; }
        }

        sealed class Reader
        {
            readonly string s;
            public int Pos;
            public Reader(string text) { s = text; }

            public void SkipWs() { while (Pos < s.Length && char.IsWhiteSpace(s[Pos])) Pos++; }

            char Peek()
            {
                SkipWs();
                if (Pos >= s.Length) throw new FormatException("unexpected end of input");
                return s[Pos];
            }

            void Expect(char c)
            {
                if (Peek() != c) throw new FormatException("expected '" + c + "' at " + Pos);
                Pos++;
            }

            public object Value(int depth)
            {
                if (depth > MaxDepth) throw new FormatException("nesting deeper than " + MaxDepth);
                char c = Peek();
                if (c == '{') return Obj(depth);
                if (c == '[') return Arr(depth);
                if (c == '"') return Str();
                if (c == 't') { Literal("true"); return true; }
                if (c == 'f') { Literal("false"); return false; }
                if (c == 'n') { Literal("null"); return null; }
                return Num();
            }

            void Literal(string word)
            {
                if (string.CompareOrdinal(s, Pos, word, 0, word.Length) != 0) throw new FormatException("bad literal at " + Pos);
                Pos += word.Length;
            }

            object Num()
            {
                int start = Pos;
                while (Pos < s.Length && "+-0123456789.eE".IndexOf(s[Pos]) >= 0) Pos++;
                double d;
                if (Pos == start || !double.TryParse(s.Substring(start, Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    throw new FormatException("bad value at " + start);
                return d;
            }

            string Str()
            {
                Expect('"');
                StringBuilder b = new StringBuilder();
                while (true)
                {
                    if (Pos >= s.Length) throw new FormatException("unterminated string");
                    char c = s[Pos++];
                    if (c == '"') return b.ToString();
                    if (c != '\\') { b.Append(c); continue; }
                    if (Pos >= s.Length) throw new FormatException("unterminated escape");
                    char e = s[Pos++];
                    switch (e)
                    {
                        case '"': b.Append('"'); break;
                        case '\\': b.Append('\\'); break;
                        case '/': b.Append('/'); break;
                        case 'n': b.Append('\n'); break;
                        case 'r': b.Append('\r'); break;
                        case 't': b.Append('\t'); break;
                        case 'b': b.Append('\b'); break;
                        case 'f': b.Append('\f'); break;
                        case 'u':
                            int code;
                            if (Pos + 4 > s.Length || !int.TryParse(s.Substring(Pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw new FormatException("bad \\u escape at " + Pos);
                            b.Append((char)code);
                            Pos += 4;
                            break;
                        default: throw new FormatException("bad escape \\" + e);
                    }
                }
            }

            object Arr(int depth)
            {
                Expect('[');
                List<object> list = new List<object>();
                if (Peek() == ']') { Pos++; return list; }
                while (true)
                {
                    list.Add(Value(depth + 1));
                    char c = Peek();
                    Pos++;
                    if (c == ']') return list;
                    if (c != ',') throw new FormatException("expected ',' or ']' at " + (Pos - 1));
                }
            }

            object Obj(int depth)
            {
                Expect('{');
                Dictionary<string, object> map = new Dictionary<string, object>();
                if (Peek() == '}') { Pos++; return map; }
                while (true)
                {
                    if (Peek() != '"') throw new FormatException("expected a key at " + Pos);
                    string key = Str();
                    Expect(':');
                    map[key] = Value(depth + 1);
                    char c = Peek();
                    Pos++;
                    if (c == '}') return map;
                    if (c != ',') throw new FormatException("expected ',' or '}' at " + (Pos - 1));
                }
            }
        }
    }
}
