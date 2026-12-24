// mantis-cli: ugyanaz a motor felület nélkül (szkriptekhez, CI-hez, teszteléshez).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Mantis.Core;

static class Program
{
    const string Help = "MANTIS " + Engine.Version + "\n\n  mantis-cli scan <mappa> [--offline] [--out <mappa>] [--run [sorszám]] [--seconds 20] [--install] [--routes] [--no-env] [--fail-on high] [--ai [darab]]\n  mantis-cli serve <mappa> --port <szám>\n\n--ai: a biztonsági találatokról Auri véleményét is megkérdezi (alapból legfeljebb 20-ról, a súlyosabbakkal kezdve).\n      A találat kódrészletét kitakart titkokkal elküldi. Kulcs: MANTIS_AI_KEY, más cím: MANTIS_AI_URL környezeti változó.\n      A kilépési kódon nem változtat.\n\nKilépési kód: 0 rendben, 1 a --fail-on szintet elérő találat, 2 hiba.";
    static string Opt(List<string> a, string k, string d) { int i = a.IndexOf(k); return i >= 0 && i + 1 < a.Count && !a[i + 1].StartsWith("--") ? a[i + 1] : d; }
    static void Ask(List<string> a, ScanReport r)
    {
        string url = Environment.GetEnvironmentVariable("MANTIS_AI_URL"), key = Environment.GetEnvironmentVariable("MANTIS_AI_KEY"); if (string.IsNullOrEmpty(url)) url = AiClient.DefaultUrl; int max; if (!int.TryParse(Opt(a, "--ai", "20"), out max) || max < 1) max = 20;
        if (a.Contains("--offline") && !AiClient.IsLocal(url)) { Console.Error.WriteLine("Auri: --offline mellett nem kérdezem meg, mert ahhoz kódrészletet kellene kiküldeni."); return; } if (string.IsNullOrEmpty(key) && !AiClient.IsLocal(url)) { Console.Error.WriteLine("Auri: hiányzik a kulcs (MANTIS_AI_KEY környezeti változó)."); return; }
        try
        {
            List<Finding> l = r.Findings.FindAll(delegate (Finding f) { return f.Severity > Severity.Info && AiQuestion.WhyNot(f).Length == 0; }); if (l.Count > max) l.RemoveRange(max, l.Count - max); string o = Opt(a, "--out", ""); AiCache c = new AiCache(Path.Combine(o.Length > 0 ? o : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"), "auri-cache.json"));
            AiClient ai = new AiClient(url, key); object gate = new object(); string end = ai.Run(r, l, c, false, delegate (Finding f) { lock (gate) Console.WriteLine("  ✨ " + (f.Ai.Has ? f.Ai.Short.PadRight(12) : "nincs válasz") + " " + f.RuleId + "  " + f.Where + "  " + f.Ai.Reason); }); Console.WriteLine("  Auri: " + l.Count + " találat, " + ai.Sent + " kérés" + (ai.Left >= 0 ? ", mára maradt " + ai.Left : "")); if (end.Length > 0) Console.Error.WriteLine("Auri: " + end);
        }
        catch (AiError ex) { Console.Error.WriteLine("Auri: " + ex.Message); }
    }
    static int Main(string[] argv)
    {
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch { } List<string> a = new List<string>(argv);
        try
        {
            if (a.Count >= 2 && a[0] == "serve") { StaticServer.Serve(a[1], int.Parse(Opt(a, "--port", "8080"))); return 0; } if (a.Count < 2 || a[0] != "scan") { Console.WriteLine(Help); return a.Count == 0 || a[0] == "--help" ? 0 : 2; }
            Engine e = new Engine(); e.ModuleChanged = delegate (ModuleResult m) { if (m.State != "run") Console.WriteLine("  " + (m.State == "ok" ? "✓" : "✗") + " " + m.Name.PadRight(22) + m.Findings.ToString().PadLeft(4) + " találat  " + m.Seconds.ToString("0.0") + " mp  " + m.Message); }; Console.WriteLine("MANTIS vizsgálat: " + a[1]); ScanReport r = e.Scan(new ScanOptions { Root = a[1], Online = !a.Contains("--offline") });
            if (a.Contains("--run")) { int n = int.Parse(Opt(a, "--run", "1")) - 1; if (r.Project.Starts.Count == 0) Console.WriteLine("Nincs felismert indítóparancs."); else { ProjectRunner pr = new ProjectRunner { Log = delegate (string l, int k) { Console.WriteLine((k == 2 ? "" : "  | ") + l); } }; Console.CancelKeyPress += delegate (object o, ConsoleCancelEventArgs x) { x.Cancel = true; pr.Stop(); }; r.Run = pr.Run(new RunOptions { Root = r.Root, Start = r.Project.Starts[Math.Max(0, Math.Min(n, r.Project.Starts.Count - 1))], Install = a.Contains("--install"), ProbeRoutes = a.Contains("--routes"), WithEnv = !a.Contains("--no-env"), Seconds = int.Parse(Opt(a, "--seconds", "20")) }, r.Findings); r.Sort(); r.Finished = DateTime.Now; } }
            if (a.Contains("--ai")) Ask(a, r);
            string dir = Reports.Save(r, Opt(a, "--out", Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"data\reports"))); Console.WriteLine("\n" + r.Project.Summary() + " · " + r.Score + "/100"); foreach (StartCandidate s in r.Project.Starts) Console.WriteLine("  indítható: " + s.Label); Console.WriteLine(); foreach (Finding f in r.Findings) Console.WriteLine("[" + Names.Of(f.Severity) + "] " + f.Title + (f.File.Length > 0 ? "  (" + f.Where + ")" : "") + (f.Ai != null && f.Ai.Has ? "  ✨ " + f.Ai.Short : "")); Console.WriteLine("\nJelentés: " + Path.Combine(dir, "report.html"));
            Severity lim; string fo = Opt(a, "--fail-on", ""); return fo.Length > 0 && Enum.TryParse<Severity>(fo, true, out lim) && r.Findings.Exists(delegate (Finding f) { return f.Severity >= lim; }) ? 1 : 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("Hiba: " + ex.Message); if (Environment.GetEnvironmentVariable("MANTIS_DEBUG") == "1") Console.Error.WriteLine(ex); return 2; }
    }
}
