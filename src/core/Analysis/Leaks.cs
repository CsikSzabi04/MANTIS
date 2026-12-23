// Szivárgás: kikerült .env-értékek, titkok a kiadott csomagban és a git-előzményekben, láthatatlan karakterek a kódban.
// A titok értéke sehol nem jelenik meg. A repó saját git-beállításait nem olvassa: azok programot indíthatnának.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public class LeakModule : IScanModule
    {
        public string Id { get { return "leaks"; } } public string Name { get { return "Szivárgás"; } }
        public static readonly Regex SecretName = new Regex(@"(SECRET|PASSWORD|PASSWD|_PASS$|PRIVATE|SERVICE_ROLE|TOKEN|API_?KEY|DATABASE_URL|_DSN$|CREDENTIAL|CONNECTION_STRING)", RegexOptions.IgnoreCase), PublicName = new Regex(@"(PUBLIC|PUBLISHABLE|ANON|^VITE_|^REACT_APP_|^EXPO_PUBLIC)", RegexOptions.IgnoreCase), ClientName = new Regex(@"^(VITE_|REACT_APP_|NEXT_PUBLIC_|NUXT_PUBLIC_|PUBLIC_|EXPO_PUBLIC_|GATSBY_)");
        static readonly string[] Outputs = { "dist", "build", "out", ".next/static", "public", "www", ".output/public", "storybook-static", "release" };
        class Env { public string Name, Value, File; public int Line; }
        static bool IsEnv(string n) { n = n.ToLowerInvariant(); return n.StartsWith(".env") && !Regex.IsMatch(n, "example|sample|template|dist"); }
        static List<Env> ReadEnv(string text, string file) { List<Env> l = new List<Env>(); string[] a = text.Replace("\r", "").Split('\n'); for (int i = 0; i < a.Length; i++) { Match m = Regex.Match(a[i], @"^\s*(?:export\s+)?([A-Za-z_]\w*)\s*=\s*(['""]?)(.*?)\2\s*(?:#.*)?$"); if (m.Success && m.Groups[3].Value.Length >= 8 && !Regex.IsMatch(m.Groups[3].Value, @"^(your|change|xxx|<|\$\{|https?://localhost|true|false|development|production)", RegexOptions.IgnoreCase)) l.Add(new Env { Name = m.Groups[1].Value, Value = m.Groups[3].Value, File = file, Line = i + 1 }); } return l; }

        public string Run(ScanContext c)
        {
            List<Env> env = new List<Env>(); foreach (SourceFile f in c.Files.All) if (IsEnv(f.Name)) { env.AddRange(ReadEnv(f.ReadAll(), f.Rel)); f.Release(); }
            foreach (Env e in env) if (ClientName.IsMatch(e.Name)) { SecretHit h = SecretModule.Detect(e.Value); if (h != null && h.Sev >= Severity.High || Regex.IsMatch(e.Name, "SERVICE_ROLE|SECRET|PRIVATE|PASSWORD", RegexOptions.IgnoreCase)) Add(c, "leak.client-env", Severity.Critical, "Titkos kulcs a böngészőnek szánt változóban: " + e.Name, "A(z) " + ClientName.Match(e.Name).Value + " kezdetű változók értékét a build beleírja a letölthető JavaScript-fájlokba, így ezt a kulcsot minden látogató kiolvashatja." + (h != null ? " Az érték típusa: " + h.Name + "." : ""), "Vedd le az előtagot, csak szerveroldali kódból olvasd, és cseréld le a kulcsot.", e.File, e.Line, Confidence.High); }
            List<Env> secret = env.FindAll(delegate (Env e) { return SecretName.IsMatch(e.Name) && !PublicName.IsMatch(e.Name) && e.Value.Length >= 12; }); int n = 0;
            foreach (SourceFile f in c.Files.All) { if (!f.Text || IsEnv(f.Name)) continue; c.Check(); n++; Hidden(c, f); if (secret.Count > 0) Values(c, f.ReadAll(), f.Rel, secret, false); f.Release(); }
            int o = Built(c, secret); string git; try { git = History(c, env); } catch (Cancelled) { throw; } catch (Exception ex) { git = "a git-előzmények nem olvashatók"; c.Project.Notes.Add("Git-előzmények: " + Util.Trunc(ex.Message, 160)); } return n + " fájl, " + o + " kiadott fájl; " + git;
        }
        static Finding Add(ScanContext c, string id, Severity s, string t, string d, string fix, string file, int line, Confidence cf) { Finding f = new Finding { RuleId = id, Category = Category.Secret, Severity = s, Title = t, Detail = d, Fix = fix, File = file, Line = line, Confidence = cf }; c.Add(f); return f; }
        static int LineAt(string t, int i) { int n = 1; for (int k = 0; k < i; k++) if (t[k] == '\n') n++; return n; }
        static void Values(ScanContext c, string t, string rel, List<Env> secret, bool built)
        {
            foreach (Env e in secret) { int i = t.IndexOf(e.Value, StringComparison.Ordinal); if (i < 0) continue; Finding f = Add(c, "leak.env-value", FileSet.IsTest(rel) && !built ? Severity.High : Severity.Critical, (built ? "A .env titka benne van a kiadott fájlban: " : "A .env titka a forráskódban is ott van: ") + e.Name, "A(z) " + e.File + " fájl " + e.Name + " változójának pontos értéke szerepel itt." + (built ? " Ezt a fájlt a látogató is letöltheti." : " Aki látja a kódot, ismeri a titkot."), "Cseréld le a kulcsot, és az értéket csak környezeti változóból olvasd.", rel, LineAt(t, i), Confidence.High); f.Trace.Add(new TraceStep { File = e.File, Line = e.Line, Code = e.Name + " = ••••", Note = "itt van megadva" }); f.Trace.Add(new TraceStep { File = rel, Line = f.Line, Code = "••••", Note = "ugyanez az érték itt is szerepel" }); }
        }
        // a vizsgálatból egyébként kihagyott kimeneti mappák: ezek kerülnek ki a világba
        static int Built(ScanContext c, List<Env> secret)
        {
            int n = 0, maps = 0; long bytes = 0; string map = ""; foreach (string o in Outputs) foreach (string b in Units(c, o))
                {
                    Stack<string> st = new Stack<string>(); st.Push(b); while (st.Count > 0 && n < 4000 && bytes < 200000000)
                    {
                        c.Check(); string d = st.Pop(); string[] fs, ds; try { fs = Directory.GetFiles(d); ds = Directory.GetDirectories(d); } catch { continue; } foreach (string x in ds) if (Path.GetFileName(x) != "node_modules" && (File.GetAttributes(x) & FileAttributes.ReparsePoint) == 0) st.Push(x);
                        foreach (string p in fs)
                        {
                            string ext = Path.GetExtension(p).ToLowerInvariant(), rel = FileSet.Rel(c.Files.Root, p); if (IsEnv(Path.GetFileName(p))) { Add(c, "leak.env-published", Severity.Critical, "A .env a kiadott mappában van", "Ez a mappa kerül a kiszolgálóra, így a fájl letölthető lehet.", "Töröld innen, és zárd ki a másolásból.", rel, 0, Confidence.High); continue; }
                            if (ext != ".js" && ext != ".mjs" && ext != ".css" && ext != ".html" && ext != ".map" && ext != ".json" && ext != ".txt") continue; FileInfo fi = new FileInfo(p); if (fi.Length > 12000000) continue; n++; bytes += fi.Length; if (c.Files.Has(rel)) continue; string t; try { t = File.ReadAllText(p); } catch { continue; }
                            if (ext == ".map") { if (t.IndexOf("\"sourcesContent\"", StringComparison.Ordinal) >= 0) { maps++; if (map.Length == 0) map = rel; } } Values(c, t, rel, secret, true); SecretHit h = SecretModule.Detect(t); if (h != null && h.Sev >= Severity.High) Add(c, "leak.built-secret", Severity.Critical, h.Name + " a kiadott fájlban", "A letölthető fájlban egy éles kulcsnak látszó érték van (" + SecretModule.Mask(h.Value) + ").", "Vond vissza a kulcsot, és a hívást tedd szerveroldalra.", rel, LineAt(t, Math.Max(0, t.IndexOf(h.Value, StringComparison.Ordinal))), Confidence.High);
                        }
                    }
                }
            if (maps > 0) Add(c, "leak.source-map", Severity.Low, "Az eredeti forráskód letölthető (" + maps + " source map)", "A .map fájlokból a teljes, megjegyzésekkel ellátott forráskód visszaállítható, ha ezek is felkerülnek a kiszolgálóra.", "Éles buildnél kapcsold ki a source mapet, vagy ne töltsd fel a .map fájlokat.", map, 0, Confidence.Medium); return n;
        }
        static IEnumerable<string> Units(ScanContext c, string o) { HashSet<string> s = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (ProjectUnit u in c.Project.Units) { string p = Path.Combine(c.Files.Root, (u.Dir.Length > 0 ? u.Dir + "/" : "").Replace('/', '\\') + o.Replace('/', '\\')); if (Directory.Exists(p) && s.Add(p)) yield return p; } }

        // ------------------------------------------------------------------ szabad szemmel nem látható karakterek
        static void Hidden(ScanContext c, SourceFile f)
        {
            if (!FileSet.CodeExt.Contains(f.Ext) && f.Ext != ".html" && f.Ext != ".yml" && f.Ext != ".yaml" && f.Name != "package.json") return; string t = f.ReadAll(); bool odd = false; foreach (char q in t) if (q >= '\u200B' && q <= '\u2069' && (q <= '\u200F' || q >= '\u202A' && q <= '\u202E' || q >= '\u2060') || q == '\u3164' || q == '\uFFA0' || q >= '\u0400' && q <= '\u04FF' || q >= '\u0370' && q <= '\u03FF') { odd = true; break; } if (!odd) return;
            string[] l = f.Lines(), bl = null; int bidi = 0, zero = 0, mix = 0; for (int i = 0; i < l.Length; i++) // bl: a megjegyzés nélküli sorok, fájlonként egyszer számolva (soronként újraszámolva négyzetes volt)
            {
                string s = l[i]; if (s.Length > 5000 || s.Contains("mantis-ignore")) continue; s = Regex.Replace(s, "[\u200B-\u200F\u202A-\u202E\u2060-\u2069]-[\u200B-\u200F\u202A-\u202E\u2060-\u2069]", "-"); // szűrőminta tartománya, nem rejtett szöveg
                if (bidi == 0 && Regex.IsMatch(s, "[\u202A-\u202E\u2066-\u2069]")) { bidi = i + 1; Finding x = Add(c, "code.bidi", Severity.High, "Láthatatlan irányváltó karakter a kódban", "Az irányváltó karakter miatt a szerkesztőben más sorrend látszik, mint amit a gép végrehajt („Trojan Source”). Így el lehet rejteni egy hátsó ajtót.", "Töröld a karaktert, és nézd meg, ki és mikor tette be.", f.Rel, i + 1, Confidence.High); x.Category = Category.Security; x.Snippet = Show(s); }
                if (zero == 0 && Regex.IsMatch(s, @"[A-Za-z0-9_$][\u200B-\u200D\u2060\u3164\uFFA0]+[A-Za-z0-9_$]|[\u3164\uFFA0]")) { zero = i + 1; Finding x = Add(c, "code.invisible", Severity.High, "Láthatatlan karakter egy névben", "Két egyformának látszó név valójában eltér, vagy egy láthatatlan nevű változó van a kódban. Ez rejtett hátsó ajtó jele is lehet.", "Írd újra a nevet kézzel, másolás nélkül.", f.Rel, i + 1, Confidence.High); x.Category = Category.Security; x.Snippet = Show(s); }
                if (mix == 0) { if (bl == null) bl = Code.Blank(f).Split('\n'); Match m = Regex.Match(i < bl.Length ? bl[i] : "",@"(?<![\w'""`])(?=\w*[A-Za-z])(?=\w*[\u0370-\u03FF\u0400-\u04FF])[A-Za-z_$\u0370-\u03FF\u0400-\u04FF][\w$]{2,}(?=\s*[(=.:;,)])"); if (m.Success && !Regex.IsMatch(m.Value, "[αβγδεθλμπσφωΔΣΩ]")) { mix = i + 1; Finding x = Add(c, "code.homoglyph", Severity.High, "Megtévesztő betű egy névben: " + Show(m.Value), "A név latin és azzal azonos kinézetű cirill vagy görög betűt kever, így másik függvényre vagy változóra mutat, mint aminek látszik.", "Írd újra a nevet kézzel.", f.Rel, i + 1, Confidence.High); x.Category = Category.Security; x.Snippet = Show(s); } }
            }
        }
        static string Show(string s) { return Util.Trunc(Regex.Replace(s.Trim(), "[\u200B-\u200F\u202A-\u202E\u2060-\u2069\u3164\uFFA0\u0370-\u03FF\u0400-\u04FF]", delegate (Match m) { return "[U+" + ((int)m.Value[0]).ToString("X4") + "]"; }), 200); }

        // ------------------------------------------------------------------ git-előzmények
        static byte[] Git(string exe, string dir, string args, string stdin, Func<Stream, byte[]> read)
        {
            ProcessStartInfo i = new ProcessStartInfo(exe, "--git-dir=\"" + dir + "\" " + args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = dir }; List<string> drop = new List<string>(); foreach (string k in i.EnvironmentVariables.Keys) if (k.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)) drop.Add(k); foreach (string k in drop) i.EnvironmentVariables.Remove(k);
            i.EnvironmentVariables["GIT_CONFIG_NOSYSTEM"] = "1"; i.EnvironmentVariables["GIT_CONFIG_GLOBAL"] = "NUL"; i.EnvironmentVariables["GIT_NO_LAZY_FETCH"] = "1"; i.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0"; i.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
            using (Process p = Process.Start(i)) { p.ErrorDataReceived += delegate { }; p.BeginErrorReadLine(); System.Threading.Tasks.Task w = System.Threading.Tasks.Task.Run(delegate { try { byte[] b = new UTF8Encoding(false).GetBytes(stdin); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.Close(); } catch { } }); byte[] r = read(p.StandardOutput.BaseStream); if (!p.WaitForExit(60000)) try { p.Kill(); } catch { } return r; }
        }
        static string GitText(string exe, string dir, string args, string stdin) { byte[] b = Git(exe, dir, args, stdin, delegate (Stream s) { MemoryStream m = new MemoryStream(); byte[] k = new byte[65536]; int n; while ((n = s.Read(k, 0, k.Length)) > 0 && m.Length < 100000000) m.Write(k, 0, n); return m.ToArray(); }); return Encoding.UTF8.GetString(b); }
        static string Common(string root)
        {
            string g = Path.Combine(root, ".git"); if (Directory.Exists(g)) return g; if (!File.Exists(g)) return null; string t = File.ReadAllText(g).Trim(); if (!t.StartsWith("gitdir:")) return null; string d = Path.GetFullPath(Path.Combine(root, t.Substring(7).Trim())), cd = Path.Combine(d, "commondir"); return File.Exists(cd) ? Path.GetFullPath(Path.Combine(d, File.ReadAllText(cd).Trim())) : d;
        }
        class Blob { public string Sha, Path; }
        static string History(ScanContext c, List<Env> env)
        {
            string g = Common(c.Files.Root); if (g == null || !Directory.Exists(Path.Combine(g, "objects"))) return "nincs git-tároló"; string exe = Tools.Find("git"); if (exe == null) { c.Project.Notes.Add("A git-előzmények átnézéséhez git kell."); return "git nincs telepítve"; }
            HashSet<string> tips = new HashSet<string>(); Action<string> take = delegate (string t) { foreach (Match m in Regex.Matches(t, @"(?m)^(?:[0-9a-f]{40} )?([0-9a-f]{40})\b")) if (m.Groups[1].Value.Trim('0').Length > 0) tips.Add(m.Groups[1].Value); }; foreach (string f in new string[] { "HEAD", "packed-refs", "ORIG_HEAD", "logs/HEAD", "logs/refs/stash" }) { string p = Path.Combine(g, f.Replace('/', '\\')); if (File.Exists(p)) take(File.ReadAllText(p)); } string rd = Path.Combine(g, "refs"); if (Directory.Exists(rd)) foreach (string f in Directory.GetFiles(rd, "*", SearchOption.AllDirectories)) take(File.ReadAllText(f)); if (tips.Count == 0) { if (Directory.Exists(Path.Combine(g, "reftable"))) { c.Project.Notes.Add("A git-előzményeket nem néztem át: a tároló új, reftable formátumú."); return "a git-előzmények formátuma nem támogatott"; } return "üres git-tároló"; }
            // tiszta, átmeneti git-mappa, amely csak olvassa a projekt objektumait: a projekt git-beállításai így nem érvényesülnek
            string tmp = Path.Combine(Path.GetTempPath(), "mantis-git-" + Guid.NewGuid().ToString("N")); try
            {
                Directory.CreateDirectory(Path.Combine(tmp, @"objects\info")); Directory.CreateDirectory(Path.Combine(tmp, "refs")); File.WriteAllText(Path.Combine(tmp, "HEAD"), "ref: refs/heads/x\n"); File.WriteAllText(Path.Combine(tmp, "config"), "[core]\n\trepositoryformatversion = 0\n\tbare = true\n"); if (File.Exists(Path.Combine(g, "shallow"))) File.Copy(Path.Combine(g, "shallow"), Path.Combine(tmp, "shallow")); File.WriteAllText(Path.Combine(tmp, @"objects\info\alternates"), Path.Combine(g, "objects").Replace('\\', '/') + "\n", new UTF8Encoding(false));
                string stdin = string.Join("\n", new List<string>(tips).ToArray()) + "\n"; c.Say("Git-előzmények bejárása"); List<Blob> bl = new List<Blob>(); foreach (string l in GitText(exe, tmp, "-c core.quotePath=false rev-list --objects --ignore-missing --stdin", stdin).Split('\n')) { if (l.Length < 42 || l[40] != ' ') continue; string p = l.Substring(41); if (Regex.IsMatch(p, @"(^|/)(node_modules|vendor|dist|build|\.next)/|\.(png|jpe?g|gif|webp|ico|woff2?|ttf|otf|mp[34]|wav|ogg|zip|pdf|exe|dll|lock|svg|psd|glb|bin)$|package-lock\.json$|pnpm-lock\.yaml$", RegexOptions.IgnoreCase)) continue; bl.Add(new Blob { Sha = l.Substring(0, 40), Path = p }); if (bl.Count >= 60000) { c.Project.Notes.Add("A git-előzményekből az első 60 000 fájlváltozatot néztem át."); break; } }
                Dictionary<string, string> hits = new Dictionary<string, string>(); List<object[]> found = new List<object[]>(); int seen = 0; StringBuilder ask = new StringBuilder(); foreach (Blob b in bl) ask.Append(b.Sha).Append('\n');
                Git(exe, tmp, "cat-file --batch", ask.ToString(), delegate (Stream s)
                {
                    BufferedStream r = new BufferedStream(s, 1 << 16); int k = 0; while (k < bl.Count)
                    {
                        c.Check(); StringBuilder h = new StringBuilder(); int q; while ((q = r.ReadByte()) >= 0 && q != '\n') h.Append((char)q); if (q < 0) break; string[] a = h.ToString().Split(' '); Blob b = bl[k++]; if (a.Length < 3) continue; int size = int.Parse(a[2]); byte[] d = new byte[Math.Min(size, 1500000)]; int got = 0; while (got < d.Length) { int z = r.Read(d, got, d.Length - got); if (z <= 0) break; got += z; } for (int left = size - d.Length + 1; left > 0; left--) if (r.ReadByte() < 0) break; if (a[1] != "blob" || size > 1500000 || Array.IndexOf(d, (byte)0, 0, Math.Min(d.Length, 4000)) >= 0) continue;
                        seen++; string t = Encoding.UTF8.GetString(d), nm = b.Path.Substring(b.Path.LastIndexOf('/') + 1); if (IsEnv(nm)) { foreach (Env e in ReadEnv(t, b.Path)) if (SecretName.IsMatch(e.Name) && !PublicName.IsMatch(e.Name) && hits.Count < 400 && !hits.ContainsKey(e.Value)) { hits[e.Value] = e.Name; found.Add(new object[] { b, e.Line, e.Name, e.Value, Severity.Critical, true }); } continue; }
                        SecretHit x = SecretModule.Detect(t); if (x != null && !hits.ContainsKey(x.Value) && hits.Count < 400) { hits[x.Value] = x.Name; found.Add(new object[] { b, LineAt(t, Math.Max(0, t.IndexOf(x.Value, StringComparison.Ordinal))), x.Name, x.Value, FileSet.IsTest(b.Path) || b.Path.EndsWith(".md") ? Severity.Medium : x.Sev, false }); }
                    }
                    return null;
                });
                int rep = 0; foreach (object[] f in found)
                {
                    if (rep >= 25) break; c.Check(); Blob b = (Blob)f[0]; string val = (string)f[3], name = (string)f[2]; SourceFile now = c.Files.Get(b.Path); bool still = now != null && now.ReadAll().Contains(val), live = env.Exists(delegate (Env e) { return e.Value == val; }); if (now != null) now.Release(); if (still && !(bool)f[5]) continue; if (still && c.Files.Git.Tracked.Contains(b.Path)) continue;
                    string[] log = GitText(exe, tmp, "log --ignore-missing --no-show-signature --no-ext-diff --no-textconv --format=%h;%ad --date=short --find-object=" + b.Sha + " --stdin", stdin).Trim().Split('\n'); string[] first = log[log.Length - 1].Split(';'); string cm = first.Length == 2 ? first[0] : "", when = first.Length == 2 ? first[1] : ""; rep++;
                    Finding x = Add(c, "leak.git-history", live ? Severity.Critical : (Severity)f[4] == Severity.Critical ? Severity.High : (Severity)f[4], "Titok a git-előzményekben: " + name, "A mostani fájlok között már nem látszik, de a git őrzi: " + b.Path + " " + f[1] + ". sor" + (cm.Length > 0 ? ", " + cm + " commit (" + when + ")" : "") + ". Aki a tárolót leklónozza, kiolvashatja." + (live ? " Ez a kulcs ma is ugyanaz a .env fájlodban, tehát élesben használható." : " Azt nem tudom, hogy a kulcs érvényes-e még."), "Cseréld le a kulcsot a szolgáltatónál: ez véd meg. Az előzmények átírása (git filter-repo) csak utána, kiegészítésként segít.", c.Files.Has(b.Path) ? b.Path : "", 0, live ? Confidence.High : Confidence.Medium);
                    x.Snippet = "git show " + (cm.Length > 0 ? cm : b.Sha.Substring(0, 10)) + ":" + b.Path; if (live) { Env e = env.Find(delegate (Env q) { return q.Value == val; }); x.Trace.Add(new TraceStep { File = b.Path, Line = (int)f[1], Code = name + " = ••••", Note = "commit: " + cm + ", " + when }); x.Trace.Add(new TraceStep { File = e.File, Line = e.Line, Code = e.Name + " = ••••", Note = "ma is ugyanez az érték" }); }
                }
                return seen + " régi fájlváltozat a git-előzményekből";
            }
            finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        }
    }
}
