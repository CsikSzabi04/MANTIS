// A futószalag: a modulok sorban futnak, egy modul hibája nem állítja meg a többit.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;

namespace Mantis.Core
{
    public class Cancelled : Exception { public Cancelled() : base(Loc.T("megszakítva")) { } }

    /// <summary>Amit egy modul lát: a projekt, a fájlok, a beállítások, és ahová a találatait teszi.</summary>
    public class ScanContext
    {
        public ScanOptions Options; public ScanReport Report; public FileSet Files; public Action<string> Progress; public Func<bool> IsCancelled; public int Added; /// <summary>tábla, művelet, oszlop → a migrációk szerint a böngészőből írható-e.</summary>
        public Func<string, string, string, bool> DbWrite; /// <summary>fájl → importált modulok és soruk, az értelmezőtől.</summary>
        public Dictionary<string, List<KeyValuePair<string, int>>> Imports = new Dictionary<string, List<KeyValuePair<string, int>>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>fájl → hosszú szövegliterálok helye (sor, oszlop, sor, oszlop); fájl → a követő elemző által lefedett szabályok.</summary>
        public Dictionary<string, List<int[]>> Texts = new Dictionary<string, List<int[]>>(StringComparer.OrdinalIgnoreCase); public Dictionary<string, HashSet<string>> Covered = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>A kód megjegyzések és hosszú idézett szövegek nélkül; a sorok és oszlopok helye nem változik.</summary>
        public string Code(SourceFile f)
        {
            string t = Mantis.Core.Code.Blank(f); List<int[]> l; if (!Texts.TryGetValue(f.Rel, out l)) return t; string[] s = t.Split('\n'); foreach (int[] r in l) for (int i = r[0]; i <= r[2] && i < s.Length; i++) { int a = i == r[0] ? r[1] : 0, b = Math.Min(s[i].Length, i == r[2] ? r[3] : s[i].Length); if (a < b) s[i] = s[i].Substring(0, a) + new string(' ', b - a) + s[i].Substring(b); } return string.Join("\n", s);
        }
        public ProjectInfo Project { get { return Report.Project; } }
        public void Add(Finding f) { lock (Report.Findings) { Report.Findings.Add(f); Added++; } }
        public void Say(string s) { if (Progress != null) Progress(s); }
        public void Check() { if (IsCancelled != null && IsCancelled()) throw new Cancelled(); }
    }

    public interface IScanModule
    {
        string Id { get; }
        string Name { get; }
        /// <summary>Visszatérési érték: rövid összegzés a felületnek (pl. „128 fájl”).</summary>
        string Run(ScanContext c);
    }

    public class Engine
    {
        public const string Version = "0.3.1";
        public readonly List<IScanModule> Modules = new List<IScanModule>();
        /// <summary>Modul állapotváltozása: (modul, "run" | "ok" | "error" | "skip").</summary>
        public Action<ModuleResult> ModuleChanged; public Action<string> Progress; volatile bool cancel;

        static Engine() { try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); } catch { try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { } } ServicePointManager.DefaultConnectionLimit = 24; }

        public Engine()
        {
            Modules.Add(new DiscoveryModule()); Modules.Add(new DependencyModule()); Modules.Add(new SecretModule()); Tools.PlainInput(); Modules.Add(new FlowModule()); Modules.Add(new RuleModule()); Modules.Add(new LeakModule()); Modules.Add(new ConfigModule()); Modules.Add(new ConnectionModule()); Modules.Add(new LogicModule()); Modules.Add(new SyntaxModule()); Modules.Add(new DeadFileModule());
        }

        public void Cancel() { cancel = true; }

        public static string DefaultRulesDir { get { return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "rules"); } }

        public ScanReport Scan(ScanOptions o)
        {
            if (string.IsNullOrEmpty(o.Root) || !Directory.Exists(o.Root)) throw new DirectoryNotFoundException(Loc.T("A mappa nem található: ") + o.Root);
            cancel = false; if (o.RulesDir.Length == 0) o.RulesDir = DefaultRulesDir;
            string root = Path.GetFullPath(o.Root); if (root.Length > 3) root = root.TrimEnd('\\', '/'); o.Root = root;
            ScanReport r = new ScanReport { Root = root, Started = DateTime.Now, Online = o.Online }; r.Id = r.Started.ToString("yyyyMMdd-HHmmss");
            ScanContext c = new ScanContext { Options = o, Report = r, Progress = Progress, IsCancelled = delegate { return cancel; } };
            foreach (IScanModule m in Modules)
            {
                ModuleResult mr = new ModuleResult { Id = m.Id, Name = m.Name, State = "run" }; if (cancel) { mr.State = "skip"; mr.Message = Loc.T("megszakítva"); r.Modules.Add(mr); Notify(mr); continue; }
                r.Modules.Add(mr); Notify(mr); int before = c.Added, had = r.Findings.Count; Stopwatch sw = Stopwatch.StartNew();
                try { mr.Message = m.Run(c) ?? ""; mr.State = "ok"; }
                catch (Cancelled) { mr.State = "skip"; mr.Message = Loc.T("megszakítva"); }
                catch (Exception ex) { mr.State = "error"; mr.Message = ex.GetType().Name + ": " + ex.Message; if (Environment.GetEnvironmentVariable("MANTIS_DEBUG") == "1") Console.Error.WriteLine(ex); }
                mr.Findings = Math.Max(c.Added - before, r.Findings.Count - had); mr.Seconds = sw.Elapsed.TotalSeconds; Notify(mr);
            }
            if (c.Files != null) { List<string> ch = new List<string>(); HashSet<string> gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (SourceFile f in c.Files.All) try { if (!File.Exists(f.Full)) { gone.Add(f.Rel); ch.Add(f.Rel); } else if (File.GetLastWriteTime(f.Full) > r.Started) ch.Add(f.Rel); } catch { } if (gone.Count > 0) r.Findings.RemoveAll(delegate (Finding f) { return gone.Contains(f.File); }); if (ch.Count > 0) r.Project.Notes.Add("Vizsgálat közben " + ch.Count + " fájl megváltozott vagy eltűnt (" + string.Join(", ", ch.GetRange(0, Math.Min(4, ch.Count)).ToArray()) + (ch.Count > 4 ? "…" : "") + "). Ezeknél az eredmény keverék lehet: ha más program épp nem dolgozik a projekten, vizsgáld meg újra."); }
            r.Sort(); r.Finished = DateTime.Now; return r;
        }
        void Notify(ModuleResult m) { if (ModuleChanged != null) ModuleChanged(m); }
    }
}
