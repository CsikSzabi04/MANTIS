// Élő futás: indítás a homokozóban, kimenet, portok, kapcsolatok, HTTP-próba, hibák kiolvasása a naplóból.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Mantis.Core
{
    public class RunOptions { public StartCandidate Start; public string Root = ""; public bool Install, WithEnv = true, ProbeRoutes; public int Seconds, MemMb = 3072, MaxProc = 96; }
    public class LiveStats { public string State = ""; public double Seconds, CpuPct, MemMb; public int Procs; public List<PortHit> Ports = new List<PortHit>(); public List<string> Remotes = new List<string>(); }

    public class ProjectRunner
    {
        public Action<string, int> Log;      // szöveg; 0 kimenet, 1 hibakimenet, 2 MANTIS-üzenet
        public Action<LiveStats> Stats; public Action<Finding> Found; volatile bool stop; readonly List<string> lines = new List<string>(); readonly LogAnalyzer an = new LogAnalyzer(); readonly HashSet<string> seen = new HashSet<string>(); List<Finding> findings;
        public const string Isolation = "munkamásolat, alacsony integritási szint, Job Object, tiszta környezet";
        public void Stop() { stop = true; }
        void Say(string s) { Emit("▸ " + s, 2); } void Emit(string s, int k) { if (Log != null) Log(s, k); }
        void Add(Finding f) { lock (findings) { if (!seen.Add(f.Fingerprint) || findings.Count > 200) return; findings.Add(f); } if (Found != null) Found(f); }

        public RunResult Run(RunOptions o, List<Finding> into)
        {
            findings = into; int port = FreePort(); string cmd = o.Start.Command.Replace("%PORT%", port.ToString()); RunResult r = new RunResult { Command = cmd, Dir = o.Start.Dir, Isolation = Isolation }; Stopwatch sw = new Stopwatch();
            using (Workspace ws = new Workspace(o.Root))
            {
                Workspace.Sweep(); ws.Prepare(o.WithEnv, Say, delegate { return stop; }); an.Map = ws.App; string cwd = o.Start.Dir.Length > 0 ? Path.Combine(ws.App, o.Start.Dir.Replace('/', '\\')) : ws.App; SortedDictionary<string, string> env = ws.CleanEnv(port);
                if (o.Install && o.Start.Install.Length > 0) { Say("Függőségek telepítése a munkamásolatban: " + o.Start.Install); int code = Phase(o.Start.Install, cwd, env, o, null, 600, r); if (stop) { r.State = "megszakítva"; return r; } if (code != 0) { r.State = "telepítési hiba"; r.ExitCode = code; Add(new Finding { RuleId = "run.install-failed", Category = Category.Runtime, Severity = Severity.High, Title = "A függőségek telepítése sikertelen", Detail = "Parancs: " + o.Start.Install + "\nKilépési kód: " + code + "\n" + Tail(8), Fix = "Nézd meg a telepítő üzenetét a naplóban." }); return Finish(r, sw); } }
                Say("Indítás: " + cmd); Say("Izoláció: " + Isolation); sw.Start(); string line = cmd == "mantis:serve" ? "\"" + Path.Combine(Path.GetDirectoryName(typeof(Engine).Assembly.Location), "mantis-cli.exe") + "\" serve . --port " + port : cmd; int ec = Phase(line, cwd, env, o, sw, o.Seconds, r); r.Seconds = sw.Elapsed.TotalSeconds;
                if (ec == int.MinValue) { r.State = "leállítva"; r.ExitReason = stop ? "kézi leállítás" : "letelt a megfigyelési idő"; }
                else { r.ExitCode = ec; r.State = ec == 0 ? "lefutott" : "összeomlott"; if (ec != 0) Add(new Finding { RuleId = "run.crash", Category = Category.Runtime, Severity = Severity.High, Title = "A program hibával leállt (kód: " + ec + ")", Detail = r.Seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " mp után kilépett. A kimenet vége:\n" + Tail(12), Fix = "A naplóban az első hibaüzenet mutatja az okot." }); else if (o.Start.Web && r.Ports.Count == 0) Add(new Finding { RuleId = "run.no-server", Category = Category.Runtime, Severity = Severity.Medium, Title = "A webalkalmazás kilépett, mielőtt portot nyitott volna", Detail = "Parancs: " + cmd, Fix = "Ellenőrizd az indítóparancsot." }); }
                foreach (Finding f in an.Flush()) Add(f); Say("Vége: " + r.State + (r.ExitCode.HasValue ? " (kód " + r.ExitCode + ")" : "") + ". A munkamásolat törlődik."); return Finish(r, sw);
            }
        }
        RunResult Finish(RunResult r, Stopwatch sw) { if (sw.IsRunning) r.Seconds = sw.Elapsed.TotalSeconds; lock (lines) { r.LogLines = lines.Count; r.LogTail = lines.GetRange(Math.Max(0, lines.Count - 200), Math.Min(200, lines.Count)); } return r; }
        string Tail(int n) { lock (lines) return SecretModule.MaskLine(string.Join("\n", lines.GetRange(Math.Max(0, lines.Count - n), Math.Min(n, lines.Count)).ToArray())); }

        // egy parancs futtatása; int.MinValue = mi állítottuk le
        int Phase(string cmd, string cwd, SortedDictionary<string, string> env, RunOptions o, Stopwatch live, int limit, RunResult r)
        {
            using (SandboxProcess p = new SandboxProcess())
            {
                p.Line = delegate (string l, bool err) { l = Regex.Replace(l, @"\x1B\[[0-9;?]*[A-Za-z]", ""); lock (lines) { lines.Add(l); if (lines.Count > 20000) lines.RemoveRange(0, 5000); } Emit(l, err ? 1 : 0); if (live != null) foreach (Finding f in an.Feed(l)) Add(f); };
                p.Start(cmd.StartsWith("\"") ? cmd : "cmd.exe /d /s /c \"" + cmd + "\"", cwd, env, o.MemMb, o.MaxProc); Stopwatch sw = Stopwatch.StartNew(); double lastCpu = 0, lastT = 0; Dictionary<int, PortHit> ports = new Dictionary<int, PortHit>();
                while (p.Running)
                {
                    Thread.Sleep(250); if (stop || limit > 0 && sw.Elapsed.TotalSeconds > limit) { p.Kill(); p.Drain(); return int.MinValue; } double t = sw.Elapsed.TotalSeconds; if (t - lastT < 1) continue; List<int> pids = p.Pids(); LiveStats s = new LiveStats { State = live == null ? "telepítés" : "fut", Seconds = t, Procs = pids.Count }; double cpu = p.CpuSeconds(); s.CpuPct = Math.Min(100, (cpu - lastCpu) / Math.Max(0.1, t - lastT) / Environment.ProcessorCount * 100); lastCpu = cpu; lastT = t;
                    foreach (int id in pids) try { using (Process x = Process.GetProcessById(id)) s.MemMb += x.PrivateMemorySize64 / 1048576.0; } catch { }
                    if (live != null) { r.PeakMemMb = Math.Max(r.PeakMemMb, s.MemMb); r.PeakProcesses = Math.Max(r.PeakProcesses, s.Procs); r.CpuSeconds = cpu; foreach (Tcp c in Tcp.All()) { if (!pids.Contains(c.Pid)) continue; if (c.Listen) { if (!ports.ContainsKey(c.Port)) { PortHit h = new PortHit { Port = c.Port, Address = c.Local }; ports[c.Port] = h; r.Ports.Add(h); Say("Nyitott port: " + c.Local + ":" + c.Port); PortFound(h, o); } } else if (c.Remote.Length > 0 && !c.Remote.StartsWith("127.") && !c.Remote.StartsWith("::1") && !r.Remotes.Contains(c.Remote) && r.Remotes.Count < 100) { r.Remotes.Add(c.Remote); Say("Kimenő kapcsolat: " + c.Remote); } } }
                    s.Ports = new List<PortHit>(r.Ports); s.Remotes = new List<string>(r.Remotes); if (Stats != null) Stats(s);
                }
                p.Drain(); return p.ExitCode;
            }
        }
        static int FreePort() { TcpListener l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }

        void PortFound(PortHit h, RunOptions o)
        {
            if (h.Address == "0.0.0.0" || h.Address == "::") Add(new Finding { RuleId = "run.exposed-port", Category = Category.Runtime, Severity = Severity.Low, Title = "Minden hálózati csatolón figyel: " + h.Port, Detail = "A program a helyi hálózatról is elérhető, nem csak erről a gépről.", Fix = "Fejlesztéskor a 127.0.0.1 címhez kösd." });
            ThreadPool.QueueUserWorkItem(delegate { try { Probe(h, o); } catch { } });
        }
        class Resp { public int Code; public string Body = ""; public WebHeaderCollection H; public double Ms; }
        static Resp Get(string url) { return Get(url, ""); }
        static Resp Get(string url, string origin)
        {
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 20000; q.AllowAutoRedirect = false; q.Proxy = null; q.UserAgent = "mantis-probe"; if (origin.Length > 0) q.Headers["Origin"] = origin; Stopwatch sw = Stopwatch.StartNew(); HttpWebResponse w; try { w = (HttpWebResponse)q.GetResponse(); } catch (WebException e) { w = e.Response as HttpWebResponse; if (w == null) return null; }
            using (w) using (StreamReader sr = new StreamReader(w.GetResponseStream())) { char[] b = new char[200000]; int n = sr.ReadBlock(b, 0, b.Length); return new Resp { Code = (int)w.StatusCode, H = w.Headers, Body = new string(b, 0, n), Ms = sw.Elapsed.TotalMilliseconds }; }
        }
        void Probe(PortHit h, RunOptions o)
        {
            string host = h.Address == "::1" ? "[::1]" : "127.0.0.1", u = "http://" + host + ":" + h.Port; Resp r = null; for (int i = 0; i < 6 && r == null && !stop; i++) { Thread.Sleep(500); r = Get(u + "/"); } if (r == null) return;
            h.Http = true; h.Url = u; h.Status = r.Code; h.Ms = r.Ms; h.Server = r.H["Server"] ?? ""; h.Title = WebUtility.HtmlDecode(Regex.Match(r.Body, @"<title[^>]*>([^<]*)", RegexOptions.IgnoreCase).Groups[1].Value.Trim()); Say("HTTP " + r.Code + " " + u + "/ (" + r.Ms.ToString("0") + " ms)"); Page(u + "/", r);
            if (o.Start.Command != "mantis:serve") { List<string> miss = new List<string>(); foreach (string k in new string[] { "Content-Security-Policy", "X-Content-Type-Options", "Referrer-Policy" }) if (r.H[k] == null) miss.Add(k); if (r.H["X-Frame-Options"] == null && (r.H["Content-Security-Policy"] ?? "").IndexOf("frame-ancestors") < 0) miss.Add("X-Frame-Options"); if (miss.Count > 0) Add(new Finding { RuleId = "run.security-headers", Category = Category.Security, Severity = Severity.Low, Title = "Hiányzó védelmi fejlécek", Detail = "A főoldal válaszából hiányzik: " + string.Join(", ", miss.ToArray()) + ". Éles környezetben a kiszolgáló elé tett proxy is pótolhatja.", Fix = "Állítsd be az alkalmazásban (például helmet) vagy a proxyban." }); }
            if (r.H["X-Powered-By"] != null) Add(new Finding { RuleId = "run.powered-by", Category = Category.Security, Severity = Severity.Info, Title = "A kiszolgáló elárulja a technológiáját", Detail = "X-Powered-By: " + r.H["X-Powered-By"], Fix = "Kapcsold ki a fejlécet." });
            foreach (string[] s in new string[][] { new string[] { "/.env", @"(?m)^\s*[A-Z][A-Z0-9_]+\s*=" }, new string[] { "/.git/HEAD", @"^ref: refs/|^[0-9a-f]{40}" }, new string[] { "/.git/config", @"(?m)^\[core\]" }, new string[] { "/.env.local", @"(?m)^\s*[A-Z][A-Z0-9_]+\s*=" }, new string[] { "/.env.production", @"(?m)^\s*[A-Z][A-Z0-9_]+\s*=" }, new string[] { "/.npmrc", @"_authToken|registry\s*=" }, new string[] { "/.htpasswd", @"(?m)^[^:\s]+:(\$|\{SHA\})" }, new string[] { "/appsettings.json", "\"(ConnectionStrings|Logging)\"\\s*:" }, new string[] { "/web.config", "<configuration" }, new string[] { "/docker-compose.yml", @"(?m)^services:" }, new string[] { "/backup.sql", @"CREATE TABLE|INSERT INTO" }, new string[] { "/dump.sql", @"CREATE TABLE|INSERT INTO" }, new string[] { "/phpinfo.php", @"PHP Version" }, new string[] { "/server-status", @"Apache Server Status" }, new string[] { "/actuator/env", "\"propertySources\"" }, new string[] { "/package.json", "\"(dependencies|scripts)\"\\s*:" }, new string[] { "/requirements.txt", @"(?m)^[\w-]+==" } }) { Resp x = Get(u + s[0]); if (x != null && x.Code == 200 && (s[0] == "/phpinfo.php" || s[0] == "/server-status" || x.Body.IndexOf("<html", StringComparison.OrdinalIgnoreCase) < 0) && Regex.IsMatch(x.Body, s[1])) Add(new Finding { RuleId = "run.exposed-file", Category = Category.Security, Severity = s[0].StartsWith("/.") || s[0].EndsWith(".sql") || s[0] == "/actuator/env" || s[0] == "/appsettings.json" ? Severity.Critical : Severity.Medium, Title = "Kívülről letölthető fájl: " + s[0], Detail = "A futó alkalmazás kiszolgálja a(z) " + u + s[0] + " címet.", Fix = "Csak külön, publikus mappát szolgálj ki, ne a projekt gyökerét." }); }
            Passive(u, r, o.Start.Command);
            if (o.ProbeRoutes) foreach (string p in Routes(Path.Combine(o.Root, o.Start.Dir.Replace('/', '\\')))) { if (stop) return; Resp x = Get(u + p); if (x == null) continue; Say("GET " + p + " → " + x.Code); Page(u + p, x); }
        }
        /// <summary>Ártalmatlan ellenőrzések: szokásos GET-kérések, támadó bemenet nélkül.</summary>
        void Passive(string u, Resp r, string cmd)
        {
            const string me = "https://mantis-proba.invalid"; Resp x = Get(u + "/", me); string ao = x == null ? "" : x.H["Access-Control-Allow-Origin"] ?? ""; if (ao == me) { bool cred = (x.H["Access-Control-Allow-Credentials"] ?? "").Trim().ToLowerInvariant() == "true"; Add(new Finding { RuleId = "run.cors-reflect", Category = Category.Security, Severity = cred ? Severity.High : Severity.Medium, Title = "Bármely webhely olvashatja a válaszokat (CORS)", Detail = "A kiszolgáló visszaküldte az ismeretlen „" + me + "” eredetet engedélyezettként" + (cred ? ", ráadásul sütikkel együtt: egy idegen oldal a belépett látogató nevében olvashat adatot." : "."), Proof = "Origin: " + me + " → Access-Control-Allow-Origin: " + ao + (cred ? ", Access-Control-Allow-Credentials: true" : ""), Fix = "Rögzített listából engedélyezd az eredeteket, ne a kérés fejlécét küldd vissza.", Reference = "https://cwe.mitre.org/data/definitions/942.html" }); }
            x = Get(u + "/mantis-nem-letezo-oldal"); string b = x == null ? "" : x.Body; string dbg = Regex.IsMatch(b, "Werkzeug Debugger|EVALEX\\s*=\\s*true") ? "Flask (Werkzeug) hibakereső" : b.Contains("DEBUG = True") && b.Contains("Django") ? "Django DEBUG = True" : Regex.IsMatch(b, "Whoops!? There was an error|class=\"Whoops|flareapp|ignition", RegexOptions.IgnoreCase) && b.Contains("<") ? "Laravel hibakereső oldal (APP_DEBUG)" : Regex.IsMatch(b, "Action Controller: Exception|Routing Error[\\s\\S]*Rails\\.root") ? "Rails fejlesztői hibaoldal" : b.Contains("DeveloperExceptionPage") ? "ASP.NET fejlesztői hibaoldal" : ""; if (dbg.Length > 0) Add(new Finding { RuleId = "run.debug-mode", Category = Category.Security, Severity = Severity.Medium, Title = "Bekapcsolt hibakereső mód: " + dbg, Detail = "Egy nem létező cím lekérésekor a fejlesztői hibaoldal jött vissza. Élesben ez belső útvonalakat és beállításokat mutat meg" + (dbg.StartsWith("Flask") ? ", a Werkzeug-konzolból pedig kód is futtatható." : "."), Fix = "Élesben kapcsold ki (FLASK_DEBUG, DEBUG, APP_DEBUG, ASPNETCORE_ENVIRONMENT=Production).", Reference = "https://cwe.mitre.org/data/definitions/489.html" });
            if (cmd != "mantis:serve" && Regex.IsMatch(r.Body, @"<title>\s*(Index of|Directory listing for)\s", RegexOptions.IgnoreCase)) Add(new Finding { RuleId = "run.dir-listing", Category = Category.Security, Severity = Severity.Medium, Title = "A kiszolgáló kilistázza a mappát", Detail = "A főoldalon a fájlok listája látszik, így bárki végigböngészheti a projektet.", Fix = "Kapcsold ki a mappalistázást, vagy tegyél ki index oldalt.", Reference = "https://cwe.mitre.org/data/definitions/548.html" });
            foreach (string p in new string[] { "/openapi.json", "/swagger/v1/swagger.json", "/api-docs", "/swagger.json", "/v3/api-docs" }) { if (stop) return; x = Get(u + p); if (x != null && x.Code == 200 && Regex.IsMatch(x.Body, "\"(openapi|swagger)\"\\s*:")) { Add(new Finding { RuleId = "run.api-docs", Category = Category.Security, Severity = Severity.Info, Title = "Nyilvános API-leírás: " + p, Detail = "A leírás minden végpontot felsorol. Ha ez belső API, élesben felesleges megmutatni.", Fix = "Élesben kapcsold ki, vagy tedd belépés mögé." }); break; } }
            if (!Regex.IsMatch(cmd, @"\bdev\b|watch|mantis:serve|vite(?! preview)") && !r.Body.Contains("/@vite/client")) { int n = 0; foreach (Match m in Regex.Matches(r.Body, @"<script[^>]+src=[""'](/[^""'?]+\.js)")) { if (++n > 3 || stop) break; x = Get(u + m.Groups[1].Value + ".map"); if (x != null && x.Code == 200 && x.Body.Contains("\"mappings\"")) { Add(new Finding { RuleId = "run.source-map", Category = Category.Security, Severity = Severity.Low, Title = "Letölthető forrástérkép: " + m.Groups[1].Value + ".map", Detail = "A forrástérképből az eredeti, olvasható kód visszaállítható.", Fix = "Éles buildnél kapcsold ki a sourcemapet, vagy ne töltsd fel." }); break; } } }
        }
        void Cookies(string p, Resp r)
        {
            string all = r.H["Set-Cookie"]; if (string.IsNullOrEmpty(all)) return; foreach (string k in Regex.Split(all, @",(?=\s*[^;,=\s]+=)")) { string n = k.Split('=')[0].Trim(); if (!Regex.IsMatch(n, "sess|sid|auth|token|jwt|login|remember", RegexOptions.IgnoreCase) || Regex.IsMatch(n, "csrf|xsrf", RegexOptions.IgnoreCase)) continue; List<string> miss = new List<string>(); if (!Regex.IsMatch(k, @";\s*httponly", RegexOptions.IgnoreCase)) miss.Add("HttpOnly"); if (!Regex.IsMatch(k, @";\s*samesite", RegexOptions.IgnoreCase)) miss.Add("SameSite"); if (miss.Count > 0) Add(new Finding { RuleId = "run.cookie-flags", Category = Category.Security, Severity = miss.Contains("HttpOnly") ? Severity.Medium : Severity.Low, Title = "Védtelen belépési süti: " + n, Detail = "A(z) " + p + " válaszában a(z) „" + n + "” sütiről hiányzik: " + string.Join(", ", miss.ToArray()) + "." + (miss.Contains("HttpOnly") ? " HttpOnly nélkül egy befecskendezett szkript el tudja olvasni." : ""), Fix = "Állítsd be: HttpOnly; Secure; SameSite=Lax.", Reference = "https://cwe.mitre.org/data/definitions/1004.html" }); }
        }
        void Page(string url, Resp r)
        {
            string p = new Uri(url).AbsolutePath; Cookies(p, r); if (r.Code >= 500) Add(new Finding { RuleId = "run.http-5xx", Category = Category.Runtime, Severity = Severity.High, Title = "Kiszolgálóhiba: GET " + p + " → " + r.Code, Detail = Util.Trunc(Regex.Replace(Regex.Replace(r.Body, "<[^>]+>", " "), @"\s+", " ").Trim(), 300), Fix = "Nézd meg a naplóban a kéréshez tartozó kivételt." });
            if (Regex.IsMatch(r.Body, @"Traceback \(most recent call last\)|\bat .+\(.+:\d+:\d+\)|Werkzeug Debugger|\bat [\w.]+\(.*\) in .+:line \d+")) Add(new Finding { RuleId = "run.stack-leak", Category = Category.Security, Severity = Severity.Medium, Title = "Hibakövetés a válaszban: " + p, Detail = "A látogató belső fájlneveket és kódrészletet lát.", Fix = "Élesben általános hibaoldalt adj, a részletek a naplóba kerüljenek." });
        }
        /// <summary>A forrásban deklarált, paraméter nélküli GET végpontok.</summary>
        public static List<string> Routes(string root)
        {
            List<string> l = new List<string>(); FileSet fs = FileSet.Walk(root, new ScanOptions(), null); Regex rx = new Regex(@"\b(?:app|router|server|fastify)\.get\(\s*['""`](/[^'""`]*)|@\w+\.(?:get|route)\(\s*['""](/[^'""]*)['""](?!.*methods\s*=\s*\[\s*['""]POST)|Map(?:Get)\(\s*""(/[^""]*)"); foreach (SourceFile f in fs.All) if (f.Text && !f.Minified && (f.Ext == ".js" || f.Ext == ".ts" || f.Ext == ".mjs" || f.Ext == ".cjs" || f.Ext == ".py" || f.Ext == ".cs") && !FileSet.IsTest(f.Rel)) { foreach (Match m in rx.Matches(Code.Blank(f))) { string p = m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value; if (p.Length > 1 && p.IndexOfAny(new char[] { ':', '<', '{', '*', '(' }) < 0 && !Regex.IsMatch(p, "logout|delete|remove|reset|shutdown|send", RegexOptions.IgnoreCase) && !l.Contains(p) && l.Count < 40) l.Add(p); } f.Release(); } return l;
        }
    }

    public class Tcp
    {
        [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr t, ref int n, bool order, int af, int cls, int r); public int Port, Pid; public string Local = "", Remote = ""; public bool Listen; static int P(int r) { return ((r & 0xFF) << 8) | ((r >> 8) & 0xFF); }
        public static List<Tcp> All()
        {
            List<Tcp> l = new List<Tcp>(); foreach (int af in new int[] { 2, 23 })
            {
                int n = 0; GetExtendedTcpTable(IntPtr.Zero, ref n, false, af, 5, 0); n += 16384; IntPtr b = Marshal.AllocHGlobal(n); try { if (GetExtendedTcpTable(b, ref n, false, af, 5, 0) != 0) continue; int c = Marshal.ReadInt32(b), sz = af == 2 ? 24 : 56; for (int i = 0; i < c; i++) { IntPtr p = IntPtr.Add(b, 4 + i * sz); Tcp t = new Tcp(); int st, rp; if (af == 2) { st = Marshal.ReadInt32(p); t.Local = new IPAddress((uint)Marshal.ReadInt32(p, 4)).ToString(); t.Port = P(Marshal.ReadInt32(p, 8)); t.Remote = new IPAddress((uint)Marshal.ReadInt32(p, 12)).ToString(); rp = P(Marshal.ReadInt32(p, 16)); t.Pid = Marshal.ReadInt32(p, 20); } else { byte[] a = new byte[16], q = new byte[16]; Marshal.Copy(p, a, 0, 16); Marshal.Copy(IntPtr.Add(p, 24), q, 0, 16); t.Local = new IPAddress(a).ToString(); t.Port = P(Marshal.ReadInt32(p, 20)); t.Remote = new IPAddress(q).ToString(); rp = P(Marshal.ReadInt32(p, 44)); st = Marshal.ReadInt32(p, 48); t.Pid = Marshal.ReadInt32(p, 52); } t.Listen = st == 2; if (st == 5 || st == 3) t.Remote += ":" + rp; else t.Remote = ""; l.Add(t); } } finally { Marshal.FreeHGlobal(b); }
            }
            return l;
        }
    }

    /// <summary>Hibák kiolvasása a program kimenetéből, a munkamásolat útvonalait a projekt fájljaira visszafordítva.</summary>
    public class LogAnalyzer
    {
        public string Map = ""; bool trace; string file = "", node = ""; int line, wait; static readonly Regex PyF = new Regex(@"^\s*File ""([^""]+)"", line (\d+)"), JsF = new Regex(@"(?:\(|\s|file:///)((?:[A-Za-z]:)[^():*?""<>|]+?\.\w+):(\d+)"), Err = new Regex(@"^(?:Uncaught |\[?\w*\]?\s*)?((?:[A-Z]\w*)?(?:Error|Exception))(?: \[\w+\])?: (.+)"), Cs = new Regex(@"^(.+?)\((\d+),\d+\): error (\w+): (.+?)(?: \[.*)?$");
        string Rel(string p) { p = p.Replace('/', '\\'); return p.StartsWith(Map + "\\", StringComparison.OrdinalIgnoreCase) && p.IndexOf("\\node_modules\\") < 0 && p.IndexOf("\\.venv\\") < 0 && p.IndexOf("\\venv\\") < 0 ? p.Substring(Map.Length + 1).Replace('\\', '/') : ""; }
        static Finding F(string id, Severity s, string t, string d, string fix, string file, int line) { return new Finding { RuleId = id, Category = Category.Runtime, Severity = s, Title = SecretModule.MaskLine(Util.Trunc(t, 160)), Detail = SecretModule.MaskLine(d), Fix = fix, File = file, Line = line }; }
        public List<Finding> Feed(string l)
        {
            List<Finding> o = new List<Finding>(); Match m; if (l.Length > 4000) return o;
            if (l.StartsWith("Traceback (most recent call last)")) { o.AddRange(Flush()); trace = true; file = ""; line = 0; return o; }
            if (trace) { if ((m = PyF.Match(l)).Success) { string r = Rel(m.Groups[1].Value); if (r.Length > 0) { file = r; line = int.Parse(m.Groups[2].Value); } return o; } if (l.Length > 0 && !char.IsWhiteSpace(l[0])) { trace = false; string x = l.Split(':')[0]; if (x == "KeyboardInterrupt") return o; o.Add(F("run.exception", Severity.High, "Kivétel: " + l, "Python-kivétel futás közben.", x.StartsWith("ModuleNotFound") ? "Hiányzó csomag: telepítsd, és vedd fel a requirements.txt-be." : "Kezeld a kivételt, vagy javítsd a kiváltó okot.", file, line)); } return o; }
            if (node.Length > 0) { if ((m = JsF.Match(l)).Success) { string r = Rel(m.Groups[1].Value); if (r.Length > 0) { file = r; line = int.Parse(m.Groups[2].Value); o.AddRange(Flush()); return o; } } if (--wait <= 0) o.AddRange(Flush()); else return o; }
            if ((m = Cs.Match(l)).Success) { o.Add(F("run.build-error", Severity.High, m.Groups[3].Value + ": " + m.Groups[4].Value, "Fordítási hiba.", "Javítsd a jelzett sort.", Rel(m.Groups[1].Value.Trim()), int.Parse(m.Groups[2].Value))); return o; }
            if (l.Contains("EADDRINUSE")) { o.Add(F("run.port-busy", Severity.Medium, "Foglalt port", l.Trim(), "A programban rögzített portot más használja; olvasd a PORT változóból.", "", 0)); return o; }
            if ((m = Regex.Match(l, @"(?:Module not found|Cannot find module|Can't resolve)[^'""]*['""]([^'""]+)['""]")).Success) { o.Add(F("run.module-missing", Severity.High, "Nem található modul: " + m.Groups[1].Value, l.Trim(), "Telepítsd a függőségeket, vagy javítsd az import útvonalát.", "", 0)); return o; }
            if (l.Contains("DeprecationWarning")) { o.Add(F("run.deprecation", Severity.Low, "Elavult hívás", l.Trim(), "Cseréld az ajánlott új megoldásra.", "", 0)); return o; }
            if ((m = Err.Match(l.Trim())).Success || (m = Regex.Match(l, @"Unhandled exception\. ([\w.]+): (.+)")).Success) { node = m.Groups[1].Value + ": " + m.Groups[2].Value; file = ""; line = 0; wait = 12; }
            return o;
        }
        public List<Finding> Flush() { List<Finding> o = new List<Finding>(); if (node.Length > 0) { o.Add(F("run.exception", Severity.High, "Kivétel: " + node, "Hiba a program kimenetében.", "Kezeld a kivételt, vagy javítsd a kiváltó okot.", file, line)); node = ""; } trace = false; return o; }
    }

    /// <summary>Csak olvasó fájlkiszolgáló statikus oldalakhoz; a homokozóban, külön folyamatként fut.</summary>
    public static class StaticServer
    {
        public static void Serve(string root, int port)
        {
            root = Path.GetFullPath(root).TrimEnd('\\'); TcpListener l = new TcpListener(IPAddress.Loopback, port); l.Start(); Console.WriteLine("http://127.0.0.1:" + port);
            while (true) { TcpClient c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(delegate { try { using (c) One(root, c); } catch { } }); }
        }
        static void One(string root, TcpClient c)
        {
            c.ReceiveTimeout = c.SendTimeout = 10000; NetworkStream s = c.GetStream(); StreamReader r = new StreamReader(s, Encoding.ASCII); string req = r.ReadLine() ?? ""; string h; while ((h = r.ReadLine()) != null && h.Length > 0) { } string[] p = req.Split(' '); int code = 200; byte[] body = null; string type = "application/octet-stream", rel = p.Length > 1 ? Uri.UnescapeDataString(p[1].Split('?', '#')[0]) : "/";
            if (p.Length < 2 || p[0] != "GET" && p[0] != "HEAD") code = 405; else { string f = Path.GetFullPath(root + "\\" + rel.Replace('/', '\\').TrimStart('\\')); if (!(f + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) || rel.Contains("/.")) code = 404; else { if (Directory.Exists(f)) f = Path.Combine(f, "index.html"); if (File.Exists(f)) { body = File.ReadAllBytes(f); string e = Path.GetExtension(f).ToLowerInvariant(); type = e == ".html" ? "text/html; charset=utf-8" : e == ".css" ? "text/css" : e == ".js" || e == ".mjs" ? "text/javascript" : e == ".json" ? "application/json" : e == ".svg" ? "image/svg+xml" : e == ".png" ? "image/png" : e == ".jpg" ? "image/jpeg" : type; } else code = 404; } }
            Console.WriteLine(p[0] + " " + rel + " " + code); if (body == null) body = Encoding.UTF8.GetBytes(code.ToString()); byte[] hd = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " X\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n"); s.Write(hd, 0, hd.Length); if (p[0] != "HEAD") s.Write(body, 0, body.Length);
        }
    }
}
