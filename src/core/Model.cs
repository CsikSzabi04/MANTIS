// A motor közös adatmodellje: minden modul Finding-okat ad, a jelentés ezekből épül.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Mantis.Core
{
    public enum Severity { Info = 0, Low = 1, Medium = 2, High = 3, Critical = 4 }
    public enum Category { Security, Secret, Dependency, CodeError, Runtime, DeadFile, Quality, Config }
    /// <summary>Mennyire biztos a találat: Low = csak gyanú, kézzel ellenőrizendő.</summary>
    public enum Confidence { Low = 0, Medium = 1, High = 2 }

    /// <summary>Az érték útjának egy állomása a belépéstől a veszélyes hívásig.</summary>
    public class TraceStep { public string File = "", Code = "", Note = ""; public int Line; public string Where { get { return Line > 0 ? File + ":" + Line : File; } } }

    /// <summary>Amihez a projekt kapcsolódik: külső cím, szolgáltatás vagy adatbázis.</summary>
    public class Connection { public string Target = "", Kind = "", Note = ""; public List<TraceStep> Places = new List<TraceStep>(); }

    /// <summary>Amit gép nem tud eldönteni: hol és mit kérdezzen meg egy ember.</summary>
    public class ReviewItem
    {
        public const int Max = 60; public string Area = "", Title = "", Check = ""; public int Total; public List<TraceStep> Places = new List<TraceStep>(); public ReviewItem(string area, string title, string check) { Area = area; Title = title; Check = check; }
        public void Add(string file, int line, string code, string note) { Total++; if (Places.Count < Max) Places.Add(new TraceStep { File = file, Line = line, Code = SecretModule.MaskLine(Util.Trunc(code.Trim(), 160)), Note = note }); }
        public void Add(SourceFile f, int line, string code, string note) { Add(f.Rel, line, code, note); }
    }

    public class Finding
    {
        public string RuleId = "", Title = "", Detail = "", Fix = "", File = "", Snippet = "", Reference = "";
        public Severity Severity; public Category Category; public Confidence Confidence = Confidence.High; public int Line, Count = 1;
        /// <summary>Csomagtalálatnál: melyik csomag, és melyik változat javítja. Ebből készül az összegző javítóparancsa.</summary>
        public Dependency Dep; public string FixVersion = ""; /// <summary>Ha nem üres: a szülőcsomag nem engedi a javított változatot, ezért sima frissítés nem elég.</summary>
        public string Blocked = ""; /// <summary>Ezt a szülőcsomagot is frissíteni kell vele, hogy a javított változat bekerüljön.</summary>
        public string Also = "";
        /// <summary>Group: közös cím az összegzőben. Attack: hogyan használná ki egy támadó. Proof: élő próbával igazolt bizonyíték.</summary>
        public string Group = "", Attack = "", Proof = ""; public List<TraceStep> Trace = new List<TraceStep>();
        /// <summary>A nyelvi modell véleménye, ha a felhasználó megkérdezte. Nem változtat a súlyosságon, a sorrenden és a pontszámon.</summary>
        public Opinion Ai;

        public string Where { get { return File.Length == 0 ? "" : Line > 0 ? File + ":" + Line : File; } }
        /// <summary>Sorszámtól független azonosító, hogy két vizsgálat összevethető legyen.</summary>
        public string Fingerprint { get { return Util.Hash(RuleId + "|" + File + "|" + Snippet + "|" + Title); } }
    }

    public class Dependency
    {
        public string Name = "", Ecosystem = "", Requested = "", Installed = "", Latest = "", Manifest = "", Deprecated = ""; public int Line; public bool Dev, Transitive, Local;
        /// <summary>A pontosan ismert változat (zárolófájlból, vagy pontosan rögzített kérésből); üres, ha csak tartomány ismert.</summary>
        public string Exact { get { return Installed.Length > 0 ? Installed : SemVer.IsExact(Requested) ? SemVer.Clean(Requested) : ""; } }
    }

    /// <summary>Egy lehetséges indítóparancs. A motor sosem indítja el magától: a hívó (felhasználó) választ.</summary>
    public class StartCandidate
    {
        public string Label = "", Command = "", Dir = "", Kind = "", Tool = "", Install = "", Why = ""; public bool Web, ToolFound = true, NeedsInstall; public override string ToString() { return Label; }
    }

    /// <summary>Egy önálló egység a projektben (gyökér, vagy monorepó-csomag).</summary>
    public class ProjectUnit
    {
        public string Dir = "", Name = "", Kind = "", PackageManager = "", Manifest = ""; public List<string> Frameworks = new List<string>(), EntryPoints = new List<string>();
    }

    public class ProjectInfo
    {
        public string Root = "", Name = ""; public List<ProjectUnit> Units = new List<ProjectUnit>(); public List<StartCandidate> Starts = new List<StartCandidate>();
        public SortedDictionary<string, int> Languages = new SortedDictionary<string, int>(); public int FileCount, LineCount; public long Bytes; public bool IsGit, Truncated; public List<string> Notes = new List<string>(), EnvFiles = new List<string>();
        public bool Has(string kind) { return Units.Exists(delegate (ProjectUnit u) { return u.Kind == kind; }); }
        public string Summary()
        {
            List<string> l = new List<string>(); foreach (ProjectUnit u in Units) { if (!l.Contains(u.Kind)) l.Add(u.Kind); foreach (string f in u.Frameworks) if (!l.Contains(f)) l.Add(f); }
            return l.Count == 0 ? Loc.T("ismeretlen típus") : string.Join(" · ", l.ToArray());
        }
    }

    public class ModuleResult { public string Id = "", Name = "", State = "ok", Message = ""; public int Findings; public double Seconds; }

    public class PortHit { public int Port; public string Address = "", Url = "", Title = "", Server = ""; public int Status; public double Ms; public bool Http; }

    public class RunResult
    {
        public string Command = "", Dir = "", Isolation = "", State = "", ExitReason = ""; public int? ExitCode; public double Seconds, PeakMemMb, CpuSeconds; public int PeakProcesses, LogLines;
        public List<PortHit> Ports = new List<PortHit>(); public List<string> Remotes = new List<string>(), LogTail = new List<string>();
    }

    public class ScanReport
    {
        public string Version = Engine.Version, Root = "", Id = ""; public DateTime Started, Finished; public ProjectInfo Project = new ProjectInfo(); public List<Dependency> Dependencies = new List<Dependency>(); public List<Connection> Connections = new List<Connection>(); public List<ReviewItem> Review = new List<ReviewItem>(); public List<Finding> Findings = new List<Finding>(); public List<ModuleResult> Modules = new List<ModuleResult>(); public RunResult Run; public bool Online;

        public int Count(Severity s) { int n = 0; foreach (Finding f in Findings) if (f.Severity == s) n++; return n; }
        /// <summary>0–100. Kockázati súly: kritikus 25, magas 10, közepes 3, alacsony 0,5; a valószínű 0,6-szoros, a gyanú és a fejlesztői csomag negyedannyi; szabályonként legfeljebb 3 találat számít. Pont = 100·e^(−súly/60), így nem ragad le nullán. Tájékozódásra való, nem minősítés.</summary>
        public int Score
        {
            get
            {
                Dictionary<string, int> per = new Dictionary<string, int>(); double s = 0;
                foreach (Finding f in Findings)
                {
                    int n; per.TryGetValue(f.RuleId, out n); per[f.RuleId] = n + 1; if (n >= 3) continue;
                    double w = f.Severity == Severity.Critical ? 25 : f.Severity == Severity.High ? 10 : f.Severity == Severity.Medium ? 3 : f.Severity == Severity.Low ? 0.5 : 0; w *= f.Confidence == Confidence.Low ? 0.25 : f.Confidence == Confidence.Medium ? 0.6 : 1; if (f.Dep != null && f.Dep.Dev && f.RuleId != "dep.malicious") w *= 0.25; s += w;
                }
                return (int)Math.Round(100 * Math.Exp(-s / 60));
            }
        }
        public void Sort()
        {
            Findings.Sort(delegate (Finding a, Finding b)
            {
                int c = b.Severity.CompareTo(a.Severity); if (c != 0) return c; c = b.Confidence.CompareTo(a.Confidence); if (c != 0) return c; c = a.Category.CompareTo(b.Category); if (c != 0) return c;
                c = string.CompareOrdinal(a.RuleId, b.RuleId); if (c != 0) return c; c = string.Compare(a.File, b.File, StringComparison.OrdinalIgnoreCase); return c != 0 ? c : a.Line.CompareTo(b.Line);
            });
        }
    }

    public class ScanOptions
    {
        public string Root = "", RulesDir = ""; public bool Online = true; public int MaxFiles = 40000; public long MaxTextBytes = 1500000;
    }

    public static class Names
    {
        public static string Of(Severity s) { return s == Severity.Critical ? Loc.T("Kritikus") : s == Severity.High ? Loc.T("Magas") : s == Severity.Medium ? Loc.T("Közepes") : s == Severity.Low ? Loc.T("Alacsony") : Loc.T("Infó"); }
        public static string Of(Confidence c) { return c == Confidence.High ? Loc.T("biztos") : c == Confidence.Medium ? Loc.T("valószínű") : Loc.T("gyanú"); }
        public static string Of(Category c)
        {
            switch (c)
            {
                case Category.Security: return Loc.T("Biztonság"); case Category.Secret: return Loc.T("Titkok"); case Category.Dependency: return Loc.T("Függőségek"); case Category.CodeError: return Loc.T("Kódhibák");
                case Category.Runtime: return Loc.T("Futásidő"); case Category.DeadFile: return Loc.T("Felesleges fájlok"); case Category.Quality: return Loc.T("Kódminőség"); default: return Loc.T("Beállítások");
            }
        }
    }

    public static class Util
    {
        public static string Hash(string s) { using (SHA1 h = SHA1.Create()) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(s)), 8); }
        public static string Hex(byte[] b, int n) { StringBuilder sb = new StringBuilder(); for (int i = 0; i < n && i < b.Length; i++) sb.Append(b[i].ToString("x2")); return sb.ToString(); }
        public static string Trunc(string s, int n) { return s != null && s.Length > n ? s.Substring(0, n - 1) + "…" : s ?? ""; }
        public static string Size(long b) { if (b < 1024) return b + " B"; double v = b / 1024.0; string[] u = { "KB", "MB", "GB" }; int i = 0; while (v >= 1024 && i < 2) { v /= 1024; i++; } return v.ToString(v >= 100 ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + u[i]; }
    }
}
