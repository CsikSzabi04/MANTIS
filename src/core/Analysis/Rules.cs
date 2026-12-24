// Szabálymotor (rules\*.json) és titokkereső. A titkok értéke sosem kerül a jelentésbe, csak kitakart részlet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public static class Code
    {
        /// <summary>A megjegyzések kitakarása szóközzel; a sorok és oszlopok helye nem változik.</summary>
        public static string Blank(SourceFile f)
        {
            string s = f.ReadAll().Replace("\r\n", "\n").Replace('\r', '\n'); bool hash = f.Ext == ".py" || f.Ext == ".pyw" || f.Ext == ".rb" || f.Ext == ".sh" || f.Ext == ".ps1" || f.Ext == ".yml" || f.Ext == ".yaml" || f.Ext == ".toml", py = f.Ext.StartsWith(".py"), markup = f.Ext == ".html" || f.Ext == ".htm" || f.Ext == ".vue" || f.Ext == ".svelte" || f.Ext == ".cshtml" || f.Ext == ".razor", cs = f.Ext == ".cs", js = f.Ext.StartsWith(".js") || f.Ext.StartsWith(".ts") || f.Ext == ".mjs" || f.Ext == ".cjs";
            if (f.Ext == ".json" || f.Ext == ".md" || f.Ext == ".txt" || f.Name.StartsWith(".env") || f.Ext == ".ini") return s; char[] o = s.ToCharArray(); int n = s.Length; char prev = '\n';
            for (int i = 0; i < n; i++)
            {
                char c = s[i];
                if (markup && c == '<' && i + 3 < n && s[i + 1] == '!' && s[i + 2] == '-') { int e = s.IndexOf("-->", i, StringComparison.Ordinal); i = Wipe(o, i, e < 0 ? n : e + 3) - 1; continue; }
                if (hash && c == '#' && (i == 0 || s[i - 1] != '$' && s[i - 1] != '{')) { int e = s.IndexOf('\n', i); i = Wipe(o, i, e < 0 ? n : e) - 1; continue; }
                if (!hash && c == '/' && i + 1 < n && s[i + 1] == '/' && !(markup && prev == ':')) { int e = s.IndexOf('\n', i); i = Wipe(o, i, e < 0 ? n : e) - 1; continue; }
                if (!hash && c == '/' && i + 1 < n && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = Wipe(o, i, e < 0 ? n : e + 2) - 1; continue; }
                if (py && (c == '"' || c == '\'') && i + 2 < n && s[i + 1] == c && s[i + 2] == c) { int e = s.IndexOf(new string(c, 3), i + 3, StringComparison.Ordinal); e = e < 0 ? n : e + 3; if (prev == '\n' || prev == ':') Wipe(o, i, e); i = e - 1; prev = 'x'; continue; }
                if (js && c == '/' && "(,=:[!&|?{};\n".IndexOf(prev) >= 0) { bool cls = false; int k = i + 1; for (; k < n && s[k] != '\n'; k++) { if (s[k] == '\\') k++; else if (s[k] == '[') cls = true; else if (s[k] == ']') cls = false; else if (s[k] == '/' && !cls) break; } if (k < n && s[k] == '/') { i = k; prev = 'x'; continue; } }
                if (c == '"' || c == '\'' && !(markup) || c == '`' && js)
                {
                    bool verb = cs && c == '"' && i > 0 && (s[i - 1] == '@' || i > 1 && s[i - 2] == '@'); int k = i + 1; for (; k < n; k++) { if (s[k] == '\\' && !verb) { k++; continue; } if (s[k] == c) { if (verb && k + 1 < n && s[k + 1] == '"') { k++; continue; } break; } if (s[k] == '\n' && c != '`' && !verb) break; } i = Math.Min(k, n - 1); prev = 'x'; continue;
                }
                if (c == '\n') { if (prev != ':' ) prev = '\n'; } else if (!char.IsWhiteSpace(c)) prev = c;
            }
            return new string(o);
        }
        static int Wipe(char[] o, int a, int b) { for (int i = a; i < b; i++) if (o[i] != '\n') o[i] = ' '; return b; }
    }

    class Rule { public string Id, Title, Detail, Fix, Ref; public Severity Sev; public Category Cat; public Confidence Conf; public HashSet<string> Ext; public Regex Rx, Unless, FileNeeds, FileUnless; public bool Raw; }

    public class RuleModule : IScanModule
    {
        public string Id { get { return "rules"; } } public string Name { get { return "Biztonsági szabályok"; } } const int PerFile = 5;
        static Regex Rx(object o, string k) { string s = Json.Str(o, k); return s.Length == 0 ? null : new Regex(s, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); }
        static List<Rule> Load(string dir)
        {
            List<Rule> l = new List<Rule>(); if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("Hiányzik a szabályok mappája: " + dir);
            foreach (string f in Directory.GetFiles(dir, "*.json")) foreach (object o in Json.List(Json.Parse(Json.Relax(File.ReadAllText(f))), "rules"))
                try { Rule r = new Rule { Id = Json.Str(o, "id"), Title = Json.Str(o, "title"), Detail = Json.Str(o, "detail"), Fix = Json.Str(o, "fix"), Ref = Json.Str(o, "ref"), Rx = Rx(o, "match"), Unless = Rx(o, "unless"), FileNeeds = Rx(o, "fileNeeds"), FileUnless = Rx(o, "fileUnless"), Raw = Json.Str(o, "raw") == "True", Sev = (Severity)Enum.Parse(typeof(Severity), Json.Str(o, "severity"), true), Cat = Json.Str(o, "category").Length > 0 ? (Category)Enum.Parse(typeof(Category), Json.Str(o, "category"), true) : Category.Security, Conf = Json.Str(o, "confidence").Length > 0 ? (Confidence)Enum.Parse(typeof(Confidence), Json.Str(o, "confidence"), true) : Confidence.Medium }; r.Ext = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (object e in Json.List(o, "ext")) r.Ext.Add(Convert.ToString(e)); l.Add(r); }
                catch (Exception ex) { throw new InvalidDataException("Hibás szabály: " + Path.GetFileName(f) + " / " + Json.Str(o, "id") + ": " + ex.Message); }
            return l;
        }
        public string Run(ScanContext c)
        {
            List<Rule> rules = Load(c.Options.RulesDir); int n = 0;
            foreach (SourceFile f in c.Files.All)
            {
                if (!f.Text || f.Minified) continue; List<Rule> use = rules.FindAll(delegate (Rule r) { return r.Ext.Contains(f.Ext) || r.Ext.Contains(f.Name); }); if (use.Count == 0) continue; c.Check(); n++; HashSet<string> cov; if (!c.Covered.TryGetValue(f.Rel, out cov)) cov = null; string text = c.Code(f); string[] code = text.Split('\n'), raw = f.Lines(); bool test = FileSet.IsTest(f.Rel);
                foreach (Rule r in use)
                    try
                    {
                        if (cov != null && cov.Contains(r.Id)) continue; if (r.FileNeeds != null && !r.FileNeeds.IsMatch(text) || r.FileUnless != null && r.FileUnless.IsMatch(text)) continue; string[] src = r.Raw ? raw : code; int hits = 0; Finding last = null;
                        for (int i = 0; i < src.Length; i++)
                        {
                            string l = src[i]; if (l.Length == 0 || l.Length > 2000 || !r.Rx.IsMatch(l) || r.Unless != null && r.Unless.IsMatch(l) || raw[i].Contains("mantis-ignore")) continue; if (++hits > PerFile) { last.Count++; continue; }
                            last = new Finding { RuleId = r.Id, Severity = !test || r.Sev <= Severity.Low ? r.Sev : r.Cat == Category.Security ? Severity.Low : r.Sev - 1, Category = r.Cat, Confidence = test ? Confidence.Low : r.Conf, Title = r.Title, Detail = r.Detail, Fix = r.Fix, Reference = r.Ref, File = f.Rel, Line = i + 1, Snippet = SecretModule.MaskLine(Util.Trunc(raw[i].Trim(), 200)) }; c.Add(last);
                        }
                    }
                    catch (RegexMatchTimeoutException) { }
                f.Release();
            }
            return rules.Count + " szabály, " + n + " fájl";
        }
    }

    public class SecretHit { public string Name, Value; public Severity Sev; }

    public class SecretModule : IScanModule
    {
        public string Id { get { return "secrets"; } } public string Name { get { return "Titkok"; } }
        class P { public string Name; public Regex Rx; public Severity Sev; public P(string n, string rx, Severity s) { Name = n; Rx = new Regex(rx, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); Sev = s; } }
        static readonly P[] Known = {
            new P("Privát kulcs", @"-----BEGIN (?:RSA |EC |OPENSSH |DSA |PGP )?PRIVATE KEY", Severity.Critical), new P("AWS hozzáférési kulcs", @"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b", Severity.Critical), new P("GitHub-token", @"\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{60,})", Severity.Critical),
            new P("Stripe éles kulcs", @"\b[sr]k_live_[A-Za-z0-9]{20,}", Severity.Critical), new P("Anthropic API-kulcs", @"\bsk-ant-[A-Za-z0-9_-]{30,}", Severity.Critical), new P("OpenAI API-kulcs", @"\bsk-(?:proj-)?[A-Za-z0-9_-]{40,}", Severity.Critical), new P("Slack-token", @"\bxox[abprs]-[A-Za-z0-9-]{20,}", Severity.Critical), new P("npm-token", @"\bnpm_[A-Za-z0-9]{36}\b", Severity.Critical),
            new P("Google API-kulcs", @"\bAIza[0-9A-Za-z_-]{35}\b", Severity.Medium), new P("Telegram bot-token", @"\b\d{8,10}:AA[A-Za-z0-9_-]{33}\b", Severity.High), new P("Discord webhook", @"discord(?:app)?\.com/api/webhooks/\d+/[\w-]{50,}", Severity.High), new P("Jelszó adatbázis-címben", @"\b(?:postgres(?:ql)?|mysql|mongodb(?:\+srv)?|redis|amqp)://[^:\s/'""]+:[^@\s'""$<{]{3,}@(?!localhost|127\.)", Severity.Critical) };
        static readonly Regex Jwt = new Regex(@"\beyJ[A-Za-z0-9_-]{10,}\.(eyJ[A-Za-z0-9_-]{10,})\.[A-Za-z0-9_-]{20,}", RegexOptions.None, TimeSpan.FromMilliseconds(200));
        static readonly Regex Generic = new Regex(@"(?i)\b[\w.-]*(password|passwd|pwd|secret|api[_-]?key|access[_-]?token|auth[_-]?token|private[_-]?key|client[_-]?secret)[\w-]*['""]?\s*(?::|=|=>|:=)\s*['""]([^'""\s]{8,})['""]", RegexOptions.None, TimeSpan.FromMilliseconds(200));
        static readonly Regex Dummy = new Regex(@"(?i)(example|sample|dummy|placeholder|changeme|change[_-]?me|your[_-]|xxx|\*\*\*|<.*>|\$\{|\{\{|process\.env|os\.environ|getenv|test1234|lorem|todo|password|jelszo|secret$|^[a-z]+([._-][a-z]+)*$|^/|^https?://[^@]*$)", RegexOptions.None, TimeSpan.FromMilliseconds(200));

        /// <summary>Nyilvánvaló helyőrző a jelszó helyén (dokumentáció, minta).</summary>
        static readonly Regex Fake = new Regex(@"(?i)EXAMPLE|x{6}|user:pass|:(password|postgres|jelsz[oó]|pass(word)?123|secret|change[_-]?(me|this)|your[\w-]*|my[_-]?pass\w*|placeholder|replace[\w-]*|dummy|helyorzo|\*+|\.{3})@|0{8}|1234567|abcdef0123");
        /// <summary>Az idézőjel egy korábbi szöveget zár be, tehát ami utána jön, kód, nem érték.</summary>
        static bool Closing(string l, int q) { int n = 0; for (int i = 0; i < q; i++) { if (l[i] == '\\') { i++; continue; } if (l[i] == l[q]) n++; } return n % 2 == 1; }
        public static string Mask(string v) { return v.Length <= 8 ? "••••" : v.Substring(0, 4) + "••••••(" + v.Length + " karakter)"; }
        public static string MaskLine(string l)
        {
            try { foreach (P p in Known) l = p.Rx.Replace(l, delegate (Match m) { return Mask(m.Value); }); l = Jwt.Replace(l, delegate (Match m) { return Mask(m.Value); }); return Generic.Replace(l, delegate (Match m) { return m.Value.Replace(m.Groups[2].Value, Mask(m.Groups[2].Value)); }); } catch (RegexMatchTimeoutException) { return "(kitakarva)"; }
        }
        /// <summary>Mint a MaskLine, de a titokból semmi sem marad. Az összefűzött értéket (${…}) nem bántja, mert az nem titok, hanem kód.</summary>
        public static string Strip(string l, string gap)
        {
            foreach (P p in Known) l = p.Rx.Replace(l, gap); l = Jwt.Replace(l, gap); return Generic.Replace(l, delegate (Match m) { string v = m.Groups[2].Value; return v.Contains("${") || v[0] == '{' || v[0] == '%' ? m.Value : m.Value.Replace(v, gap); });
        }
        /// <summary>Az első ismert formájú titok egy szövegben; a nyilvánvaló minták és a nyilvános (anon) kulcsok kimaradnak.</summary>
        public static SecretHit Detect(string t)
        {
            try
            {
                foreach (P p in Known) foreach (Match m in p.Rx.Matches(t)) { if (Fake.IsMatch(m.Value)) continue; string v = m.Value; if (p.Name == "Privát kulcs") { int e = t.IndexOf("-----END", m.Index, StringComparison.Ordinal); if (e - m.Index < 100) continue; v = t.Substring(m.Index, Math.Min(200, e - m.Index)); } return new SecretHit { Name = p.Name, Value = v, Sev = p.Sev }; }
                foreach (Match j in Jwt.Matches(t)) if (Payload(j).Contains("service_role")) return new SecretHit { Name = "Supabase service_role kulcs", Value = j.Value, Sev = Severity.Critical };
            }
            catch (RegexMatchTimeoutException) { }
            return null;
        }
        static string Payload(Match j) { try { string b = j.Groups[1].Value.Replace('-', '+').Replace('_', '/'); return Encoding.UTF8.GetString(Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '='))); } catch { return ""; } }
        public static double Entropy(string s) { Dictionary<char, int> d = new Dictionary<char, int>(); foreach (char c in s) { int n; d.TryGetValue(c, out n); d[c] = n + 1; } double e = 0; foreach (int n in d.Values) { double p = (double)n / s.Length; e -= p * Math.Log(p, 2); } return e; }

        public string Run(ScanContext c)
        {
            int n = 0; GitIndex git = c.Files.Git; string ign = ""; SourceFile gi = c.Files.Get(".gitignore"); if (gi != null) ign = "\n" + gi.ReadAll().Replace("\r", "") + "\n";
            foreach (SourceFile f in c.Files.All)
            {
                string nm = f.Name.ToLowerInvariant(); if (!f.Text || f.Minified) continue; bool env = nm.StartsWith(".env") && !Regex.IsMatch(nm, "example|sample|template|dist"); c.Check(); n++;
                if (env)
                {
                    int vars = 0; foreach (string l in f.Lines()) if (Regex.IsMatch(l, @"^\s*(export\s+)?\w*(KEY|SECRET|TOKEN|PASS|PWD|DATABASE_URL)\w*\s*=\s*['""]?[^\s'""]{6,}", RegexOptions.IgnoreCase)) vars++;
                    if (vars == 0) continue; bool tr = git.Tracked.Contains(f.Rel), covered = Regex.IsMatch(ign, @"\n/?(\*\*/)?(\.env(\*|\..*)?|\*\.env|" + Regex.Escape(f.Rel) + ")\\s*\n");
                    if (tr) Add(c, f, 0, "secret.env-tracked", Severity.Critical, "A(z) " + f.Name + " a git-tárolóban van", vars + " titoknak látszó változó került verziókövetés alá, így a tároló minden másolatában benne van.", "Vedd ki (git rm --cached " + f.Rel + "), tedd a .gitignore-ba, és cseréld le az összes érintett kulcsot.", "", Confidence.High);
                    else if (git.IsRepo && !covered) Add(c, f, 0, "secret.env-not-ignored", Severity.High, "A(z) " + f.Name + " nincs a .gitignore-ban", vars + " titoknak látszó változó egyetlen „git add .” után bekerülne a tárolóba.", "Vedd fel a .env* mintát a .gitignore fájlba.", "", Confidence.Medium);
                    continue;
                }
                if (nm.EndsWith(".lock") || nm == "package-lock.json" || nm == "pnpm-lock.yaml") continue; string[] ls = f.Lines(); bool test = FileSet.IsTest(f.Rel) || f.Ext == ".md";
                for (int i = 0; i < ls.Length; i++)
                {
                    string l = ls[i]; if (l.Length < 12 || l.Length > 5000 || l.Contains("mantis-ignore")) continue;
                    try
                    {
                        bool hit = false; foreach (P p in Known) { Match m = p.Rx.Match(l); if (!m.Success || Fake.IsMatch(m.Value)) continue; hit = true; Add(c, f, i + 1, "secret.known", test ? Severity.Medium : p.Sev, p.Name + " a forráskódban", "Aki látja a kódot, használni tudja a kulcsot. A git-előzményekből törlés után is visszanyerhető.", "Vond vissza és cseréld le a kulcsot, az újat környezeti változóból olvasd.", l, test ? Confidence.Medium : Confidence.High); break; }
                        if (hit) continue; Match j = Jwt.Match(l);
                        if (j.Success) { string pl = ""; try { string b = j.Groups[1].Value.Replace('-', '+').Replace('_', '/'); pl = Encoding.UTF8.GetString(Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '='))); } catch { } if (pl.Contains("\"anon\"")) continue; bool sr = pl.Contains("service_role"); Add(c, f, i + 1, "secret.jwt", sr ? Severity.Critical : Severity.Medium, sr ? "Supabase service_role kulcs a kódban" : "Beégetett JWT", sr ? "Ez a kulcs megkerüli a sorszintű védelmet, teljes adatbázis-hozzáférést ad." : "Aláírt token áll a forrásban; lejáratig bárki használhatja.", "Cseréld le, és csak szerveroldali környezeti változóban tárold.", l, Confidence.High); continue; }
                        Match g = Generic.Match(l); if (g.Success && !test && !Closing(l, g.Groups[2].Index - 1) && FileSet.CodeExt.Contains(f.Ext) | f.Ext == ".json" | f.Ext == ".yml" | f.Ext == ".yaml" | f.Ext == ".config" && !Dummy.IsMatch(g.Groups[2].Value) && Entropy(g.Groups[2].Value) >= 2.8) Add(c, f, i + 1, "secret.generic", test ? Severity.Low : Severity.High, "Beégetett titoknak látszó érték", "A(z) „" + g.Groups[1].Value + "” nevű mező konkrét értéket kap a kódban.", "Olvasd környezeti változóból vagy titoktárból, a mostani értéket cseréld le.", l, Confidence.Medium);
                    }
                    catch (RegexMatchTimeoutException) { }
                }
                f.Release();
            }
            return n + " fájl";
        }
        static void Add(ScanContext c, SourceFile f, int line, string id, Severity s, string t, string d, string fix, string snip, Confidence conf) { c.Add(new Finding { RuleId = id, Category = Category.Secret, Severity = s, File = f.Rel, Line = line, Title = t, Detail = d, Fix = fix, Snippet = MaskLine(Util.Trunc(snip.Trim(), 200)), Confidence = conf }); }
    }
}
