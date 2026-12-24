// Összegző: egyetlen .md, amely elmondja, mi a baj, hol van, és mivel javítható. A receptek: rules\fixes\fixes.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    public static class Summary
    {
        class Recipe { public string Name = "", With = "", Lang = "", Bad = "", Good = ""; public List<string> Steps = new List<string>(); }
        class Group { public string Id, Title; public Recipe R; public List<Finding> Items = new List<Finding>(); public Severity Sev; public Confidence Conf; public int Count; public bool Named; }
        const int MaxPlaces = 30;

        static Dictionary<string, Recipe> Load(string rulesDir)
        {
            Dictionary<string, Recipe> d = new Dictionary<string, Recipe>(); string f = Path.Combine(rulesDir, @"fixes\fixes.json"); if (!File.Exists(f)) return d;
            foreach (object o in Json.List(Json.Parse(Json.Relax(File.ReadAllText(f))), "fixes")) { Recipe r = new Recipe { Name = Json.Str(o, "name"), With = Json.Str(o, "with"), Lang = Json.Str(o, "lang"), Bad = Json.Str(o, "bad"), Good = Json.Str(o, "good") }; foreach (object s in Json.List(o, "steps")) r.Steps.Add(Convert.ToString(s)); d[Json.Str(o, "id")] = r; }
            return d;
        }

        static List<Group> Groups(ScanReport r, Dictionary<string, Recipe> rec)
        {
            List<Group> l = new List<Group>(); Dictionary<string, Group> by = new Dictionary<string, Group>();
            foreach (Finding f in r.Findings)
            {
                Recipe q; if (!rec.TryGetValue(f.RuleId, out q)) q = new Recipe(); string nm = q.Name.Length > 0 ? q.Name : f.Group, k = f.RuleId + (nm.Length > 0 ? "" : "|" + f.Title); Group g; if (!by.TryGetValue(k, out g)) { g = by[k] = new Group { Id = f.RuleId, Title = nm.Length > 0 ? nm : f.Title, R = q, Named = nm.Length > 0 }; l.Add(g); }
                g.Items.Add(f); if (f.Severity > g.Sev) g.Sev = f.Severity; if (f.Confidence > g.Conf) g.Conf = f.Confidence; g.Count += f.RuleId == "dep.vulnerable" ? 1 : Math.Max(1, f.Count);
            }
            List<Group> src = new List<Group>(l); l.Sort(delegate (Group a, Group b) { int c = b.Sev.CompareTo(a.Sev); if (c != 0) return c; c = b.Conf.CompareTo(a.Conf); return c != 0 ? c : src.IndexOf(a).CompareTo(src.IndexOf(b)); }); return l;
        }

        // ------------------------------------------------------------------ szöveg: a projektből jövő rész nem hozhat saját jelölést
        public static string M(string s) { return Regex.Replace((s ?? "").Replace("\r", ""), @"([\\`*\[\]<>|])", @"\$1"); }
        static string Tick(string s) { s = (s ?? "").Replace("\n", " ").Replace("\r", ""); int run = 0, max = 0; foreach (char c in s) { run = c == '`' ? run + 1 : 0; if (run > max) max = run; } string t = new string('`', max + 1); return max > 0 ? t + " " + s + " " + t : t + s + t; }
        static string Fence(string lang, string s) { string t = "```"; while (s.Contains(t)) t += "`"; return "\n" + t + lang + "\n" + s.Trim('\n') + "\n" + t + "\n"; }
        static string Link(ScanReport r, Finding f, bool relative) { return Link(r, f.File, f.Line, relative); }
        static string Link(ScanReport r, string file, int line, bool relative)
        {
            string[] p = file.Split('/'); for (int i = 0; i < p.Length; i++) p[i] = Uri.EscapeDataString(p[i]).Replace("(", "%28").Replace(")", "%29").Replace("'", "%27"); string u = string.Join("/", p) + (line > 0 ? "#L" + line : "");
            return "[" + M(file + (line > 0 ? ":" + line : "")) + "](" + (relative ? u : new Uri(r.Root.TrimEnd('\\') + "\\").AbsoluteUri.Replace("(", "%28").Replace(")", "%29") + u) + ")";
        }
        static string Block(string detail)
        {
            string[] l = (detail ?? "").Replace("\r", "").Split('\n'); StringBuilder b = new StringBuilder(); if (l.Length == 1) return M(l[0]) + "\n"; bool bullets = l[0].StartsWith("•"); if (!bullets) return M(l[0]) + "\n" + Fence("", string.Join("\n", l, 1, l.Length - 1));
            string rest = ""; foreach (string x in l) if (x.StartsWith("•")) b.Append("- " + M(x.TrimStart('•', ' ')) + "\n"); else rest += (rest.Length > 0 ? " " : "") + x; return b + (rest.Length > 0 ? "\n" + M(rest) + "\n" : "");
        }

        // ------------------------------------------------------------------ csomagparancsok
        static ProjectUnit UnitOf(ScanReport r, Dependency d) { return r.Project.Units.Find(delegate (ProjectUnit u) { return u.Manifest == d.Manifest; }); }
        /// <summary>Beilleszthető parancs a csomaghoz; üres, ha a név vagy a változat nem szabályos (idegen projektből jön, nem kerülhet így parancsba).</summary>
        static string Cmd(ScanReport r, Dependency d, string ver, bool remove)
        {
            if (d == null || !Regex.IsMatch(d.Name, @"^@?[A-Za-z0-9][\w.\-]*(/[\w.\-]+)*$") || ver.Length > 0 && !Regex.IsMatch(ver, @"^[0-9A-Za-z][0-9A-Za-z.\-+]*$")) return "";
            if (d.Ecosystem == "npm")
            {
                ProjectUnit u = UnitOf(r, d); string pm = u != null && u.PackageManager.Length > 0 ? u.PackageManager : "npm"; Func<string, string> q = delegate (string s) { return s.StartsWith("@") ? "\"" + s + "\"" : s; };
                if (remove) return pm + (pm == "npm" ? " uninstall " : " remove ") + q(d.Name); if (d.Transitive || ver.Length == 0) return pm + (pm == "yarn" ? " upgrade " : " update ") + q(d.Name) + (ver.Length > 0 ? "   # cél: legalább " + ver : "");
                SemVer was = SemVer.Parse(d.Exact.Length > 0 ? d.Exact : SemVer.LowerBound(d.Requested)), to = SemVer.Parse(ver); return pm + (pm == "npm" ? " install " : " add ") + (d.Dev ? pm == "bun" ? "-d " : "-D " : "") + q(d.Name + "@" + ver) + (was != null && to != null && to.Major > was.Major ? "   # főverzió-váltás: előbb olvasd el a változásnaplót" : "");
            }
            if (remove || ver.Length == 0) return ""; if (d.Ecosystem == "PyPI") return "python -m pip install --upgrade \"" + d.Name + ">=" + ver + "\"   # és írd át itt is: " + d.Manifest.Replace("\n", ""); if (d.Ecosystem == "NuGet") return "dotnet add package " + d.Name + " --version " + ver; if (d.Ecosystem == "crates.io") return "cargo update -p " + d.Name + "   # cél: legalább " + ver; if (d.Ecosystem == "Go") return "go get " + d.Name + "@v" + ver.TrimStart('v'); return "";
        }
        static void Commands(StringBuilder b, ScanReport r, string rule)
        {
            SortedDictionary<string, List<string>> dirs = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            List<string> held = new List<string>(); foreach (Finding f in r.Findings) if (f.RuleId == rule && f.Dep != null) { if (f.Blocked.Length > 0) { string x = "- " + M(f.Dep.Name) + ": " + M(f.Fix); if (!held.Contains(x)) held.Add(x); continue; } string c = Cmd(r, f.Dep, f.FixVersion, rule == "dep.unused"); if (c.Length == 0 || rule == "dep.vulnerable" && f.FixVersion.Length == 0) continue; string m = f.Dep.Manifest, k = m.Contains("/") ? m.Substring(0, m.LastIndexOf('/')) : ""; if (!dirs.ContainsKey(k)) dirs[k] = new List<string>(); Match um = Regex.Match(c, @"^(\w+) (update|upgrade) (\S+)"); if (um.Success && f.Dep.Ecosystem == "npm") { string head = um.Groups[1].Value + " " + um.Groups[2].Value; int at = dirs[k].FindIndex(delegate (string z) { return z.StartsWith(head + " "); }); if (at < 0) { dirs[k].Insert(0, head); at = 0; } foreach (string nm in (f.Also + " " + um.Groups[3].Value).Split(' ')) if (nm.Length > 0 && Regex.IsMatch(nm, @"^""?@?[\w.\-]+(/[\w.\-]+)?""?$")) { string qn = nm.StartsWith("@") ? "\"" + nm + "\"" : nm; if (!(dirs[k][at] + " ").Contains(" " + qn + " ")) dirs[k][at] += " " + qn; } continue; } if (!dirs[k].Contains(c)) dirs[k].Add(c); }
            foreach (KeyValuePair<string, List<string>> kv in dirs) b.Append("\nItt futtasd: " + (kv.Key.Length > 0 ? Tick(kv.Key) + " mappa" : "a projekt gyökere") + "\n" + Fence("sh", string.Join("\n", kv.Value.ToArray()))); if (held.Count > 0) b.Append("\nEzeknél a sima frissítés nem elég, mert egy másik csomag régi változathoz köti őket:\n\n" + string.Join("\n", held.ToArray()) + "\n");
        }

        // ------------------------------------------------------------------ a dokumentum
        static string Verdict(ScanReport r)
        {
            int c = r.Count(Severity.Critical), h = r.Count(Severity.High), m = r.Count(Severity.Medium), sure = r.Findings.FindAll(delegate (Finding f) { return f.Severity >= Severity.High && f.Confidence > Confidence.Low; }).Count;
            if (c + h > 0) return (c > 0 ? c + " kritikus" + (h > 0 ? " és " + h + " magas kockázatú" : "") : "Kritikus hiba nincs, de van " + h + " magas kockázatú") + " találat. Ezekkel kezdd" + (sure < c + h ? "; közülük " + (c + h - sure) + " csak gyanú, azokat előbb nézd meg a kódban" : "") + "."; if (m > 0) return "Kritikus vagy magas kockázatú hiba nincs. " + m + " közepes találatot érdemes javítani.";
            return r.Findings.Count > 0 ? "Komoly hibát nem találtam, csak apróbb rendeznivalót." : "Nem találtam hibát.";
        }
        /// <param name="relative">true: a hivatkozások a projekt gyökeréhez képest értendők (a projektbe mentett példányhoz); false: teljes file:// címek.</param>
        public static string Write(ScanReport r, bool relative, string rulesDir)
        {
            Dictionary<string, Recipe> rec; string warn = ""; try { rec = Load(rulesDir); } catch (Exception ex) { rec = new Dictionary<string, Recipe>(); warn = "A javítási receptek nem olvashatók: " + ex.Message; }
            List<Group> gs = Groups(r, rec); StringBuilder b = new StringBuilder("# Összegzés: " + M(r.Project.Name) + "\n\n" + r.Finished.ToString("yyyy-MM-dd HH:mm") + " · " + M(r.Project.Summary()) + " · " + r.Project.FileCount + " fájl · " + r.Project.LineCount + " sor · MANTIS " + r.Version + "\n");
            b.Append("\n## Röviden\n\n**" + r.Score + " / 100 pont.** " + Verdict(r) + "\n\n| Kritikus | Magas | Közepes | Alacsony | Infó |\n|---|---|---|---|---|\n| " + r.Count(Severity.Critical) + " | " + r.Count(Severity.High) + " | " + r.Count(Severity.Medium) + " | " + r.Count(Severity.Low) + " | " + r.Count(Severity.Info) + " |\n");
            if (warn.Length > 0) b.Append("\n> " + M(warn) + "\n"); foreach (ModuleResult m in r.Modules) if (m.State != "ok") b.Append("\n> **Hiányos vizsgálat:** " + M(m.Name + " nem futott le teljesen. " + m.Message) + "\n"); foreach (string n in r.Project.Notes) b.Append("\n> " + M(n) + "\n"); if (!r.Online) b.Append("\n> A hálózati ellenőrzés ki volt kapcsolva: az elavult és a sebezhető csomagok nincsenek benne.\n");
            int ai = r.Findings.FindAll(delegate (Finding f) { return f.Ai != null && f.Ai.Has; }).Count, no = r.Findings.FindAll(delegate (Finding f) { return f.Ai != null && f.Ai.Verdict == "false"; }).Count; if (ai > 0) b.Append("\n> ✨ Auri (nyelvi modell) " + ai + " találatról mondott véleményt" + (no > 0 ? ", ebből " + no + " szerinte nem hiba" : "") + ". Tévedhet, ezért a pontszám, a sorrend és a súlyosság nem veszi figyelembe.\n");
            if (gs.Count > 0) { b.Append("\n## Teendők, fontossági sorrendben\n\n| # | Mi a baj | Hány | Súlyosság | Bizonyosság | Mivel javítható |\n|---|---|---|---|---|---|\n"); for (int i = 0; i < gs.Count; i++) b.Append("| " + (i + 1) + " | " + M(gs[i].Title) + " | " + gs[i].Count + " | " + Names.Of(gs[i].Sev) + " | " + Names.Of(gs[i].Conf) + " | " + M(gs[i].R.With.Length > 0 ? gs[i].R.With : Util.Trunc(gs[i].Items[0].Fix, 60)) + " |\n"); }

            StringBuilder q = new StringBuilder(); Commands(q, r, "dep.vulnerable"); if (q.Length > 0) b.Append("\n## Gyors parancsok\n\nEzek a sebezhető csomagokat javítják. Előtte mentsd a munkádat (git commit), utána futtasd a teszteket.\n" + q);

            if (gs.Count > 0) b.Append("\n## Részletesen\n");
            for (int i = 0; i < gs.Count; i++)
            {
                Group g = gs[i]; Finding f0 = g.Items[0]; bool same = g.Items.TrueForAll(delegate (Finding f) { return f.Detail == f0.Detail; }), titled = g.Named;
                b.Append("\n### " + (i + 1) + ". " + M(g.Title) + "\n\n" + Names.Of(g.Sev) + " · " + Names.Of(g.Conf) + " · " + Names.Of(f0.Category) + " · " + Tick(g.Id) + "\n"); if (same) b.Append("\n**Mi a baj?** " + Block(f0.Detail));
                bool sameFix = g.Items.TrueForAll(delegate (Finding f) { return f.Fix == f0.Fix; }); b.Append("\n**Mivel javítható?** " + M(sameFix ? f0.Fix : g.R.With) + "\n"); if (g.R.Steps.Count > 0) { b.Append("\n"); foreach (string s in g.R.Steps) b.Append("- " + M(s) + "\n"); }
                if (g.R.Bad.Length > 0) b.Append("\nEhelyett:\n" + Fence(g.R.Lang, g.R.Bad)); if (g.R.Good.Length > 0) b.Append(g.R.Bad.Length > 0 ? "\nÍgy:\n" + Fence(g.R.Lang, g.R.Good) : Fence(g.R.Lang, g.R.Good)); if (g.Id == "dep.unused") Commands(b, r, g.Id);
                if (g.Items.Exists(delegate (Finding f) { return f.File.Length > 0; }) || !same)
                {
                    b.Append("\n**Hol van?**\n\n"); int n = 0;
                    foreach (Finding f in g.Items)
                    {
                        if (++n > MaxPlaces) { b.Append("- …és még " + (g.Items.Count - MaxPlaces) + " találat: a Jelentés fülön mind ott van.\n"); break; }
                        List<string> p = new List<string>(); if (titled) p.Add("**" + M(f.Title) + "**"); if (f.File.Length > 0) p.Add(Link(r, f, relative) + (f.Count > 1 && !f.RuleId.StartsWith("dep.") ? " és további " + (f.Count - 1) + " hely ebben a fájlban" : "")); if (f.Snippet.Length > 0) p.Add(Tick(Util.Trunc(f.Snippet, 110)));
                        if (!same) p.Add(M(Util.Trunc(f.Detail.Replace("\n", " ").TrimStart('•', ' ').Replace(" • ", "; "), 420))); if (!sameFix) p.Add("**" + M(f.Fix) + "**"); if (f.Trace.Count > 0) { List<string> w = new List<string>(); string prev = ""; foreach (TraceStep t in f.Trace) if (t.Where != prev) { w.Add(Link(r, t.File, t.Line, relative)); prev = t.Where; } p.Add((f.Category == Category.Dependency ? "így kerül be: " : "útja: ") + string.Join(" → ", w.ToArray())); } if (f.Proof.Length > 0) p.Add("**élő próbával igazolva**"); if (f.Attack.Length > 0) p.Add("támadás: " + Tick(Util.Trunc(f.Attack, 120))); if (f.Ai != null && f.Ai.Has) p.Add("✨ " + M(f.Ai.Label + ": " + f.Ai.Reason)); b.Append("- " + string.Join(" · ", p.ToArray()) + "\n");
                    }
                }
                if (f0.Reference.StartsWith("https://") && !titled) b.Append("\n[Bővebb leírás](" + f0.Reference.Replace("(", "%28").Replace(")", "%29").Replace(" ", "%20") + ")\n");
            }

            List<Dependency> up = new List<Dependency>(); HashSet<string> seen = new HashSet<string>(); foreach (Dependency d in r.Dependencies) if (!d.Transitive && d.Latest.Length > 0 && d.Exact.Length > 0 && SemVer.Compare(d.Exact, d.Latest) < 0 && seen.Add(d.Name + "|" + d.Exact)) up.Add(d);
            if (up.Count > 0) { b.Append("\n## Frissíthető csomagok (" + up.Count + ")\n\n| Csomag | Most | Legújabb | Ugrás |\n|---|---|---|---|\n"); foreach (Dependency d in up) { SemVer x = SemVer.Parse(d.Exact), y = SemVer.Parse(d.Latest); b.Append("| " + M(d.Name) + (d.Dev ? " (fejlesztői)" : "") + " | " + M(d.Exact) + " | " + M(d.Latest) + " | " + (x != null && y != null && y.Major > x.Major ? "főverzió: olvasd el a változásnaplót" : "kisebb") + " |\n"); } }

            if (r.Review.Count > 0)
            {
                b.Append("\n## Amit embernek kell átnéznie\n\nEzekről gép nem tudja eldönteni, hogy helyesek-e. Nyisd meg a helyeket, és válaszolj a kérdésre.\n"); foreach (ReviewItem x in r.Review) { b.Append("\n### " + M(x.Title) + " (" + x.Total + ")\n\n**Kérdés:** " + M(x.Check) + "\n\n"); int n = 0; foreach (TraceStep t in x.Places) { if (++n > 20) break; b.Append("- " + Link(r, t.File, t.Line, relative) + (t.Note.Length > 0 ? " · " + M(t.Note) : "") + (t.Code.Length > 0 ? " · " + Tick(Util.Trunc(t.Code, 90)) : "") + "\n"); } if (x.Total > 20) b.Append("- …és még " + (x.Total - 20) + " hely" + (x.Total > ReviewItem.Max ? "" : ": a HTML-jelentésben mind ott van") + "\n"); }
            }

            if (r.Connections.Count > 0)
            {
                b.Append("\n## Mihez kapcsolódik a projekt?\n\n| Cél | Fajta | Megjegyzés | Hol |\n|---|---|---|---|\n"); int n = 0; foreach (Connection x in r.Connections) { if (x.Kind == "hivatkozás") continue; if (++n > 80) break; List<string> w = new List<string>(); foreach (TraceStep t in x.Places) if (w.Count < 4) w.Add(Link(r, t.File, t.Line, relative)); b.Append("| " + M(x.Target) + " | " + M(x.Kind) + " | " + M(x.Note) + " | " + string.Join(", ", w.ToArray()) + (x.Places.Count > 4 ? " és még " + (x.Places.Count - 4) : "") + " |\n"); }
                if (r.Run != null && r.Run.Remotes.Count > 0) b.Append("\nFutás közben ide csatlakozott: " + M(string.Join(", ", r.Run.Remotes.ToArray())) + "\n");
            }
            b.Append("\n## A projektről\n\n"); foreach (ProjectUnit u in r.Project.Units) b.Append("- **" + M(u.Dir.Length > 0 ? u.Dir : "gyökér") + ":** " + M(u.Kind) + (u.Frameworks.Count > 0 ? ", " + M(string.Join(", ", u.Frameworks.ToArray())) : "") + (u.PackageManager.Length > 0 ? ", " + M(u.PackageManager) : "") + "\n"); foreach (StartCandidate s in r.Project.Starts) b.Append("- Indítható így: " + Tick(s.Label) + (s.Dir.Length > 0 ? " (" + M(s.Dir) + ")" : "") + "\n");
            if (r.Run != null) { b.Append("\n## Próbafuttatás\n\n" + Tick(r.Run.Command) + " → " + M(r.Run.State) + (r.Run.ExitCode.HasValue ? ", kilépési kód: " + r.Run.ExitCode : "") + " · " + r.Run.Seconds.ToString("0") + " mp · legfeljebb " + r.Run.PeakMemMb.ToString("0") + " MB memória\n"); if (r.Run.Ports.Count > 0) { b.Append("\n"); foreach (PortHit p in r.Run.Ports) b.Append("- Port: " + p.Port + (p.Http ? ", HTTP " + p.Status + (p.Title.Length > 0 ? ", „" + M(p.Title) + "”" : "") : "") + "\n"); } }
            else b.Append("\nA program nem lett elindítva, ezért a futás közbeni hibák nincsenek benne. Az Élő futás fülön pótolható.\n");
            b.Append("\n## Mit néztem át?\n\n| Lépés | Eredmény |\n|---|---|\n"); foreach (ModuleResult m in r.Modules) b.Append("| " + M(m.Name) + " | " + (m.State == "ok" ? "" : "hiányos: ") + M(m.Message) + " |\n");
            b.Append("\nA JavaScript-, TypeScript-, Python-, C#-, PHP-, Java- és Go-kódban MANTIS az adatok útját követi, a többi nyelvben mintákat keres. Az üzleti logikából csak a gyakori, felismerhető hibákat jelzi; a többihez az „Amit embernek kell átnéznie” lista mutatja, hol és mit nézz meg. A futó programon csak ártalmatlan kéréseket küld, támadó bemenetet nem. Egyik módszer sem talál meg mindent, és téves találat is lehet köztük. Javítás után vizsgáld meg újra a projektet.\n"); return b.ToString();
        }
    }
}
