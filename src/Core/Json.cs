using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JamaatHush.Core
{
    // Small JSON reader/writer. Kept C# 5 compatible so the widget (csc v4) and the
    // test project can share the same core sources.
    public static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Val(s, ref i);
            return v;
        }

        public static Dictionary<string, object> ParseObject(string s)
        {
            if (string.IsNullOrEmpty(s)) return new Dictionary<string, object>();
            try
            {
                Dictionary<string, object> d = Parse(s) as Dictionary<string, object>;
                return d ?? new Dictionary<string, object>();
            }
            catch { return new Dictionary<string, object>(); }
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("json: end");
            char c = s[i];
            if (c == '{')
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i); i++; // ':'
                    d[k] = Val(s, ref i);
                    Ws(s, ref i);
                    if (i >= s.Length) throw new FormatException("json: object");
                    if (s[i++] == '}') return d;
                }
            }
            if (c == '[')
            {
                List<object> l = new List<object>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Val(s, ref i));
                    Ws(s, ref i);
                    if (i >= s.Length) throw new FormatException("json: array");
                    if (s[i++] == ']') return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == st) throw new FormatException("json: value");
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            i++; // opening quote
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("json: string");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("json: escape");
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
        }

        public static string Esc(string s)
        {
            if (s == null) s = "";
            StringBuilder sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string k)
        {
            object o;
            return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null;
        }

        public static string Str(Dictionary<string, object> d, string k, string def)
        {
            object o;
            if (d == null || !d.TryGetValue(k, out o) || o == null) return def;
            if (o is string) return (string)o;
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        public static double Num(Dictionary<string, object> d, string k, double def)
        {
            object o;
            if (d == null || !d.TryGetValue(k, out o) || o == null) return def;
            if (o is double) return (double)o;
            double v;
            if (o is string && double.TryParse((string)o, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        public static int Int(Dictionary<string, object> d, string k, int def)
        {
            double v = Num(d, k, double.NaN);
            if (double.IsNaN(v)) return def;
            return (int)Math.Round(v);
        }

        public static bool Bool(Dictionary<string, object> d, string k, bool def)
        {
            object o;
            if (d == null || !d.TryGetValue(k, out o) || o == null) return def;
            if (o is bool) return (bool)o;
            if (o is double) return (double)o != 0;
            return def;
        }

        // Serializes a parsed value (objects, arrays, strings, numbers, booleans, null).
        public static string Write(object v)
        {
            StringBuilder sb = new StringBuilder(256);
            WriteTo(sb, v);
            return sb.ToString();
        }

        static void WriteTo(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            string s = v as string;
            if (s != null) { sb.Append(Esc(s)); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double) { sb.Append(N((double)v)); return; }
            Dictionary<string, object> d = v as Dictionary<string, object>;
            if (d != null)
            {
                sb.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in d)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(Esc(kv.Key)).Append(':');
                    WriteTo(sb, kv.Value);
                }
                sb.Append('}');
                return;
            }
            List<object> l = v as List<object>;
            if (l != null)
            {
                sb.Append('[');
                for (int i = 0; i < l.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteTo(sb, l[i]);
                }
                sb.Append(']');
                return;
            }
            sb.Append(Esc(Convert.ToString(v, CultureInfo.InvariantCulture)));
        }

        public static string N(double v)
        {
            return v.ToString("0.#####", CultureInfo.InvariantCulture);
        }
    }
}
