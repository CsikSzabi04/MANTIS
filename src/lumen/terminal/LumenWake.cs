// LUMEN AI – hívószó ("Hé Lumen") és igen/nem felismerés a felismert szövegből. Nincs függősége, ezért önállóan tesztelhető.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GlassTerm
{
    public static class WakeWord
    {
        // ékezetek nélküli, kisbetűs alakon keres; a "Lumen"-t a felismerő gyakran elrontja (Lumin, Lómen, Sialumin…), ezért a magánhangzók lazák
        static readonly Regex Rx = new Regex(@"(?<![a-z])(?:(?:hej|hey|hee|he|hi|hello|halo|szia|sia|szi|ok|oke|okay|a)[\s,.!?\-]*)?l[uo]u?m[aeiy]{1,2}n(?![a-z])", RegexOptions.None, TimeSpan.FromMilliseconds(100));

        // minden karakter egy karakter marad (az indexek egyeznek az eredeti szöveggel): é→e, ő→o, ü→u …
        public static string Strip(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                char l = char.ToLowerInvariant(c);
                if (l < 128) { sb.Append(l); continue; }
                string d = l.ToString().Normalize(NormalizationForm.FormD); sb.Append(d.Length > 0 && d[0] < 128 ? d[0] : l);
            }
            return sb.ToString();
        }

        static readonly string[] Greet = { "hej", "hey", "hee", "he", "hi", "hello", "halo", "szia", "sia", "szi", "ok", "oke", "okay", "na", "a" };

        static int Dist(string a, string b)
        {
            int[,] d = new int[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
        // a szöveg elején a felismerő gyakran elrontja / kettévágja a szót ("Hiilumin", "Szialó min", "Lu men"): a szóközök nélküli betűsoron, a szöveg elejéhez horgonyozva
        // köszönés + "lumen" közeli alakját keressük (köszönés mellett 2, anélkül 1 betűs eltérést engedünk)
        static int HeadMatch(string letters, List<int> pos, string st)
        {
            int best = -1;
            for (int e = 4; e <= Math.Min(letters.Length, 14); e++)
                for (int s = 0; s <= e - 4; s++)
                {
                    string g = letters.Substring(0, s), n = letters.Substring(s, e - s); if (n.Length > 6) continue;
                    bool greetOk = s == 0; if (s > 0) foreach (string x in Greet) if (Dist(g, x) <= (x.Length >= 2 ? 1 : 0) && Math.Abs(g.Length - x.Length) <= 1) { greetOk = true; break; }
                    if (!greetOk) continue;
                    int endIdx = pos[e - 1] + 1; if (endIdx < st.Length && st[endIdx] >= 'a' && st[endIdx] <= 'z') continue;       // szóhatár kell ("Lumenek", "lumen"+"mennyi" nem hívószó)
                    if (Dist(n, "lumen") <= (s > 0 ? 2 : 1) && n[0] == 'l' && n.Length >= 4) best = e;       // a leghosszabb érvényes illeszkedés nyer
                }
            return best;
        }

        // true, ha a szöveg tartalmazza a hívószót (a mondat elején); rest = ami utána következik (ez már maga a kérés lehet)
        public static bool Find(string text, out string rest)
        {
            rest = ""; if (string.IsNullOrEmpty(text)) return false;
            try
            {
                string st = Strip(text); int end = -1;
                Match m = Rx.Match(st); if (m.Success) { if (m.Index > 16) return false; end = m.Index + m.Length; }       // a hívószó a mondat elején áll ("Hé Lumen, …"), nem középen
                else
                {
                    // csak a betűk, az eredeti szövegbeli helyükkel (az első ~40 karakterben)
                    StringBuilder j = new StringBuilder(); List<int> pos = new List<int>();
                    for (int i = 0; i < st.Length && i < 40; i++) if (st[i] >= 'a' && st[i] <= 'z') { j.Append(st[i]); pos.Add(i); }
                    int hl = HeadMatch(j.ToString(), pos, st); if (hl < 0) return false;
                    end = pos[hl - 1] + 1;
                    if (end < st.Length && st[end] >= 'a' && st[end] <= 'z') return false;       // szóhatár kell ("Lumenek" nem hívószó)
                }
                rest = end < text.Length ? text.Substring(end).TrimStart(' ', ',', '.', '!', '?', ':', ';', '-', '–', '—') : ""; return true;
            }
            catch { return false; }
        }
    }
    public static class YesNo
    {
        static readonly HashSet<string> Yes = new HashSet<string> { "igen", "jo", "jovan", "rendben", "oke", "okay", "ok", "mehet", "johet", "engedelyezem", "engedelyezd", "engedelyezek", "enged", "csinald", "futtasd", "persze", "termeszetesen", "ja", "klar", "genau", "mach", "naturlich", "yes", "yeah", "yep", "sure", "go", "proceed", "allow", "please" };
        static readonly HashSet<string> No = new HashSet<string> { "nem", "ne", "megsem", "elutasitom", "elutasit", "tilos", "tiltom", "stop", "allj", "alljon", "hagyd", "nein", "no", "nope", "dont", "cancel", "abort", "abbrechen", "lass" };

        // 1 = igen, 0 = nem, -1 = nem egyértelmű. Rövid válasz kell (legfeljebb 7 szó); ha nemleges szó is van, az győz ("igen, de ne").
        public static int Classify(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            string[] tok = Regex.Split(WakeWord.Strip(text), @"[^a-z]+"); int n = 0; bool yes = false, no = false;
            foreach (string t in tok) { if (t.Length == 0) continue; n++; if (No.Contains(t)) no = true; else if (Yes.Contains(t)) yes = true; }
            if (n == 0 || n > 7) return -1; if (no) return 0; return yes ? 1 : -1;
        }
    }
}
