// Függőségek: elavult, sebezhető, visszavont, rögzítetlen csomagok. Hálózatra csak a csomag neve és változata megy ki.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Mantis.Core
{
    static class Web
    {
        public static string Get(string url, string post) { return Get(url, post, ""); }
        public static string Get(string url, string post, string accept)
        {
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "mantis-scan/" + Engine.Version; if (accept.Length > 0) q.Accept = accept; q.Timeout = q.ReadWriteTimeout = 15000; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (post != null) { q.Method = "POST"; q.ContentType = "application/json"; byte[] b = Encoding.UTF8.GetBytes(post); using (Stream s = q.GetRequestStream()) s.Write(b, 0, b.Length); }
            using (WebResponse r = q.GetResponse()) using (StreamReader sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
        }
        /// <summary>Párhuzamos feldolgozás 10 szálon; az elemek hibáit megszámolja.</summary>
        public static int Each<T>(List<T> items, Action check, Action<T> work)
        {
            int next = -1, fail = 0; List<Thread> ts = new List<Thread>(); bool stop = false;
            for (int i = 0; i < Math.Min(10, items.Count); i++) { Thread t = new Thread(delegate () { int k; while (!stop && (k = Interlocked.Increment(ref next)) < items.Count) try { work(items[k]); } catch { Interlocked.Increment(ref fail); } }) { IsBackground = true }; t.Start(); ts.Add(t); }
            try { foreach (Thread t in ts) while (!t.Join(200)) check(); } catch { stop = true; throw; }
            return fail;
        }
    }

    public class DependencyModule : IScanModule
    {
        public string Id { get { return "deps"; } } public string Name { get { return "Függőségek"; } }

        public string Run(ScanContext c)
        {
            List<Dependency> deps = Manifests.ReadAll(c.Files, c.Report.Findings); c.Report.Dependencies = deps; List<Dependency> direct = deps.FindAll(delegate (Dependency d) { return !d.Transitive; });
            foreach (ProjectUnit u in c.Project.Units) if (u.Kind == "Node.js" && !HasLock(c, u.Dir) && direct.Exists(delegate (Dependency d) { return d.Manifest == u.Manifest; }))
                c.Add(new Finding { RuleId = "dep.no-lockfile", Category = Category.Dependency, Severity = Severity.Medium, File = u.Manifest, Title = "Nincs zárolófájl", Detail = "A package.json mellett nincs package-lock.json / pnpm-lock.yaml / yarn.lock, így minden telepítés más változatokat hozhat.", Fix = "Futtasd a csomagkezelő telepítését, és a létrejött zárolófájlt is tedd verziókövetés alá." });
            foreach (Dependency d in direct)
            {
                string r = d.Requested.Trim(); if (d.Local || d.Ecosystem == "Go") { if (r.StartsWith("http://") || r.StartsWith("git://")) Dep(c, d, "dep.insecure-source", Severity.High, "Titkosítatlan csomagforrás: " + d.Name, "A csomag titkosítatlan címről települ: " + r, "Használj https címet vagy regiszterből telepített változatot."); continue; }
                if (r == "*" || r == "latest" || r == "x" || (r.Length == 0 && d.Installed.Length == 0)) Dep(c, d, "dep.unpinned", d.Dev ? Severity.Low : Severity.Medium, "Rögzítetlen változat: " + d.Name, "A kért változat „" + (r.Length == 0 ? "bármi" : r) + "”, ezért egy hibás vagy rosszindulatú új kiadás észrevétlenül bekerülhet.", "Adj meg konkrét változatot vagy szűk tartományt.");
            }
            if (!c.Options.Online) return direct.Count + " közvetlen csomag (hálózati ellenőrzés kikapcsolva)";
            bool priv = PrivateNpm(c); List<Dependency> ask = direct.FindAll(delegate (Dependency d) { return !d.Local && (d.Ecosystem == "npm" && !priv || d.Ecosystem == "PyPI" || d.Ecosystem == "NuGet"); });
            c.Say("Csomagregiszterek lekérdezése (" + ask.Count + ")"); int fail = Web.Each(ask, c.Check, Lookup); foreach (Dependency d in ask) Outdated(c, d);
            int minor = ask.FindAll(delegate (Dependency d) { return d.Latest.Length > 0 && Cur(d).Length > 0 && SemVer.Compare(Cur(d), d.Latest) < 0 && SemVer.Parse(Cur(d)).Major == SemVer.Parse(d.Latest).Major; }).Count;
            if (minor > 0) c.Add(new Finding { RuleId = "dep.minor-updates", Category = Category.Dependency, Severity = Severity.Info, Title = minor + " csomaghoz van kisebb frissítés", Detail = "Főverzió-váltás nélküli frissítések; a részletek a függőségi táblában.", Fix = "Frissítsd őket egyben, majd futtasd a teszteket.", Count = minor });
            string osv; try { osv = Osv(c, deps, priv) + " sebezhető csomag"; } catch (Cancelled) { throw; } catch (Exception ex) { osv = "a sebezhetőségi adatbázis nem érhető el: " + ex.Message; c.Project.Notes.Add("Sebezhetőség-ellenőrzés nem futott le: " + ex.Message); }
            if (fail > 0) c.Project.Notes.Add(fail + " csomag adatai nem voltak lekérdezhetők (nem publikus csomag vagy hálózati hiba)."); if (priv) c.Project.Notes.Add("Egyedi npm-regiszter: a csomagneveket nem küldtem el a nyilvános npm-nek.");
            return direct.Count + " közvetlen, " + (deps.Count - direct.Count) + " közvetett csomag; " + osv;
        }
        static bool HasLock(ScanContext c, string dir) { for (string d = dir; ; d = d.Contains("/") ? d.Substring(0, d.LastIndexOf('/')) : "") { if (Manifests.HasLockHere(c.Files, d)) return true; if (d.Length == 0) return false; } }
        static bool PrivateNpm(ScanContext c) { foreach (SourceFile f in c.Files.All) if (f.Name == ".npmrc" && Regex.IsMatch(f.ReadAll(), @"registry\s*=\s*(?!https://registry\.npmjs\.org)\S+")) return true; return false; }
        static string Cur(Dependency d) { return d.Exact.Length > 0 ? d.Exact : SemVer.LowerBound(d.Requested); }
        static void Dep(ScanContext c, Dependency d, string id, Severity s, string title, string detail, string fix) { c.Add(new Finding { RuleId = id, Category = Category.Dependency, Severity = s, File = d.Manifest, Line = d.Line, Title = title, Detail = detail, Fix = fix, Dep = d, FixVersion = id == "dep.outdated" ? d.Latest : "" }); }

        static void Lookup(Dependency d)
        {
            if (d.Ecosystem == "npm") { d.Latest = Json.Str(Json.Parse(Web.Get("https://registry.npmjs.org/" + d.Name + "/latest", null)), "version"); if (d.Exact.Length > 0) d.Deprecated = Json.Str(Json.Parse(Web.Get("https://registry.npmjs.org/" + d.Name + "/" + d.Exact, null)), "deprecated"); }
            else if (d.Ecosystem == "PyPI") d.Latest = Json.Str(Json.Parse(Web.Get("https://pypi.org/pypi/" + d.Name + "/json", null)), "info", "version");
            else { string best = ""; foreach (object v in Json.List(Json.Parse(Web.Get("https://api.nuget.org/v3-flatcontainer/" + d.Name.ToLowerInvariant() + "/index.json", null)), "versions")) if (Convert.ToString(v).IndexOf('-') < 0) best = Convert.ToString(v); d.Latest = best; }
        }
        static void Outdated(ScanContext c, Dependency d)
        {
            if (d.Deprecated.Length > 0) Dep(c, d, "dep.deprecated", Severity.Medium, "Visszavont csomag: " + d.Name + " " + d.Exact, "A készítő üzenete: " + Util.Trunc(d.Deprecated, 300), "Válts az ajánlott utódra.");
            SemVer a = SemVer.Parse(Cur(d)), b = SemVer.Parse(d.Latest); if (a == null || b == null || a.CompareTo(b) >= 0 || b.Major <= a.Major) return; int gap = b.Major - a.Major;
            Dep(c, d, "dep.outdated", Severity.Info, "Elavult csomag: " + d.Name + " " + Cur(d) + " → " + d.Latest, gap + " főverzióval van lemaradva" + (d.Exact.Length == 0 ? " (a kért tartomány alsó határa alapján)" : "") + ".", "Ez önmagában nem hiba. Ha frissíted, egyszerre csak egyet, a változásnapló elolvasása után, mert a főverzió eltörheti a programot.");
        }

        // ------------------------------------------------------------------ OSV.dev
        static int Osv(ScanContext c, List<Dependency> deps, bool priv)
        {
            Dictionary<string, Dependency> uniq = new Dictionary<string, Dependency>(); foreach (Dependency d in deps) { if (d.Exact.Length == 0 || d.Local) continue; string k = d.Ecosystem + "|" + d.Name + "|" + d.Exact; if (!uniq.ContainsKey(k) || uniq[k].Transitive) uniq[k] = d; }
            List<Dependency> l = new List<Dependency>(uniq.Values); Dictionary<Dependency, List<string>> hits = new Dictionary<Dependency, List<string>>(); c.Say("Ismert sebezhetőségek keresése (" + l.Count + " csomag)");
            for (int i = 0; i < l.Count; i += 500)
            {
                c.Check(); List<object> q = new List<object>(); for (int k = i; k < Math.Min(l.Count, i + 500); k++) q.Add(new Dictionary<string, object> { { "version", l[k].Exact }, { "package", new Dictionary<string, object> { { "name", l[k].Name }, { "ecosystem", l[k].Ecosystem } } } });
                List<object> res = Json.List(Json.Parse(Web.Get("https://api.osv.dev/v1/querybatch", Json.Write(new Dictionary<string, object> { { "queries", q } }))), "results");
                for (int k = 0; k < res.Count; k++) { List<string> ids = new List<string>(); foreach (object v in Json.List(res[k], "vulns")) ids.Add(Json.Str(v, "id")); if (ids.Count > 0) hits[l[i + k]] = ids; }
            }
            List<string> all = new List<string>(); foreach (List<string> x in hits.Values) foreach (string id in x) if (!all.Contains(id) && all.Count < 300) all.Add(id); Dictionary<string, object> info = new Dictionary<string, object>();
            Web.Each(all, c.Check, delegate (string id) { object o = Json.Parse(Web.Get("https://api.osv.dev/v1/vulns/" + id, null)); lock (info) info[id] = o; });
            Dictionary<string, LockGraph> locks = new Dictionary<string, LockGraph>(); int n = 0; foreach (KeyValuePair<Dependency, List<string>> h in hits)
            {
                Dependency d = h.Key; Severity max = Severity.Info; string fix = ""; StringBuilder sb = new StringBuilder(); HashSet<string> seen = new HashSet<string>(); int cnt = 0; string first = ""; bool mal = false;
                h.Value.Sort(delegate (string a, string b) { return (b.StartsWith("GHSA") ? 1 : 0) - (a.StartsWith("GHSA") ? 1 : 0); });
                foreach (string id in h.Value)
                {
                    object v; if (!info.TryGetValue(id, out v)) v = null; bool dup = seen.Contains(id); seen.Add(id); foreach (object al in Json.List(v, "aliases")) if (!seen.Add(Convert.ToString(al))) dup = true; if (dup) continue; if (Json.Str(v, "withdrawn").Length > 0) continue;
                    Severity s = Sev(v); if (id.StartsWith("MAL-")) { mal = true; s = Severity.Critical; } if (s > max) max = s; cnt++; if (first.Length == 0) first = id; string fx = Fixed(v, d); if (fx.Length > 0 && SemVer.Compare(fx, fix) > 0) fix = fx; if (cnt <= 6) sb.Append("• " + id + " (" + Names.Of(s) + "): " + Util.Trunc(Json.Str(v, "summary"), 150) + "\n");
                }
                if (cnt == 0) continue; n++; if (cnt > 6) sb.Append("• …és még " + (cnt - 6)); string ctx = ""; if (!mal) { if (d.Dev) { max = (Severity)Math.Min((int)Severity.Medium, Math.Max((int)Severity.Low, (int)max - 1)); ctx = "\nCsak fejlesztéskor használt csomag, az éles programba nem kerül bele, ezért enyhébb."; } else if (d.Transitive && max == Severity.Critical) { max = Severity.High; } }
                LockGraph g = null; if (d.Ecosystem == "npm" && !locks.TryGetValue(d.Manifest, out g)) g = locks[d.Manifest] = LockGraph.Load(c.Files, d.Manifest); List<TraceStep> chain = g != null && d.Transitive ? g.Chain(d.Name, d.Exact, deps) : new List<TraceStep>(); int ll = g != null && d.Transitive ? g.LineOf(d.Name, d.Exact) : 0; string via = ""; foreach (TraceStep t in chain) via += (via.Length > 0 ? " → " : "") + t.Code.Split(' ')[0]; if (via.Length > 0 && !via.Contains("→")) via = "";
                string root = chain.Count > 0 ? chain[0].Code.Split(' ')[0] : d.Name, blocked = "", also = "", major = "", unused = mal || d.Dev || d.Ecosystem != "npm" ? "" : Unused(c, d, root); if (unused.Length > 0) { max = Severity.Low; ctx = "\n" + unused; }
                if (g != null && d.Transitive && fix.Length > 0) foreach (LockGraph.Holder w in g.Holders(d.Name, d.Exact)) if (!SemVer.Satisfies(fix, w.Range)) { string up = priv || w.Root ? "" : Parent(g, w, d.Name, fix, ref major); if (up.Length > 0) { if (!(" " + also + " ").Contains(" " + w.Name + " ")) also += (also.Length > 0 ? " " : "") + w.Name; } else { blocked = w.Name + " (" + w.Range + ")"; also = ""; break; } }
                Finding vf = new Finding { RuleId = mal ? "dep.malicious" : "dep.vulnerable", Category = Category.Dependency, Severity = max, File = ll > 0 ? g.File : d.Manifest, Line = ll > 0 ? ll : d.Line, Title = (mal ? "Kártevő csomag: " : "Sebezhető csomag: ") + d.Name + " " + d.Exact + " (" + cnt + ")", Detail = sb.ToString().Trim() + (d.Transitive ? "\nKözvetett függőség" + (via.Length > 0 ? ", így kerül be: " + via + "." : ": egy másik csomag hozza be.") : "") + ctx + (mal ? "" : "\nA telepített változat biztosan érintett; azt, hogy a hibás részt a te programod használja-e, nem tudom igazolni."), Confidence = mal ? Confidence.High : Confidence.Medium, Blocked = blocked, Also = also, Fix = mal ? "Azonnal távolítsd el. Ha már telepítve volt, cserélj le minden kulcsot és jelszót, ami ezen a gépen elérhető volt." : blocked.Length > 0 ? "A javított változat: " + fix + ", de a(z) " + blocked + " régebbihez köti, és a megengedett tartományban nincs olyan kiadása, amely ezt feloldaná. " + (major.StartsWith("=") ? "A package.json pontos változatot rögzít belőle. Emeld meg, ez már a javítottat hozza, főverzió-váltás nélkül: npm install " + major.Substring(1) + "." : major.Length > 0 ? "A(z) " + major + " már jó változatot hoz, de az főverzió-váltás." : "Nézd meg, van-e ennek újabb főverziója: " + root + ".") + " Végső megoldásként a package.json „overrides” részében írhatod elő: \"" + d.Name + "\": \"" + fix + "\"; utána teszteld, mert a szülőcsomag nem erre készült." : also.Length > 0 ? "Ezekkel együtt frissítsd, mert azok újabb kiadása már a javított változatot hozza: npm update " + also + " " + d.Name + " (cél: legalább " + fix + ")." : fix.Length > 0 ? "Frissíts legalább erre: " + fix + (via.Length > 0 ? ". Ha a frissítés nem hozza magával, ezt frissítsd: " + chain[0].Code.Split(' ')[0] : "") : "Még nincs javított kiadás: keress alternatívát.", Reference = "https://osv.dev/vulnerability/" + first, Count = cnt, Dep = d, FixVersion = fix, Trace = chain }; c.Add(vf);
            }
            return n;
        }
        static readonly Dictionary<string, object> docs = new Dictionary<string, object>();
        /// <summary>A szülőcsomag legújabb, a mostani tartományokba beleférő kiadása, amely már engedi a javított változatot; üres, ha nincs ilyen. major: a legújabb főverzió, ha az jó.</summary>
        static string Parent(LockGraph g, LockGraph.Holder p, string child, string fix, ref string major)
        {
            object doc; lock (docs) if (!docs.TryGetValue(p.Name, out doc)) { try { doc = Json.Parse(Web.Get("https://registry.npmjs.org/" + p.Name.Replace("/", "%2f"), null, "application/vnd.npm.install-v1+json")); } catch { doc = null; } docs[p.Name] = doc; } if (doc == null) return "";
            List<LockGraph.Holder> up = g.Holders(p.Name, p.Version); string best = "", top = Json.Str(doc, "dist-tags", "latest"); foreach (KeyValuePair<string, object> v in Json.Map(doc, "versions")) { if (v.Key.IndexOf('-') >= 0 || Json.Str(v.Value, "deprecated").Length > 0 || SemVer.Compare(v.Key, p.Version) <= 0 || best.Length > 0 && SemVer.Compare(v.Key, best) <= 0 || !up.TrueForAll(delegate (LockGraph.Holder h) { return SemVer.Satisfies(v.Key, h.Range); })) continue; best = v.Key; }
            if (best.Length > 0 && Frees(doc, best, child, fix)) return best; SemVer pv = SemVer.Parse(p.Version); string same = ""; if (pv != null) foreach (KeyValuePair<string, object> v in Json.Map(doc, "versions")) { SemVer q = SemVer.Parse(v.Key); if (q == null || q.Major != pv.Major || v.Key.IndexOf('-') >= 0 || SemVer.Compare(v.Key, p.Version) <= 0 || same.Length > 0 && SemVer.Compare(v.Key, same) <= 0) continue; same = v.Key; }
            if (same.Length > 0 && Frees(doc, same, child, fix) && up.Exists(delegate (LockGraph.Holder h) { return h.Root; })) { major = "=" + p.Name + "@" + same; return ""; } if (top.Length > 0 && SemVer.Compare(top, p.Version) > 0 && Frees(doc, top, child, fix) && up.Exists(delegate (LockGraph.Holder h) { return h.Root; })) major = p.Name + " " + top; return "";
        }
        static bool Frees(object doc, string ver, string child, string fix) { object r; return !Json.Map(doc, "versions", ver, "dependencies").TryGetValue(child, out r) || SemVer.Satisfies(fix, Convert.ToString(r)); }
        static readonly Regex NodeOnly = new Regex(@"^(cross-spawn|tar|undici|@fastify/busboy|busboy|glob|execa|which|send|serve-static|express|body-parser|proxy-addr|finalhandler|raw-body|ws|node-fetch|sharp|esbuild|chokidar|braces|micromatch|multer|formidable|http-proxy\w*|simple-git|shell-quote|node-forge|fast-xml-parser|adm-zip|unzipper|rimraf|make-dir|minizlib|npm|pm2|nodemailer)$");
        /// <summary>Miért nem érinti az éles programot a hiba; üres, ha érintheti, vagy nem tudom kizárni.</summary>
        static string Unused(ScanContext c, Dependency d, string root)
        {
            string dir = d.Manifest.Contains("/") ? d.Manifest.Substring(0, d.Manifest.LastIndexOf('/') + 1) : ""; if (d.Name == "proxy-addr") { bool set = false, net = false; foreach (SourceFile f in c.Files.All) if (Js(f) && f.Rel.StartsWith(dir)) { string t = Code.Blank(f); f.Release(); foreach (Match m in Regex.Matches(t, @"['""]trust proxy['""]\s*,\s*([^\n]*)|proxyaddr\s*\(|proxy-addr")) { set = true; if (!Regex.IsMatch(m.Groups[1].Value, @"^(true|false|\d+)\s*\)")) net = true; } } return net ? "" : "A hiba csak akkor él, ha a „trust proxy” beállítás alhálózatokat sorol fel. A kódban " + (set ? "nem ilyen érték van" : "nincs ilyen beállítás") + ", ezért enyhébb."; }
            if (!NodeOnly.IsMatch(d.Name)) return ""; ProjectUnit u = c.Project.Units.Find(delegate (ProjectUnit x) { return x.Manifest == d.Manifest; }); if (u == null || !u.Frameworks.Exists(delegate (string x) { return Regex.IsMatch(x, "vite|react|vue|svelte|angular|preact|solid", RegexOptions.IgnoreCase); }) || u.Frameworks.Exists(delegate (string x) { return Regex.IsMatch(x, "next|nuxt|remix|kit|astro|electron|express|nest|fastify", RegexOptions.IgnoreCase); })) return "";
            int web = 0; Regex imp = new Regex(@"(?:from\s*|import\s*\(?\s*|require\(\s*)['""]" + Regex.Escape(root) + @"(?:/[^'""]*)?['""]"); foreach (SourceFile f in c.Files.All) { if (!Js(f) || !f.Rel.StartsWith(dir) || FileSet.IsTest(f.Rel)) continue; string t = Code.Blank(f); f.Release(); if (!imp.IsMatch(t)) continue; if (LogicModule.IsServer(f.Rel.Substring(dir.Length), t) || Regex.IsMatch(f.Name, @"\.config\.")) return ""; web++; }
            return web > 0 ? "Ez a csomag csak Node.js alatt működik, a(z) " + root + " csomagot viszont csak böngészőbe kerülő kód használja (" + web + " fájl), ezért a kiadott oldalba nem kerül bele. Enyhébb." : "";
        }
        static bool Js(SourceFile f) { return f.Text && !f.Minified && Regex.IsMatch(f.Ext, @"^\.([mc]?[jt]s|[jt]sx|vue|svelte)$"); }
        static Severity Sev(object v)
        {
            string s = Json.Str(v, "database_specific", "severity").ToUpperInvariant(); if (s == "CRITICAL") return Severity.Critical; if (s == "HIGH") return Severity.High; if (s == "MODERATE" || s == "MEDIUM") return Severity.Medium; if (s == "LOW") return Severity.Low;
            foreach (object x in Json.List(v, "severity")) { double b = Cvss3(Json.Str(x, "score")); if (b > 0) return b >= 9 ? Severity.Critical : b >= 7 ? Severity.High : b >= 4 ? Severity.Medium : Severity.Low; }
            return Severity.Medium;
        }
        /// <summary>CVSS 3.x alappontszám a vektorból; más formátumnál 0.</summary>
        public static double Cvss3(string vec)
        {
            if (!vec.StartsWith("CVSS:3")) return 0; Dictionary<string, string> m = new Dictionary<string, string>(); foreach (string p in vec.Split('/')) { string[] k = p.Split(':'); if (k.Length == 2) m[k[0]] = k[1]; } bool ch = V(m, "S") == "C"; Func<string, double> cia = delegate (string k) { return V(m, k) == "H" ? 0.56 : V(m, k) == "L" ? 0.22 : 0; };
            double iss = 1 - (1 - cia("C")) * (1 - cia("I")) * (1 - cia("A")), imp = ch ? 7.52 * (iss - 0.029) - 3.25 * Math.Pow(iss - 0.02, 15) : 6.42 * iss; if (imp <= 0) return 0;
            double av = V(m, "AV") == "N" ? 0.85 : V(m, "AV") == "A" ? 0.62 : V(m, "AV") == "L" ? 0.55 : 0.2, ac = V(m, "AC") == "L" ? 0.77 : 0.44, pr = V(m, "PR") == "N" ? 0.85 : V(m, "PR") == "L" ? (ch ? 0.68 : 0.62) : (ch ? 0.5 : 0.27), ui = V(m, "UI") == "N" ? 0.85 : 0.62;
            return Math.Ceiling(Math.Round(Math.Min(10, (ch ? 1.08 : 1) * (imp + 8.22 * av * ac * pr * ui)) * 10, 4)) / 10;
        }
        static string V(Dictionary<string, string> m, string k) { string v; return m.TryGetValue(k, out v) ? v : ""; }
        static string Fixed(object v, Dependency d)
        {
            string best = ""; foreach (object a in Json.List(v, "affected")) { if (!Json.Str(a, "package", "name").Equals(d.Name, StringComparison.OrdinalIgnoreCase)) continue; foreach (object r in Json.List(a, "ranges")) { if (Json.Str(r, "type") == "GIT") continue; foreach (object e in Json.List(r, "events")) { string f = Json.Str(e, "fixed"); if (f.Length > 0 && SemVer.Compare(f, d.Exact) > 0 && (best.Length == 0 || SemVer.Compare(f, best) < 0)) best = f; } } }
            return best;
        }
    }
}
