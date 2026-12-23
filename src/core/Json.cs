// Kis JSON-segéd a beépített JavaScriptSerializer fölött (külső csomag nélkül), megjegyzéseket is tűrő olvasással.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace Mantis.Core
{
    public static class Json
    {
        static JavaScriptSerializer Ser() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 400 }; }
        public static object Parse(string s) { return Ser().DeserializeObject(s); }
        public static Dictionary<string, object> Obj(string s) { try { return Parse(s) as Dictionary<string, object>; } catch { return null; } }
        public static string Write(object o) { return Ser().Serialize(o); }

        public static object At(object o, params string[] path)
        {
            foreach (string k in path) { Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null || !d.TryGetValue(k, out o)) return null; }
            return o;
        }
        public static string Str(object o, params string[] path) { object v = At(o, path); return v == null || v is IDictionary || (v is IEnumerable && !(v is string)) ? "" : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); }
        public static Dictionary<string, object> Map(object o, params string[] path) { return At(o, path) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static List<object> List(object o, params string[] path) { List<object> l = new List<object>(); IEnumerable e = At(o, path) as IEnumerable; if (e != null && !(e is string) && !(e is IDictionary)) foreach (object x in e) l.Add(x); return l; }

        /// <summary>JSONC → JSON: megjegyzések és záró vesszők nélkül (tsconfig.json).</summary>
        public static string Relax(string s)
        {
            StringBuilder b = new StringBuilder(s.Length); bool str = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; if (str) { b.Append(c); if (c == '\\' && i + 1 < s.Length) b.Append(s[++i]); else if (c == '"') str = false; continue; }
                if (c == '"') { str = true; b.Append(c); continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; b.Append('\n'); continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 1; continue; }
                if (c == '}' || c == ']') { int k = b.Length - 1; while (k >= 0 && char.IsWhiteSpace(b[k])) k--; if (k >= 0 && b[k] == ',') b.Remove(k, 1); }
                b.Append(c);
            }
            return b.ToString();
        }

        /// <summary>Olvasható, behúzott kimenet a mentett jelentésekhez.</summary>
        public static string Pretty(string s)
        {
            StringBuilder b = new StringBuilder(s.Length * 2); int ind = 0; bool str = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; if (str) { b.Append(c); if (c == '\\' && i + 1 < s.Length) b.Append(s[++i]); else if (c == '"') str = false; continue; }
                if (c == '"') { str = true; b.Append(c); }
                else if (c == '{' || c == '[') { b.Append(c); if (i + 1 < s.Length && (s[i + 1] == '}' || s[i + 1] == ']')) { b.Append(s[++i]); continue; } ind++; b.Append('\n').Append(' ', ind * 2); }
                else if (c == '}' || c == ']') { ind--; b.Append('\n').Append(' ', Math.Max(0, ind) * 2).Append(c); }
                else if (c == ',') b.Append(c).Append('\n').Append(' ', ind * 2);
                else if (c == ':') b.Append(": ");
                else b.Append(c);
            }
            return b.ToString();
        }
    }
}
