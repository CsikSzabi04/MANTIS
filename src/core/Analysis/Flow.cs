// Adatfolyam: a külön folyamatban futó JS/TS- és Python-elemző (analyzers\*) hívása és az eredmény átvétele.
// Az elemzők csak értelmezik a kódot, a projektből semmi nem fut le. Amit pontosan végigkövettek, ott a szövegminták jelzései kiesnek.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Mantis.Core
{
    public class FlowModule : IScanModule
    {
        public string Id { get { return "flow"; } } public string Name { get { return "Adatfolyam"; } }
        static readonly HashSet<string> JsExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".js", ".jsx", ".mjs", ".cjs", ".ts", ".tsx", ".mts", ".cts", ".vue", ".svelte", ".html", ".htm", ".ejs", ".hbs", ".handlebars", ".mustache", ".pug", ".njk", ".liquid" }, PyExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".py", ".html", ".jinja", ".jinja2", ".j2" }, LiteExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".php", ".phtml", ".cs", ".java", ".go" };
        static readonly HashSet<string> JsCover = new HashSet<string> { "js.eval", "js.command-injection", "sql.injection", "js.xss", "react.dangerous-html", "js.path-traversal", "js.open-redirect", "js.jwt-weak" }, PyCover = new HashSet<string> { "py.eval", "py.shell", "py.sql-injection", "py.unsafe-load" }, LiteCover = new HashSet<string> { "sql.injection", "php.injection" };
        class Kind { public string Title, Why, Attack, Fix; public object Raw; public string FixFor(string file) { string f = Json.Str(Raw, "fx", Path.GetExtension(file).ToLowerInvariant().Replace("phtml", "php").TrimStart('.')); return f.Length > 0 ? f : Fix; } public Severity Sev; public int Cwe; }
        public static string Dir { get { return Path.Combine(Path.GetDirectoryName(typeof(Engine).Assembly.Location), "analyzers"); } }
        static Dictionary<string, Kind> kinds;
        static Dictionary<string, Kind> Kinds { get { if (kinds == null) { Dictionary<string, Kind> d = new Dictionary<string, Kind>(); foreach (object o in Json.List(Json.Parse(File.ReadAllText(Path.Combine(Dir, "kinds.json"))), "kinds")) d[Json.Str(o, "id")] = new Kind { Title = Json.Str(o, "t"), Why = Json.Str(o, "w"), Attack = Json.Str(o, "a"), Fix = Json.Str(o, "f"), Raw = o, Sev = (Severity)Enum.Parse(typeof(Severity), Json.Str(o, "s")), Cwe = int.Parse(Json.Str(o, "r")) }; kinds = d; } return kinds; } }

        public string Run(ScanContext c)
        {
            bool py = c.Files.All.Exists(delegate (SourceFile f) { return f.Ext == ".py"; }), js = c.Files.All.Exists(delegate (SourceFile f) { return JsExt.Contains(f.Ext) && f.Ext != ".html" && f.Ext != ".htm" || f.Ext.StartsWith(".htm") && !py; }); string jin = js ? Input(c, JsExt, true) : null, pin = py ? Input(c, PyExt, false) : null; List<string> note = new List<string>(); Task<string> tj = null, tp = null, tl = null; bool lite = c.Files.All.Exists(delegate (SourceFile f) { return LiteExt.Contains(f.Ext); });
            if (js) { string t = Tools.Find("node"); if (t == null) note.Add("a JavaScript-kódhoz Node.js kell"); else tj = Task.Run(delegate { return Tools.Run(t, "--no-warnings --max-old-space-size=4096 \"" + Path.Combine(Dir, "js-flow.js") + "\"", jin, 150000); }); }
            if (py) { string t = Tools.Find("python"); if (t == null) note.Add("a Python-kódhoz Python kell"); else tp = Task.Run(delegate { return Tools.Run(t, "-I -S -X utf8 \"" + Path.Combine(Dir, "py-flow.py") + "\"", pin, 150000); }); }
            if (lite) { string lin = Input(c, LiteExt, false), t = Tools.Find("node"); if (t == null) note.Add("a C#-, PHP-, Java- és Go-kódhoz Node.js kell"); else tl = Task.Run(delegate { return Tools.Run(t, "--no-warnings --max-old-space-size=4096 \"" + Path.Combine(Dir, "lite-flow.js") + "\"", lin, 150000); }); }
            int files = 0, flows = 0; foreach (Task<string> t in new Task<string>[] { tj, tp, tl }) { if (t == null) continue; string lang = t == tj ? "JavaScript" : t == tp ? "Python" : "C#/PHP/Java/Go"; try { while (!t.Wait(200)) c.Check(); files += Take(c, t.Result, t == tj ? JsCover : t == tp ? PyCover : LiteCover, lang, note, ref flows); } catch (Cancelled) { throw; } catch (Exception ex) { Exception e = ex is AggregateException ? ex.InnerException : ex; note.Add("a(z) " + lang + "-elemző nem futott le (" + Util.Trunc(e.Message, 120) + ")"); } }
            foreach (string s in note) c.Project.Notes.Add("Adatfolyam-elemzés: " + s + ". Ott a szövegminták eredménye látszik."); return files + " fájl végigkövetve, " + flows + " veszélyes útvonal" + (note.Count > 0 ? "; hiányos" : "");
        }
        static string Input(ScanContext c, HashSet<string> ext, bool js)
        {
            List<object> l = new List<object>(); long n = 0; foreach (SourceFile f in c.Files.All) { bool cfg = js && f.Ext == ".json" && (f.Name.StartsWith("tsconfig") || f.Name.StartsWith("jsconfig")); if (!f.Text || f.Minified || !cfg && !ext.Contains(f.Ext) || f.Name.EndsWith(".d.ts")) continue; n += f.Size; if (n > 60000000) { c.Project.Notes.Add("Az adatfolyam-elemzés 60 MB forráskódnál megállt."); break; } l.Add(new Dictionary<string, object> { { "rel", f.Rel }, { "text", f.ReadAll() } }); f.Release(); }
            return Json.Write(new Dictionary<string, object> { { "files", l }, { "maxMs", 90000 } });
        }
        static string Source(string k, string note)
        {
            switch (k)
            {
                case "http": return "HTTP-kérésből jön, bárki elküldheti"; case "url": return "a böngésző címsorából jön, egy elküldött link beállíthatja"; case "msg": return "másik ablak vagy kapcsolat üzenete"; case "ipc": return "az Electron-ablakból jön"; case "stored": return note == "rt" ? "másik felhasználó élő üzenete" : "adatbázisból jön, ahová más felhasználó írhatta";
                case "remote": return "külső kiszolgáló válasza"; case "local": return "a böngésző helyi tárolójából jön"; case "input": return "a felhasználó saját begépelt szövege"; case "cli": return "a parancssorból jön"; case "err": return note == "stack" ? "a hiba teljes hívási lánca, fájlnevekkel" : "a belső hibaüzenet szövege"; case "secret": return "titok" + (note.Length > 0 ? " (" + note + ")" : ""); default: return "külső adat";
            }
        }
        static Severity Rate(Severity b, string src, string note, int conf, bool test, bool weak)
        {
            if (test) return Severity.Low; int s = (int)b; if (src == "stored" || src == "remote" || src == "ipc") s = Math.Max(2, s - 1); else if (src == "local" || src == "input" || src == "cli") s = 1; else if (src == "err") s = note == "stack" ? 2 : 1; if (conf == 0) s = Math.Min(s, 2); if (weak) s = 1; return (Severity)Math.Max(1, s);
        }
        static int Take(ScanContext c, string raw, HashSet<string> cover, string lang, List<string> note, ref int flows)
        {
            object o = Json.Parse(raw); HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (object f in Json.List(o, "files")) { string fr = Convert.ToString(f); done.Add(fr); HashSet<string> cs; if (!c.Covered.TryGetValue(fr, out cs)) cs = c.Covered[fr] = new HashSet<string>(); cs.UnionWith(cover); } lock (c.Report.Findings) c.Report.Findings.RemoveAll(delegate (Finding f) { return cover.Contains(f.RuleId) && done.Contains(f.File); });
            if (Json.Str(o, "truncated") == "True") note.Add("a(z) " + lang + "-elemzés időkorlát miatt nem ért végig"); int bad; if (int.TryParse(Json.Str(o, "failed"), out bad) && bad > 0) note.Add(bad + " kódrészletet a(z) " + lang + "-elemző nem tudott értelmezni");
            foreach (KeyValuePair<string, object> kv in Json.Map(o, "texts")) { List<int[]> tl = new List<int[]>(); foreach (object q in Json.List(kv.Value)) { List<object> a = Json.List(q); if (a.Count == 4) tl.Add(new int[] { Convert.ToInt32(a[0]), Convert.ToInt32(a[1]), Convert.ToInt32(a[2]), Convert.ToInt32(a[3]) }); } c.Texts[kv.Key] = tl; }
            foreach (KeyValuePair<string, object> kv in Json.Map(o, "imports")) { List<KeyValuePair<string, int>> il = new List<KeyValuePair<string, int>>(); foreach (object q in Json.List(kv.Value)) { List<object> a = Json.List(q); if (a.Count == 2) il.Add(new KeyValuePair<string, int>(Convert.ToString(a[0]), Convert.ToInt32(a[1]))); } c.Imports[kv.Key] = il; }
            foreach (object x in Json.List(o, "findings"))
            {
                string rule = Json.Str(x, "rule"), file = Json.Str(x, "file"), src = Json.Str(x, "src"), sn = Json.Str(x, "srcNote"), label = SecretModule.MaskLine(Json.Str(x, "label")), unknown = Json.Str(x, "unknown"), sink = Json.Str(x, "sink"); Kind k; if (!Kinds.TryGetValue(rule, out k)) continue; int line = int.Parse(Json.Str(x, "line")), conf = int.Parse(Json.Str(x, "conf")); int hops = 0; foreach (object q in Json.List(x, "trace")) if (Regex.IsMatch(Json.Str(q, "note"), "átadva|visszaadja|adja vissza|átmegy")) hops++; if (hops >= 5) conf = 0; else if (hops >= 2) conf = Math.Min(conf, 1); bool test = FileSet.IsTest(file); if (test && (src == "stored" || conf == 0)) continue; SourceFile sf = c.Files.Get(file); if (sf != null) { string[] l = sf.Lines(); if (line > 0 && line <= l.Length && l[line - 1].Contains("mantis-ignore")) { sf.Release(); continue; } sf.Release(); }
                if (rule == "leak.response" && Regex.IsMatch(file, @"\.config\.\w+$")) continue; // csak a fejlesztői kiszolgáló
                if (hops >= 5) { ReviewItem lr = c.Report.Review.Find(delegate (ReviewItem z) { return z.Area == "Adatút"; }); if (lr == null) c.Report.Review.Add(lr = new ReviewItem("Adatút", "Hosszú, nem bizonyított adatutak", "Lefut ez az ág a valóságban? Sok függvényen át vezet, ezért gép nem tudja eldönteni; találatként nem számoltam.")); lr.Add(file, line, Json.Str(x, "code"), k.Title + ": " + label + " innen: " + Json.Str(Json.List(x, "trace")[0], "file") + ":" + Json.Str(Json.List(x, "trace")[0], "line")); continue; }
                string p = label; int i = Math.Max(p.LastIndexOf('.'), p.LastIndexOf('[')); p = i >= 0 ? p.Substring(i + 1).Trim('\'', '"', ']', ')') : p; if (p.Length == 0 || p.Length > 30) p = "bemenet";
                Finding n = new Finding { RuleId = rule, Group = k.Title, Fix = k.FixFor(file), Category = Category.Security, Severity = Rate(k.Sev, src, sn, conf, test, Json.Str(x, "weakOnly") == "True"), Confidence = (Confidence)Math.Max(0, Math.Min(2, conf)), File = file, Line = line, Title = k.Title + (label.Length > 0 && src.Length > 0 ? ": " + Util.Trunc(label, 44) + (sink.Length > 0 ? " → " + Util.Trunc(sink, 40) : "") : ""), Snippet = SecretModule.MaskLine(Util.Trunc(Json.Str(x, "code"), 200)), Reference = "https://cwe.mitre.org/data/definitions/" + k.Cwe + ".html" };
                n.Detail = k.Why + (label.Length > 0 && src.Length > 0 ? " Az érték: " + label + " (" + Source(src, sn) + ")." : "") + (unknown.Length > 0 ? " Az érték eredetét nem tudtam végigkövetni (" + unknown + "), ezért ez csak gyanú." : "") + (hops >= 3 ? " Az út " + hops + " függvényhíváson át vezet: ellenőrizd, hogy ez az ág a valóságban is lefut-e." : "") + (Json.Str(x, "note").Length > 0 ? " " + Json.Str(x, "note") : ""); if (k.Attack.Length > 0 && src != "err" && src != "secret") n.Attack = k.Attack.Replace("{p}", p);
                foreach (object q in Json.List(x, "trace")) { string m = Json.Str(q, "note"); if (m.StartsWith("S:")) m = "itt lép be: " + Source(src, sn); n.Trace.Add(new TraceStep { File = Json.Str(q, "file"), Line = int.Parse(Json.Str(q, "line")), Code = SecretModule.MaskLine(Json.Str(q, "code")), Note = SecretModule.MaskLine(m) }); }
                if (n.Trace.Count > 0 && !(n.Trace[n.Trace.Count - 1].File == file && n.Trace[n.Trace.Count - 1].Line == line)) n.Trace.Add(new TraceStep { File = file, Line = line, Code = n.Snippet, Note = "itt okoz bajt" }); else if (n.Trace.Count > 0) n.Trace[n.Trace.Count - 1].Note += " – itt okoz bajt"; if (n.Trace.Count == 1) n.Trace.Clear(); c.Add(n); flows++;
            }
            return done.Count;
        }
    }
}
