using System.Collections.Generic;
using System.Text;

namespace PawTune.Core
{
    // Minimal JSON writer (no external libraries). Values passed to Obj/Arr are already serialized.
    public static class Json
    {
        public static string Str(string s)
        {
            if (s == null) return "null";
            StringBuilder b = new StringBuilder(s.Length + 2);
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                        else b.Append(c);
                        break;
                }
            }
            b.Append('"');
            return b.ToString();
        }

        public static string Obj(params string[] keyValuePairs)
        {
            StringBuilder b = new StringBuilder("{");
            for (int i = 0; i + 1 < keyValuePairs.Length; i += 2)
            {
                if (i > 0) b.Append(',');
                b.Append(Str(keyValuePairs[i])).Append(':').Append(keyValuePairs[i + 1]);
            }
            return b.Append('}').ToString();
        }

        public static string Arr(IEnumerable<string> items)
        {
            return "[" + string.Join(",", items) + "]";
        }
    }
}
