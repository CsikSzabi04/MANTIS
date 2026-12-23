// Felesleges fájlok, nem használt és hiányzó csomagok. Csak jelez: a MANTIS soha nem töröl a projektből.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public class DeadFileModule : IScanModule
    {
        public string Id { get { return "dead"; } } public string Name { get { return "Felesleges fájlok"; } }
        static readonly Regex Old = new Regex(@"(\.(bak|old|orig|rej|swp|tmp|temp)$|~$|[ _.-](old|backup|copy|másolat|regi)(\(\d+\))?\.\w+$|( - másolat| - copy|\(\d+\))\.\w+$|^(thumbs\.db|\.ds_store|desktop\.ini|npm-debug\.log.*|yarn-error\.log)$)", RegexOptions.IgnoreCase);
        static readonly Regex Imp = new Regex(@"(?:\bfrom\s*|\bimport\s*\(?\s*|\brequire(?:\.resolve)?\(\s*)(['""`])([^'""`\n$]+)\1", RegexOptions.Compiled);
        static readonly Regex Framework = new Regex(@"(^|/)(pages|app|routes|api|middleware|migrations|plugins|layouts|scripts|bin|public|static|cypress|\.github|\.storybook)/|\.(config|setup|d|stories|worker)\.\w+$|(^|/)(index|main|server|app|setup|gulpfile|gruntfile|manage|wsgi|asgi|conftest|__init__|__main__|sw|service-worker|middleware|instrumentation|vite-env\.d|proxy)\.\w+$", RegexOptions.IgnoreCase);
        static readonly HashSet<string> Builtin = new HashSet<string>("assert async_hooks buffer child_process cluster console constants crypto dgram diagnostics_channel dns domain events fs http http2 https inspector module net os path perf_hooks process punycode querystring readline repl sea sqlite stream string_decoder sys test timers tls trace_events tty url util v8 vm wasi worker_threads zlib bun electron vscode".Split(' '));

        public string Run(ScanContext c)
        {
            Dictionary<string, List<SourceFile>> dup = new Dictionary<string, List<SourceFile>>(); StringBuilder corpus = new StringBuilder(); Dictionary<string, string> imports = new Dictionary<string, string>(); List<SourceFile> cand = new List<SourceFile>(); long waste = 0; int k = 0;
            foreach (SourceFile f in c.Files.All)
            {
                if ((++k & 63) == 0) c.Check(); bool test = FileSet.IsTest(f.Rel);
                if (Old.IsMatch(f.Name)) { waste += f.Size; Add(c, f, "dead.leftover", Severity.Low, "Ottfelejtett vagy ideiglenes fájl", "A neve alapján mentés, másolat vagy rendszer-maradék (" + Util.Size(f.Size) + ").", "Ha már nem kell, töröld; a régi változatokat a git őrzi.", Confidence.Medium); continue; }
                if (f.Ext == ".log" && f.Size > 0) { waste += f.Size; Add(c, f, "dead.log", Severity.Low, "Naplófájl a projektben", Util.Size(f.Size) + " méretű napló; érzékeny adatot is tartalmazhat.", "Töröld, és vedd fel a *.log mintát a .gitignore-ba.", Confidence.Medium); continue; }
                if (f.Size == 0 && FileSet.CodeExt.Contains(f.Ext) && f.Name != "__init__.py" && !test) { Add(c, f, "dead.empty", Severity.Low, "Üres forrásfájl", "A fájl 0 bájtos.", "Töröld, vagy írd meg a tartalmát.", Confidence.High); continue; }
                if (f.Size >= 300 && f.Size < 20000000 && !test && !f.Name.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase)) { string key = f.Size + f.Ext; if (!dup.ContainsKey(key)) dup[key] = new List<SourceFile>(); dup[key].Add(f); }
                if (!f.Text || f.Minified || f.Size > 600000 || Array.IndexOf(Manifests.NpmLocks, f.Name) >= 0) continue; bool js = Js(f.Ext);
                if (f.Name != "package.json") corpus.Append(f.Rel).Append('\n').Append(f.ReadAll()).Append('\n'); else { object j = Json.Obj(f.ReadAll()); corpus.Append(Json.Write(Json.Map(j, "scripts")) + Json.Str(j, "main") + Json.Write(Json.Map(j, "bin")) + Json.Write(Json.Map(j, "exports")) + "\n"); foreach (KeyValuePair<string, object> kv in Json.Map(j)) if (!Regex.IsMatch(kv.Key, "ependencies|^scripts$|^name$")) corpus.Append(Json.Write(kv.Value)).Append('\n'); }
                List<KeyValuePair<string, int>> real; if (js && c.Imports.TryGetValue(f.Rel, out real)) { foreach (KeyValuePair<string, int> m in real) if (!imports.ContainsKey(m.Key)) imports[m.Key] = f.Rel + "|" + m.Value; } else if (js) { string code = Code.Blank(f); foreach (Match m in Imp.Matches(code)) if (!imports.ContainsKey(m.Groups[2].Value)) { int ln = 1; for (int i = 0; i < m.Index; i++) if (code[i] == '\n') ln++; imports[m.Groups[2].Value] = f.Rel + "|" + ln; } }
                if ((js || f.Ext == ".py" || f.Ext == ".css" || f.Ext == ".scss") && !test && f.Dir.Length > 0 && !Framework.IsMatch(f.Rel)) cand.Add(f); f.Release();
            }
            // ismétlődő tartalom
            foreach (List<SourceFile> l in dup.Values)
            {
                if (l.Count < 2 || l.Count > 200) continue; Dictionary<string, SourceFile> seen = new Dictionary<string, SourceFile>(); foreach (SourceFile f in l) { string h; try { using (SHA1 s = SHA1.Create()) using (FileStream fs = File.OpenRead(f.Full)) h = Util.Hex(s.ComputeHash(fs), 20); } catch { continue; } SourceFile o; if (seen.TryGetValue(h, out o)) { waste += f.Size; Add(c, f, "dead.duplicate", Severity.Info, "Azonos tartalmú fájl", "Bájtra egyezik ezzel: " + o.Rel, "Tarts meg egyet, és arra hivatkozz.", Confidence.High); } else seen[h] = f; }
            }
            string all = corpus.ToString();
            foreach (SourceFile f in cand) { c.Check(); string b = Path.GetFileNameWithoutExtension(f.Name); if (b.Length < 3) continue; if (Mentions(all, b, f.Rel)) continue; Add(c, f, "dead.unreferenced", Severity.Low, "Sehol sem hivatkozott fájl", "A(z) „" + b + "” név egyetlen másik fájlban sem fordul elő. Dinamikus betöltés esetén téves lehet.", "Ellenőrizd, és ha tényleg nem kell, töröld.", Confidence.Low); }
            Packages(c, all, imports); return c.Files.All.Count + " fájl" + (waste > 0 ? ", " + Util.Size(waste) + " felesleg" : "");
        }
        static bool Js(string e) { return e == ".js" || e == ".jsx" || e == ".mjs" || e == ".cjs" || e == ".ts" || e == ".tsx" || e == ".vue" || e == ".svelte" || e == ".astro"; }
        // a név előfordul-e önálló szóként a fájl saját útvonalán kívül
        static bool Mentions(string all, string b, string self)
        {
            for (int i = all.IndexOf(b, StringComparison.Ordinal); i >= 0; i = all.IndexOf(b, i + 1, StringComparison.Ordinal))
            {
                char p = i > 0 ? all[i - 1] : ' ', n = i + b.Length < all.Length ? all[i + b.Length] : ' '; if (char.IsLetterOrDigit(p) || p == '_' || char.IsLetterOrDigit(n) || n == '_') continue;
                int s = all.LastIndexOf('\n', Math.Max(0, i - 1)) + 1; if (string.CompareOrdinal(all, s, self, 0, self.Length) == 0 && (s + self.Length >= all.Length || all[s + self.Length] == '\n')) continue; return true;
            }
            return false;
        }
        static void Packages(ScanContext c, string all, Dictionary<string, string> imports)
        {
            HashSet<string> decl = new HashSet<string>(); bool node = false;
            foreach (SourceFile f in c.Files.All) if (f.Name == "package.json") { node = true; object j = Json.Obj(f.ReadAll()); decl.Add(Json.Str(j, "name")); foreach (string s in new string[] { "dependencies", "devDependencies", "optionalDependencies", "peerDependencies" }) foreach (string n in Json.Map(j, s).Keys) decl.Add(n); }
            foreach (Dependency d in c.Report.Dependencies)
            {
                if (d.Transitive || d.Ecosystem != "npm" || d.Dev || d.Name.StartsWith("@types/") || Regex.IsMatch(d.Name, "^(react-dom|typescript|tslib|sharp|postcss|autoprefixer|tailwindcss|pg|mysql2|sqlite3|bufferutil|utf-8-validate|.*eslint.*|.*prettier.*)$") || all.Contains(d.Name)) continue;
                c.Add(new Finding { RuleId = "dep.unused", Category = Category.Dependency, Severity = Severity.Low, Confidence = Confidence.Medium, File = d.Manifest, Line = d.Line, Dep = d, Title = "Nem használt csomag: " + d.Name, Detail = "A csomag neve a package.json-on kívül sehol nem szerepel a projektben.", Fix = "Távolítsd el: kisebb telepítés, kisebb támadási felület." });
            }
            if (!node) return; HashSet<string> alias = new HashSet<string>(); foreach (SourceFile f in c.Files.All) if (Regex.IsMatch(f.Name, @"^[tj]sconfig.*\.json$")) { try { foreach (string a in Json.Map(Json.Parse(Json.Relax(f.ReadAll())), "compilerOptions", "paths").Keys) alias.Add(a.TrimEnd('*').TrimEnd('/')); } catch { } }
            HashSet<string> done = new HashSet<string>();
            foreach (KeyValuePair<string, string> kv in imports)
            {
                string s = kv.Key; if (s.StartsWith(".") || s.StartsWith("/") || s.Contains(":") || s.StartsWith("#") || s.StartsWith("~") || s.StartsWith("$") || s.StartsWith("@/") || s.Contains(" ")) continue; string[] p = s.Split('/'); string n = s[0] == '@' && p.Length > 1 ? p[0] + "/" + p[1] : p[0];
                if (decl.Contains(n) || Builtin.Contains(p[0]) || !Regex.IsMatch(n, @"^(@[a-z0-9~._-]+/)?[a-z0-9][a-z0-9._-]*$") || !done.Add(n) || alias.Contains(p[0]) || alias.Contains(n) || c.Files.All.Exists(delegate (SourceFile f) { return f.Rel.StartsWith(p[0] + "/") || f.Rel.StartsWith("src/" + p[0]); })) continue; string[] w = kv.Value.Split('|'); bool test = FileSet.IsTest(w[0]);
                c.Add(new Finding { RuleId = "dep.missing", Category = Category.CodeError, Severity = test ? Severity.Low : Severity.Medium, Confidence = Confidence.Medium, File = w[0], Line = int.Parse(w[1]), Title = "Hiányzó függőség: " + n, Detail = "A kód importálja, de egyik package.json sem sorolja fel. Csak akkor működik, ha véletlenül más csomag behozza.", Fix = "Ha elgépelés, javítsd a nevet. Ha tényleg kell, előbb nézd meg az npmjs.com oldalán, hogy ez-e a keresett csomag, és csak utána vedd fel a package.json-ba.", Snippet = s });
            }
        }
        static void Add(ScanContext c, SourceFile f, string id, Severity s, string t, string d, string fix, Confidence conf) { c.Add(new Finding { RuleId = id, Category = Category.DeadFile, Severity = s, File = f.Rel, Title = t, Detail = d, Fix = fix, Confidence = conf }); }
    }
}
