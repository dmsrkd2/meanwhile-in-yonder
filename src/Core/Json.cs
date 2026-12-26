using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Meanwhile.Core
{
    /// Minimal JSON reader and writer so the core has no platform dependency.
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            object value = Value(text, ref i);
            Skip(text, ref i);
            if (i != text.Length) throw new FormatException("extra text at " + i);
            return value;
        }

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++;
        }

        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end");
            char c = s[i];
            if (c == '{')
            {
                var map = new Dictionary<string, object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return map; }
                while (true)
                {
                    Skip(s, ref i);
                    string key = Text(s, ref i);
                    Skip(s, ref i);
                    Expect(s, ref i, ':');
                    map[key] = Value(s, ref i);
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, '}');
                    return map;
                }
            }
            if (c == '[')
            {
                var list = new List<object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return list; }
                while (true)
                {
                    list.Add(Value(s, ref i));
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Expect(s, ref i, ']');
                    return list;
                }
            }
            if (c == '"') return Text(s, ref i);
            int from = i;
            while (i < s.Length && ",]} \t\r\n".IndexOf(s[i]) < 0) i++;
            string word = s.Substring(from, i - from);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            return double.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static void Expect(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c) throw new FormatException("expected '" + c + "' at " + i);
            i++;
        }

        static string Text(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var b = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("open string");
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                c = s[i++];
                if (c == 'u') { b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; }
                else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c);
            }
        }

        public static string Write(object value)
        {
            var b = new StringBuilder();
            Write(b, value);
            return b.ToString();
        }

        static void Write(StringBuilder b, object v)
        {
            var map = v as Dictionary<string, object>;
            var list = v as List<object>;
            if (v == null) b.Append("null");
            else if (map != null)
            {
                b.Append('{');
                bool first = true;
                foreach (var p in map)
                {
                    if (!first) b.Append(",\n");
                    first = false;
                    Write(b, p.Key);
                    b.Append(':');
                    Write(b, p.Value);
                }
                b.Append('}');
            }
            else if (list != null)
            {
                b.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) b.Append(',');
                    Write(b, list[i]);
                }
                b.Append(']');
            }
            else if (v is string)
            {
                b.Append('"');
                foreach (char c in (string)v)
                {
                    if (c == '"' || c == '\\') b.Append('\\').Append(c);
                    else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                    else b.Append(c);
                }
                b.Append('"');
            }
            else if (v is bool) b.Append((bool)v ? "true" : "false");
            else b.Append(Convert.ToDouble(v, CultureInfo.InvariantCulture).ToString("0.####", CultureInfo.InvariantCulture));
        }
    }

    /// Typed access to a parsed JSON object with defaults.
    public class Node
    {
        readonly Dictionary<string, object> map;

        public Node(object value)
        {
            map = value as Dictionary<string, object>;
            if (map == null) throw new FormatException("object expected");
        }

        public bool Has(string key) { return map.ContainsKey(key) && map[key] != null; }
        public IEnumerable<string> Keys { get { return map.Keys; } }
        public object Raw(string key) { return Has(key) ? map[key] : null; }
        public double Num(string key, double fallback = 0) { return Has(key) && map[key] is double ? (double)map[key] : fallback; }
        public int Int(string key, int fallback = 0) { return (int)Math.Round(Num(key, fallback)); }
        public bool Flag(string key, bool fallback = false) { return Has(key) && map[key] is bool ? (bool)map[key] : fallback; }
        public string Str(string key, string fallback = "") { return Has(key) && map[key] is string ? (string)map[key] : fallback; }
        public Node Sub(string key) { return Raw(key) is Dictionary<string, object> ? new Node(map[key]) : null; }
        public List<object> List(string key) { return Raw(key) as List<object> ?? new List<object>(); }

        public List<Node> Nodes(string key)
        {
            var found = new List<Node>();
            foreach (object o in List(key)) found.Add(new Node(o));
            return found;
        }

        public List<string> Strings(string key)
        {
            var found = new List<string>();
            foreach (object o in List(key)) found.Add((string)o);
            return found;
        }

        public double[] Numbers(string key) { return Numbers(Raw(key)); }

        public static double[] Numbers(object value)
        {
            var list = value as List<object> ?? new List<object>();
            var found = new double[list.Count];
            for (int i = 0; i < found.Length; i++) found[i] = (double)list[i];
            return found;
        }
    }
}
