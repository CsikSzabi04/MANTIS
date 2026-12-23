// Feltérképezés: nyelv, keretrendszer, belépési pont, lehetséges indítóparancsok.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public class DiscoveryModule : IScanModule
    {
        public string Id { get { return "discovery"; } } public string Name { get { return "Feltérképezés"; } }
        static readonly string[,] NodeFw = { { "next", "Next.js" }, { "nuxt", "Nuxt" }, { "@sveltejs/kit", "SvelteKit" }, { "astro", "Astro" }, { "@nestjs/core", "NestJS" }, { "express", "Express" }, { "fastify", "Fastify" }, { "koa", "Koa" }, { "electron", "Electron" }, { "vite", "Vite" }, { "react", "React" }, { "vue", "Vue" }, { "svelte", "Svelte" }, { "@angular/core", "Angular" } };

        public string Run(ScanContext c)
        {
            FileSet fs = c.Files = FileSet.Walk(c.Options.Root, c.Options, c.Check); ProjectInfo p = c.Project; p.Root = c.Options.Root; p.Name = Path.GetFileName(p.Root); if (p.Name.Length == 0) p.Name = p.Root; p.IsGit = fs.Git.IsRepo; p.Truncated = fs.Truncated;
            if (fs.All.Count == 0) throw new InvalidDataException("A mappában nincs vizsgálható fájl."); if (fs.Worktrees.Count > 0) p.Notes.Add("Kihagyva, mert ugyanennek a repónak egy másik munkapéldánya (git worktree): " + string.Join(", ", fs.Worktrees.ToArray())); if (fs.Browsers.Count > 0) p.Notes.Add("Kihagyva, mert böngészőprofil (bővítmények, gyorsítótár, mentett belépések): " + string.Join(", ", fs.Browsers.ToArray()) + ". Ne kerüljön git-be vagy kiadott csomagba."); if (fs.Truncated) p.Notes.Add("A projekt túl nagy: csak az első " + fs.All.Count + " fájlt vizsgáltam.");
            foreach (SourceFile f in fs.All)
            {
                p.FileCount++; p.Bytes += f.Size; string n = f.Name.ToLowerInvariant(); if (n.StartsWith(".env")) p.EnvFiles.Add(f.Rel);
                if (f.Text && FileSet.CodeExt.Contains(f.Ext) && !f.Minified) { int k; p.Languages.TryGetValue(f.Ext, out k); int l = f.Lines().Length; p.Languages[f.Ext] = k + l; p.LineCount += l; f.Release(); }
                if (FileSet.IsTest(f.Rel) && f.Dir.Length > 0) continue;
                if (n == "package.json") Node(fs, f, p); else if (f.Ext == ".csproj" || f.Ext == ".fsproj" || f.Ext == ".vbproj") Net(f, p); else if (n == "cargo.toml") Simple(p, f, "Rust", "cargo", "cargo run"); else if (n == "go.mod") Simple(p, f, "Go", "go", "go run ."); else if (n == "pom.xml") Simple(p, f, "Java", "mvn", "mvn spring-boot:run"); else if (n == "build.gradle" || n == "build.gradle.kts") Simple(p, f, "Java", "gradle", "gradle run"); else if (n == "composer.json") Simple(p, f, "PHP", "php", "php -S 127.0.0.1:%PORT%");
                else if (n == "dockerfile" || n.StartsWith("docker-compose") || n == "compose.yaml" || n == "compose.yml") { if (!p.Notes.Contains("Docker-leíró is van a projektben.")) p.Notes.Add("Docker-leíró is van a projektben."); }
            }
            Python(fs, p); if (p.Units.Count == 0 || !p.Has("Node.js")) Static(fs, p);
            string top = ""; int m = 0; foreach (KeyValuePair<string, int> kv in p.Languages) if (kv.Value > m) { m = kv.Value; top = kv.Key; }
            // leíró fájl nélküli kód: önálló egység, ha más nem volt, vagy ha ez a projekt többsége (pl. csc-vel fordított C#)
            if (p.Units.Count == 0 || top == ".cs" && !p.Has(".NET") && m * 2 > p.LineCount) p.Units.Insert(0, new ProjectUnit { Name = p.Name, Kind = top == ".cs" ? "C# forráskód" : top.Length > 0 ? "Forráskód (" + top + ")" : "Fájlgyűjtemény" });
            p.Units.Sort(delegate (ProjectUnit a, ProjectUnit b) { return a.Dir.Split('/').Length + (a.Dir.Length > 0 ? 1 : 0) - b.Dir.Split('/').Length - (b.Dir.Length > 0 ? 1 : 0); });
            return p.Summary() + " · " + p.FileCount + " fájl, " + p.LineCount + " sor";
        }
        static ProjectUnit Unit(ProjectInfo p, string dir, string kind, string pm, string manifest) { ProjectUnit u = new ProjectUnit { Dir = dir, Kind = kind, PackageManager = pm, Manifest = manifest, Name = dir.Length > 0 ? dir : p.Name }; p.Units.Add(u); return u; }
        static void Start(ProjectInfo p, string dir, string kind, string cmd, string tool, bool web, string why, string install, bool needs) { p.Starts.Add(new StartCandidate { Label = (dir.Length > 0 ? dir + ": " : "") + cmd, Command = cmd, Dir = dir, Kind = kind, Tool = tool, Web = web, Why = why, ToolFound = Tools.Find(tool) != null, Install = install, NeedsInstall = needs }); }
        static void Simple(ProjectInfo p, SourceFile f, string kind, string tool, string cmd) { Unit(p, f.Dir, kind, tool, f.Rel); Start(p, f.Dir, kind, cmd, tool, kind == "PHP", f.Name, "", false); }

        static void Node(FileSet fs, SourceFile f, ProjectInfo p)
        {
            Dictionary<string, object> j = Json.Obj(f.ReadAll()); string pm = fs.Has(FileSet.Join(f.Dir, "pnpm-lock.yaml")) ? "pnpm" : fs.Has(FileSet.Join(f.Dir, "yarn.lock")) ? "yarn" : "npm"; ProjectUnit u = Unit(p, f.Dir, "Node.js", pm, f.Rel); if (j == null) return; if (Json.Str(j, "name").Length > 0) u.Name = Json.Str(j, "name");
            Dictionary<string, object> d = Json.Map(j, "dependencies"), dd = Json.Map(j, "devDependencies"); for (int i = 0; i < NodeFw.GetLength(0); i++) if (d.ContainsKey(NodeFw[i, 0]) || dd.ContainsKey(NodeFw[i, 0])) u.Frameworks.Add(NodeFw[i, 1]);
            bool needs = d.Count + dd.Count > 0 && !HasModules(fs.Root, f.Dir), web = u.Frameworks.Count > 0 && !u.Frameworks.Contains("Electron"); string inst = pm == "npm" ? (fs.Has(FileSet.Join(f.Dir, "package-lock.json")) ? "npm ci --ignore-scripts --no-audit --no-fund" : "npm install --ignore-scripts --no-audit --no-fund") : pm + " install --ignore-scripts";
            foreach (string s in new string[] { "dev", "start", "serve", "preview" }) { string v = Json.Str(j, "scripts", s); if (v.Length > 0) Start(p, f.Dir, "Node.js", pm + " run " + s, pm, web, "package.json: " + Util.Trunc(v, 80), inst, needs); }
            foreach (string e in new string[] { Json.Str(j, "main"), "index.js", "server.js", "app.js", "main.js", "src/index.js", "src/server.js", "index.mjs" }) { if (e.Length == 0 || !fs.Has(FileSet.Join(f.Dir, e))) continue; string r = FileSet.Norm(e); if (!u.EntryPoints.Contains(r)) u.EntryPoints.Add(r); }
            if (u.EntryPoints.Count > 0 && Json.Str(j, "scripts", "start").Length + Json.Str(j, "scripts", "dev").Length == 0 && !web || u.EntryPoints.Count > 0 && u.Frameworks.Contains("Express") && Json.Map(j, "scripts").Count == 0) Start(p, f.Dir, "Node.js", "node " + Q(u.EntryPoints[0]), "node", web, "belépési pont", inst, needs);
        }
        static bool HasModules(string root, string dir) { for (string d = dir; ; d = d.Contains("/") ? d.Substring(0, d.LastIndexOf('/')) : "") { if (Directory.Exists(Path.Combine(root, d.Replace('/', '\\'), "node_modules"))) return true; if (d.Length == 0) return false; } }
        static string Q(string s) { return s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s; }

        static void Net(SourceFile f, ProjectInfo p)
        {
            string t = f.ReadAll(); ProjectUnit u = Unit(p, f.Dir, ".NET", "nuget", f.Rel); u.Name = Path.GetFileNameWithoutExtension(f.Name); bool web = t.Contains("Microsoft.NET.Sdk.Web"); if (web) u.Frameworks.Add("ASP.NET Core"); if (t.Contains("<UseWPF>true")) u.Frameworks.Add("WPF"); if (t.Contains("<UseWindowsForms>true")) u.Frameworks.Add("WinForms");
            if (web || Regex.IsMatch(t, "<OutputType>\\s*(Win)?Exe", RegexOptions.IgnoreCase)) Start(p, f.Dir, ".NET", "dotnet run --project " + Q(f.Name), "dotnet", web, "futtatható projekt", "", false);
        }

        static void Python(FileSet fs, ProjectInfo p)
        {
            List<SourceFile> py = fs.All.FindAll(delegate (SourceFile f) { return f.Ext == ".py" && f.Text && !FileSet.IsTest(f.Rel); }); if (py.Count == 0) return;
            SourceFile man = null; foreach (string m in new string[] { "requirements.txt", "pyproject.toml", "Pipfile", "setup.py" }) if (man == null) man = fs.Get(m) ?? fs.All.Find(delegate (SourceFile x) { return x.Name.Equals(m, StringComparison.OrdinalIgnoreCase) && !FileSet.IsTest(x.Rel); });
            if (man == null && p.Units.Count > 0 && py.Count < 3) return; string dir = man != null ? man.Dir : ""; ProjectUnit u = Unit(p, dir, "Python", "pip", man != null ? man.Rel : ""); string venv = null; foreach (string v in new string[] { ".venv", "venv" }) if (File.Exists(Path.Combine(fs.Root, dir.Replace('/', '\\'), v, "Scripts", "python.exe"))) venv = v;
            bool needs = man != null && venv == null; string inst = man == null ? "" : man.Name == "requirements.txt" ? "python -m venv .venv && .venv\\Scripts\\python -m pip install --disable-pip-version-check -r requirements.txt" : "python -m venv .venv && .venv\\Scripts\\python -m pip install --disable-pip-version-check .", exe = venv != null ? venv + "\\Scripts\\python" : "python"; List<string> mains = new List<string>();
            foreach (SourceFile f in py)
            {
                if (dir.Length > 0 && !f.Rel.StartsWith(dir + "/")) continue; string t = f.ReadAll(), rel = dir.Length > 0 ? f.Rel.Substring(dir.Length + 1) : f.Rel; f.Release(); Match m;
                if (f.Name == "manage.py") { u.Frameworks.Add("Django"); Start(p, dir, "Python", exe + " " + Q(rel) + " runserver 127.0.0.1:%PORT% --noreload", "python", true, "Django", inst, needs); }
                else if ((m = Regex.Match(t, @"^(\w+)\s*(?::\s*\w+)?=\s*FastAPI\(", RegexOptions.Multiline)).Success) { u.Frameworks.Add("FastAPI"); Start(p, dir, "Python", exe + " -m uvicorn " + rel.Substring(0, rel.Length - 3).Replace('/', '.') + ":" + m.Groups[1].Value + " --host 127.0.0.1 --port %PORT%", "python", true, "FastAPI", inst, needs); }
                else if (Regex.IsMatch(t, @"=\s*Flask\(")) { u.Frameworks.Add("Flask"); Start(p, dir, "Python", exe + " -m flask --app " + Q(rel) + " run --port %PORT%", "python", true, "Flask", inst, needs); }
                else if (Regex.IsMatch(t, @"if\s+__name__\s*==\s*['""]__main__['""]") || rel == "main.py" || rel == "app.py") mains.Add(rel);
            }
            mains.Sort(delegate (string a, string b) { return Rank(a) - Rank(b); }); foreach (string m in mains) { u.EntryPoints.Add(m); if (u.EntryPoints.Count <= 4) Start(p, dir, "Python", exe + " " + Q(m), "python", false, "belépési pont", inst, needs); }
        }
        static int Rank(string s) { string n = Path.GetFileName(s); return s.Split('/').Length * 10 + (n == "main.py" ? 0 : n == "app.py" ? 1 : n == "server.py" ? 2 : 5); }

        static void Static(FileSet fs, ProjectInfo p)
        {
            foreach (string d in new string[] { "", "public", "src", "www", "docs" }) { SourceFile f = fs.Get(FileSet.Join(d, "index.html")); if (f == null) continue; ProjectUnit u = Unit(p, d, "Statikus weboldal", "", f.Rel); u.EntryPoints.Add("index.html"); Start(p, d, "Statikus weboldal", "mantis:serve", "", true, "beépített, csak olvasó fájlkiszolgáló", "", false); return; }
        }
    }

    /// <summary>Eszközök keresése a PATH-on és rövid, tiszta környezetű segédfuttatás (csak a MANTIS saját elemző szkriptjeihez).</summary>
    public static class Tools
    {
        public static string Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return ""; string path = Environment.GetEnvironmentVariable("PATH") + ";" + Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) + ";" + Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine);
            foreach (string d in path.Split(';')) foreach (string x in new string[] { ".exe", ".cmd", ".bat" }) try { string f = Path.Combine(d.Trim().Trim('"'), name + x); if (d.Trim().Length > 0 && Path.IsPathRooted(f) && File.Exists(f) && new FileInfo(f).Length > 0) return f; } catch { }
            return null;
        }
        /// <summary>UTF-8 kódlapú konzolnál (chcp 65001, „UTF-8 béta” Windows-beállítás) a .NET BOM-ot írna minden gyermekfolyamat bemenete elé; ezt kapcsolja ki.</summary>
        public static void PlainInput()
        {
            try { if (Console.InputEncoding.GetPreamble().Length == 0) return; System.Text.Encoding e = new System.Text.UTF8Encoding(false); try { Console.InputEncoding = e; } catch (IOException) { typeof(Console).GetField("_inputEncoding", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, e); } } catch { }
        }
        public static string Run(string exe, string args, string stdin, int timeoutMs)
        {
            System.Diagnostics.ProcessStartInfo si = new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, WorkingDirectory = Path.GetTempPath() };
            foreach (string k in new string[] { "NODE_OPTIONS", "PYTHONPATH", "PYTHONSTARTUP", "PYTHONHOME" }) si.EnvironmentVariables.Remove(k);
            using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(si)) { System.Threading.Tasks.Task<string> o = p.StandardOutput.ReadToEndAsync(), e = p.StandardError.ReadToEndAsync(); byte[] b = new System.Text.UTF8Encoding(false).GetBytes(stdin); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.Close(); if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } throw new TimeoutException("időtúllépés: " + Path.GetFileName(exe)); } if (p.ExitCode != 0) throw new Exception(Util.Trunc(e.Result.Trim(), 300)); return o.Result; }
        }
    }
}
