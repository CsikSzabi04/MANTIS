// Változatszámok összevetése (npm / PyPI / NuGet írásmód).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public class SemVer : IComparable<SemVer>
    {
        public int[] N = new int[4]; public string Pre = ""; public int Major { get { return N[0]; } } public int Minor { get { return N[1]; } }
        static readonly Regex Rx = new Regex(@"^[vV=\s]*(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?(.*)$", RegexOptions.Compiled);

        public static SemVer Parse(string s)
        {
            Match m = Rx.Match((s ?? "").Trim()); if (!m.Success) return null; SemVer v = new SemVer();
            for (int i = 0; i < 4; i++) { int x; if (m.Groups[i + 1].Success && int.TryParse(m.Groups[i + 1].Value, out x)) v.N[i] = x; }
            string t = m.Groups[5].Value; int plus = t.IndexOf('+'); if (plus >= 0) t = t.Substring(0, plus); t = t.Trim().TrimStart('-', '.'); if (t.StartsWith("post", StringComparison.OrdinalIgnoreCase)) t = ""; v.Pre = t; return v;
        }
        public int CompareTo(SemVer o)
        {
            if (o == null) return 1; for (int i = 0; i < 4; i++) if (N[i] != o.N[i]) return N[i].CompareTo(o.N[i]);
            if (Pre.Length == 0) return o.Pre.Length == 0 ? 0 : 1; if (o.Pre.Length == 0) return -1; return ComparePre(Pre, o.Pre);
        }
        static int ComparePre(string a, string b)
        {
            string[] x = a.Split('.'), y = b.Split('.');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                if (i >= x.Length) return -1; if (i >= y.Length) return 1; int p, q; bool pn = int.TryParse(x[i], out p), qn = int.TryParse(y[i], out q);
                int c = pn && qn ? p.CompareTo(q) : pn ? -1 : qn ? 1 : string.CompareOrdinal(x[i], y[i]); if (c != 0) return c;
            }
            return 0;
        }
        public static int Compare(string a, string b) { SemVer x = Parse(a), y = Parse(b); return x == null ? (y == null ? 0 : -1) : x.CompareTo(y); }

        /// <summary>Pontosan rögzített-e a kérés (nem tartomány).</summary>
        /// <summary>npm-tartomány (^, ~, >=, x, -, ||) megengedi-e a változatot. Ismeretlen formánál igaz.</summary>
        public static bool Satisfies(string ver, string range)
        {
            SemVer v = Parse(ver); if (v == null) return true; foreach (string alt in (range ?? "").Split(new string[] { "||" }, StringSplitOptions.None))
            {
                string a = alt.Trim(); Match h = Regex.Match(a, @"^(\S+)\s+-\s+(\S+)$"); if (h.Success) a = ">=" + h.Groups[1].Value + " <=" + h.Groups[2].Value; a = Regex.Replace(a, @"([<>=~^]+)\s+", "$1"); if (a.Length == 0 || a == "*" || a == "x" || a == "latest") return true; bool ok = true;
                foreach (string p in Regex.Split(a, @"\s+")) { Match m = Regex.Match(p, @"^(\^|~>?|>=|<=|>|<|=)?v?(\d+)(?:\.(\d+|[xX*]))?(?:\.(\d+|[xX*]))?([-+].*)?$"); if (!m.Success) return true; int[] n = new int[3]; int parts = 1; for (int i = 0; i < 3; i++) { int t; if (int.TryParse(m.Groups[2 + i].Value, out t)) { n[i] = t; parts = i + 1; } else break; } string op = m.Groups[1].Value; SemVer lo = Parse(n[0] + "." + n[1] + "." + n[2] + (m.Groups[5].Value.StartsWith("-") ? m.Groups[5].Value : "")); int c = v.CompareTo(lo);
                    if (op == ">=") ok &= c >= 0; else if (op == "<") ok &= c < 0; else if (op == ">") ok &= c > 0; else if (op == "<=") ok &= c <= 0 || parts < 3 && Same(v, n, parts); else if (op == "^") ok &= c >= 0 && Same(v, n, n[0] > 0 || parts == 1 ? 1 : n[1] > 0 || parts == 2 ? 2 : 3); else if (op.StartsWith("~")) ok &= c >= 0 && Same(v, n, Math.Min(2, parts)); else ok &= parts == 3 ? c == 0 : Same(v, n, parts); }
                if (ok) return true;
            }
            return false;
        }
        static bool Same(SemVer v, int[] n, int k) { for (int i = 0; i < k; i++) if (v.N[i] != n[i]) return false; return true; }
        public static bool IsExact(string req) { return Regex.IsMatch((req ?? "").Trim(), @"^(===?)?\s*v?\d+(\.\d+)*([-+.]?[0-9A-Za-z][-+.0-9A-Za-z]*)?$") && !Regex.IsMatch(req, @"(^|\.)[xX*]($|\.)"); }
        public static string Clean(string req) { return (req ?? "").Trim().TrimStart('=', 'v', ' '); }
        /// <summary>A tartomány alsó határa („^4.17.1” → 4.17.1) – becslés, ha nincs zárolófájl.</summary>
        public static string LowerBound(string req) { Match m = Regex.Match(req ?? "", @"\d+(\.\d+)*([-][0-9A-Za-z.]+)?"); return m.Success && !(req ?? "").TrimStart().StartsWith("<") ? m.Value : ""; }
    }
}
