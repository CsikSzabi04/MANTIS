// Függőség-leírók és zárolófájlok olvasása. Csak szöveget értelmez, csomagkezelőt nem indít.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

namespace Mantis.Core
{
    public static class Manifests
    {
        const string Npm = "npm", PyPI = "PyPI", NuGet = "NuGet", Crates = "crates.io", GoEco = "Go";

        public static List<Dependency> ReadAll(FileSet fs, List<Finding> problems)
        {
            List<Dependency> all = new List<Dependency>();
            foreach (SourceFile f in fs.All)
            {
                if (FileSet.IsTest(f.Rel) && f.Dir.Length > 0) continue; string n = f.Name.ToLowerInvariant();
                try
                {
                    if (n == "package.json") ReadNpm(fs, f, all);
                    else if (Regex.IsMatch(n, @"^requirements.*\.txt$") || (n.EndsWith(".txt") && f.Dir.EndsWith("requirements", StringComparison.OrdinalIgnoreCase))) ReadRequirements(f, all);
                    else if (n == "pyproject.toml") ReadPyproject(fs, f, all);
                    else if (n == "pipfile.lock") ReadPipfileLock(f, all);
                    else if (f.Ext == ".csproj" || f.Ext == ".vbproj" || f.Ext == ".fsproj" || n == "packages.config") ReadNuGet(fs, f, all);
                    else if (n == "cargo.lock") ReadToml(f, Crates, all, "source");
                    else if (n == "go.mod") ReadGoMod(f, all);
                }
                catch (Exception ex) { problems.Add(new Finding { RuleId = "config.manifest-unreadable", Category = Category.CodeError, Severity = Severity.High, File = f.Rel, Title = Loc.T("A függőség-leíró nem olvasható"), Detail = ex.Message, Fix = Loc.T("Javítsd a fájl szerkezetét: a csomagkezelő sem fogja tudni beolvasni.") }); }
                finally { if (f.Size > 200000) f.Release(); }
            }
            return all;
        }

        static int LineOf(SourceFile f, string needle) { string[] l = f.Lines(); for (int i = 0; i < l.Length; i++) if (l[i].IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return i + 1; return 0; }

        // ------------------------------------------------------------------ npm
        static void ReadNpm(FileSet fs, SourceFile f, List<Dependency> all)
        {
            object j = Json.Parse(f.ReadAll()); Dictionary<string, List<string>> locked = null; bool lockFound = false; Dictionary<string, bool> dev = new Dictionary<string, bool>();
            for (string d = f.Dir; ; d = d.Contains("/") ? d.Substring(0, d.LastIndexOf('/')) : "") { locked = ReadNpmLock(fs, d, dev); if (locked != null) { lockFound = true; break; } if (d.Length == 0) break; }
            HashSet<string> direct = new HashSet<string>();
            foreach (string sec in new string[] { "dependencies", "devDependencies", "optionalDependencies" })
                foreach (KeyValuePair<string, object> kv in Json.Map(j, sec))
                {
                    string req = Convert.ToString(kv.Value); if (!direct.Add(kv.Key)) continue;
                    Dependency x = new Dependency { Name = kv.Key, Ecosystem = Npm, Requested = req, Manifest = f.Rel, Line = LineOf(f, "\"" + kv.Key + "\""), Dev = sec == "devDependencies", Local = Regex.IsMatch(req, @"^(file:|link:|workspace:|portal:|git|https?:|github:|\.{0,2}/)") };
                    List<string> v; if (locked != null && locked.TryGetValue(kv.Key, out v) && v.Count > 0) x.Installed = v[0]; else x.Installed = InstalledNpm(fs, f.Dir, kv.Key); all.Add(x);
                }
            if (!lockFound || locked == null || f.Dir.Length > 0 && !HasLockHere(fs, f.Dir)) return;
            foreach (KeyValuePair<string, List<string>> kv in locked) for (int i = direct.Contains(kv.Key) ? 1 : 0; i < kv.Value.Count; i++) all.Add(new Dependency { Name = kv.Key, Ecosystem = Npm, Installed = kv.Value[i], Manifest = f.Rel, Transitive = true, Dev = dev.ContainsKey(kv.Key + "@" + kv.Value[i]) });
        }
        public static readonly string[] NpmLocks = { "package-lock.json", "npm-shrinkwrap.json", "pnpm-lock.yaml", "yarn.lock", "bun.lock", "bun.lockb" };
        public static bool HasLockHere(FileSet fs, string dir) { foreach (string l in NpmLocks) if (fs.Has(FileSet.Join(dir, l))) return true; return false; }
        static string InstalledNpm(FileSet fs, string dir, string name)
        {
            for (string d = dir; ; d = d.Contains("/") ? d.Substring(0, d.LastIndexOf('/')) : "")
            {
                try { string p = Path.Combine(fs.Root, Path.Combine(d.Replace('/', '\\'), @"node_modules\" + name.Replace('/', '\\') + @"\package.json")); if (File.Exists(p)) return Json.Str(Json.Obj(File.ReadAllText(p)), "version"); } catch { }
                if (d.Length == 0) return "";
            }
        }
        static void Put(Dictionary<string, List<string>> m, string n, string v, bool first) { if (n.Length == 0 || v.Length == 0) return; List<string> l; if (!m.TryGetValue(n, out l)) m[n] = l = new List<string>(); if (l.Contains(v)) { if (first) { l.Remove(v); l.Insert(0, v); } return; } if (first) l.Insert(0, v); else l.Add(v); }

        // név → változatok; az első a gyökérben használt
        static Dictionary<string, List<string>> ReadNpmLock(FileSet fs, string dir, Dictionary<string, bool> dev)
        {
            Dictionary<string, List<string>> m = new Dictionary<string, List<string>>(); SourceFile f = fs.Get(FileSet.Join(dir, "package-lock.json")) ?? fs.Get(FileSet.Join(dir, "npm-shrinkwrap.json"));
            if (f != null)
            {
                object j = Json.Obj(f.ReadAll()); f.Release(); if (j == null) return null; Dictionary<string, object> pk = Json.Map(j, "packages");
                foreach (KeyValuePair<string, object> kv in pk)
                {
                    int i = kv.Key.LastIndexOf("node_modules/", StringComparison.Ordinal); if (i < 0 || Json.Str(kv.Value, "link") == "True") continue; string n = kv.Key.Substring(i + 13), v = Json.Str(kv.Value, "version"); string real = Json.Str(kv.Value, "name"); if (real.Length > 0) n = real;
                    Put(m, n, v, i == 0); if (Json.Str(kv.Value, "dev") == "True") dev[n + "@" + v] = true;
                }
                if (pk.Count == 0) V1(Json.Map(j, "dependencies"), m, dev, true); return m;
            }
            if ((f = fs.Get(FileSet.Join(dir, "pnpm-lock.yaml"))) != null)
            {
                string sec = ""; foreach (string l in f.Lines())
                {
                    if (l.Length > 0 && l[0] != ' ' && l.TrimEnd().EndsWith(":")) sec = l.TrimEnd().TrimEnd(':'); if (sec != "packages" && sec != "snapshots") continue;
                    Match k = Regex.Match(l, @"^  ['""]?/?((?:@[^/@\s]+/)?[^@/\s]+)[@/](\d[^:('""\s_]*)"); if (k.Success) Put(m, k.Groups[1].Value, k.Groups[2].Value, false);
                }
                // a közvetlen csomagok pontos változata az „importers” / felső szintű részben áll
                foreach (Match k in Regex.Matches(f.ReadAll(), @"^ +['""]?((?:@[^/@\s]+/)?[^@/\s'"":]+)['""]?:\r?\n +specifier: .*\r?\n +version: ['""]?(\d[^('""\s]*)", RegexOptions.Multiline)) Put(m, k.Groups[1].Value, k.Groups[2].Value, true);
                f.Release(); return m;
            }
            if ((f = fs.Get(FileSet.Join(dir, "yarn.lock"))) != null)
            {
                List<string> names = new List<string>(); foreach (string l in f.Lines())
                {
                    if (l.Length > 0 && l[0] != ' ' && l[0] != '#' && l.TrimEnd().EndsWith(":")) { names.Clear(); foreach (Match k in Regex.Matches(l, @"((?:@[^/@\s,""]+/)?[^@/\s,""]+)@")) if (k.Groups[1].Value != "npm:" && !names.Contains(k.Groups[1].Value)) names.Add(k.Groups[1].Value); continue; }
                    Match v = Regex.Match(l, @"^  version:? ""?([^""\s]+)""?"); if (v.Success && names.Count > 0) { Put(m, names[0], v.Groups[1].Value, false); names.Clear(); }
                }
                f.Release(); return m;
            }
            return null;
        }
        static void V1(Dictionary<string, object> deps, Dictionary<string, List<string>> m, Dictionary<string, bool> dev, bool top)
        {
            foreach (KeyValuePair<string, object> kv in deps) { string v = Json.Str(kv.Value, "version"); Put(m, kv.Key, v, top); if (Json.Str(kv.Value, "dev") == "True") dev[kv.Key + "@" + v] = true; V1(Json.Map(kv.Value, "dependencies"), m, dev, false); }
        }

        // ------------------------------------------------------------------ Python
        static readonly Regex Req = new Regex(@"^\s*([A-Za-z0-9][A-Za-z0-9._-]*)\s*(?:\[[^\]]*\])?\s*([^;#]*)", RegexOptions.Compiled);
        public static string PyName(string n) { return Regex.Replace(n.ToLowerInvariant(), @"[-_.]+", "-"); }
        static void ReadRequirements(SourceFile f, List<Dependency> all)
        {
            string[] l = f.Lines(); bool dev = Regex.IsMatch(f.Name, "dev|test|lint", RegexOptions.IgnoreCase);
            for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim(); if (t.Length == 0 || t[0] == '#' || t[0] == '-') continue; Match m = Req.Match(t); if (!m.Success) continue; string spec = m.Groups[2].Value.Trim().TrimEnd('\\').Trim(); int h = spec.IndexOf("--hash", StringComparison.Ordinal); if (h >= 0) spec = spec.Substring(0, h).Trim();
                all.Add(new Dependency { Name = PyName(m.Groups[1].Value), Ecosystem = PyPI, Requested = spec, Manifest = f.Rel, Line = i + 1, Dev = dev, Local = spec.StartsWith("@") || t.Contains("://") });
            }
        }
        static void ReadPyproject(FileSet fs, SourceFile f, List<Dependency> all)
        {
            Dictionary<string, List<string>> locked = new Dictionary<string, List<string>>(); foreach (string ln in new string[] { "poetry.lock", "uv.lock", "pdm.lock" }) { SourceFile lf = fs.Get(FileSet.Join(f.Dir, ln)); if (lf == null) continue; List<Dependency> tmp = new List<Dependency>(); ReadToml(lf, PyPI, tmp, null); foreach (Dependency d in tmp) Put(locked, PyName(d.Name), d.Installed, true); }
            string[] l = f.Lines(); string sec = ""; bool arr = false, dev = false; HashSet<string> direct = new HashSet<string>();
            for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim(); if (t.StartsWith("#")) continue; if (!arr && t.StartsWith("[")) { sec = t.Trim('[', ']', ' '); continue; } string body = null;
                if (arr) body = t;
                else if (sec == "project" && Regex.IsMatch(t, @"^dependencies\s*=\s*\[")) { arr = true; dev = false; body = t.Substring(t.IndexOf('[') + 1); }
                else if ((sec == "project.optional-dependencies" || sec == "dependency-groups") && Regex.IsMatch(t, @"^[\w-]+\s*=\s*\[")) { arr = true; dev = true; body = t.Substring(t.IndexOf('[') + 1); }
                else if (sec == "tool.poetry.dependencies" || sec.StartsWith("tool.poetry.group.") || sec == "tool.poetry.dev-dependencies")
                {
                    Match m = Regex.Match(t, @"^([A-Za-z0-9._-]+)\s*=\s*(?:""([^""]*)""|\{(.*)\})"); if (!m.Success || m.Groups[1].Value.ToLowerInvariant() == "python") continue; string req = m.Groups[2].Value; string tbl = m.Groups[3].Value; if (tbl.Length > 0) req = Regex.Match(tbl, @"version\s*=\s*""([^""]*)""").Groups[1].Value;
                    AddPy(all, locked, direct, PyName(m.Groups[1].Value), req, f, i + 1, sec != "tool.poetry.dependencies", tbl.Contains("path") || tbl.Contains("git"));
                }
                if (body == null) continue;
                foreach (Match q in Regex.Matches(body, @"""([^""]+)""|'([^']+)'")) { string v = q.Groups[1].Success ? q.Groups[1].Value : q.Groups[2].Value; Match m = Req.Match(v); if (m.Success) AddPy(all, locked, direct, PyName(m.Groups[1].Value), m.Groups[2].Value.Trim(), f, i + 1, dev, v.Contains("://")); }
                if (Regex.Replace(body, @"""[^""]*""|'[^']*'", "").Contains("]")) arr = false;
            }
            foreach (KeyValuePair<string, List<string>> kv in locked) if (!direct.Contains(kv.Key)) foreach (string v in kv.Value) all.Add(new Dependency { Name = kv.Key, Ecosystem = PyPI, Installed = v, Manifest = f.Rel, Transitive = true });
        }
        static void AddPy(List<Dependency> all, Dictionary<string, List<string>> locked, HashSet<string> direct, string name, string req, SourceFile f, int line, bool dev, bool local)
        {
            List<string> v; locked.TryGetValue(name, out v); if (!direct.Add(name)) return; all.Add(new Dependency { Name = name, Ecosystem = PyPI, Requested = req, Installed = v != null ? v[0] : "", Manifest = f.Rel, Line = line, Dev = dev, Local = local });
        }
        static void ReadPipfileLock(SourceFile f, List<Dependency> all)
        {
            object j = Json.Parse(f.ReadAll()); foreach (string sec in new string[] { "default", "develop" }) foreach (KeyValuePair<string, object> kv in Json.Map(j, sec)) all.Add(new Dependency { Name = PyName(kv.Key), Ecosystem = PyPI, Requested = Json.Str(kv.Value, "version"), Installed = SemVer.Clean(Json.Str(kv.Value, "version")), Manifest = f.Rel, Line = LineOf(f, "\"" + kv.Key + "\""), Dev = sec == "develop" });
        }

        /// <summary>[[package]] name / version blokkok (Cargo.lock, poetry.lock, uv.lock). mustHave: ennek a kulcsnak a hiánya helyi csomagot jelent.</summary>
        static void ReadToml(SourceFile f, string eco, List<Dependency> all, string mustHave)
        {
            string n = "", v = ""; bool src = false; int line = 0; string[] l = f.Lines();
            for (int i = 0; i <= l.Length; i++)
            {
                string t = i < l.Length ? l[i].Trim() : "[[package]]"; if (t.StartsWith("[["))
                { if (n.Length > 0 && v.Length > 0 && (mustHave == null || src)) all.Add(new Dependency { Name = n, Ecosystem = eco, Installed = v, Manifest = f.Rel, Line = line, Transitive = eco == Crates }); n = v = ""; src = false; continue; }
                Match m = Regex.Match(t, @"^(\w+)\s*=\s*""?([^""]*)""?"); if (!m.Success) continue; if (m.Groups[1].Value == "name" && n.Length == 0) { n = m.Groups[2].Value; line = i + 1; } else if (m.Groups[1].Value == "version" && v.Length == 0) v = m.Groups[2].Value; else if (m.Groups[1].Value == mustHave) src = true;
            }
        }

        // ------------------------------------------------------------------ NuGet, Go
        static void ReadNuGet(FileSet fs, SourceFile f, List<Dependency> all)
        {
            Dictionary<string, string> central = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (string d = f.Dir; ; d = d.Contains("/") ? d.Substring(0, d.LastIndexOf('/')) : "") { SourceFile p = fs.Get(FileSet.Join(d, "Directory.Packages.props")); if (p != null) { foreach (XmlElement e in Load(p).GetElementsByTagName("PackageVersion")) central[e.GetAttribute("Include")] = e.GetAttribute("Version"); break; } if (d.Length == 0) break; }
            XmlDocument x = Load(f);
            foreach (XmlElement e in x.GetElementsByTagName(f.Name.Equals("packages.config", StringComparison.OrdinalIgnoreCase) ? "package" : "PackageReference"))
            {
                string n = e.GetAttribute("Include"); if (n.Length == 0) n = e.GetAttribute("id"); string v = e.GetAttribute("Version"); if (v.Length == 0) v = e.GetAttribute("version"); if (v.Length == 0 && e["Version"] != null) v = e["Version"].InnerText; if (v.Length == 0) central.TryGetValue(n, out v); if (n.Length == 0) continue; v = v ?? "";
                all.Add(new Dependency { Name = n, Ecosystem = NuGet, Requested = v, Installed = SemVer.IsExact(v) ? v : "", Manifest = f.Rel, Line = LineOf(f, "\"" + n + "\""), Dev = e.GetAttribute("PrivateAssets").Equals("all", StringComparison.OrdinalIgnoreCase) || e.GetAttribute("developmentDependency") == "true" });
            }
        }
        /// <summary>XML külső hivatkozások (DTD, entitás) nélkül: idegen fájlból ne induljon letöltés.</summary>
        public static XmlDocument Load(SourceFile f)
        {
            XmlDocument d = new XmlDocument { XmlResolver = null }; using (StringReader sr = new StringReader(f.ReadAll())) using (XmlReader r = XmlReader.Create(sr, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) d.Load(r); return d;
        }
        static void ReadGoMod(SourceFile f, List<Dependency> all)
        {
            string[] l = f.Lines(); bool req = false; for (int i = 0; i < l.Length; i++)
            {
                string t = l[i].Trim(); if (t.StartsWith("require (")) { req = true; continue; } if (t == ")") { req = false; continue; }
                Match m = Regex.Match(t, req ? @"^(\S+)\s+v(\S+)(.*)$" : @"^require\s+(\S+)\s+v(\S+)(.*)$"); if (m.Success) all.Add(new Dependency { Name = m.Groups[1].Value, Ecosystem = GoEco, Requested = "v" + m.Groups[2].Value, Installed = m.Groups[2].Value, Manifest = f.Rel, Line = i + 1, Transitive = m.Groups[3].Value.Contains("indirect") });
            }
        }
    }
}
