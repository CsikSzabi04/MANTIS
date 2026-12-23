// Zárolófájl-gráf: melyik közvetlen csomag hoz be egy közvetettet, és a zárolófájl melyik sorában van.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Mantis.Core
{
    class LockGraph
    {
        public string File = ""; string[] lines = new string[0]; Dictionary<string, object> pk = new Dictionary<string, object>(); Dictionary<string, int> at = new Dictionary<string, int>(); Dictionary<string, string> parent = new Dictionary<string, string>(); Dictionary<string, string> want = new Dictionary<string, string>(); List<string> order = new List<string>();
        public static LockGraph Load(FileSet fs, string man)
        {
            LockGraph g = new LockGraph(); string dir = man.Contains("/") ? man.Substring(0, man.LastIndexOf('/')) : "";
            for (; ; dir = dir.Contains("/") ? dir.Substring(0, dir.LastIndexOf('/')) : "") { foreach (string n in Manifests.NpmLocks) { SourceFile f = fs.Get(FileSet.Join(dir, n)); if (f == null || !f.Text) continue; g.File = f.Rel; g.lines = f.Lines(); if (n.EndsWith(".json")) try { g.pk = Json.Map(Json.Obj(f.ReadAll()), "packages"); g.Walk(); } catch { } f.Release(); return g; } if (dir.Length == 0) return g; }
        }
        static string NameOf(string key, object v) { string r = Json.Str(v, "name"); int i = key.LastIndexOf("node_modules/", StringComparison.Ordinal); return r.Length > 0 && i >= 0 ? r : i >= 0 ? key.Substring(i + 13) : key; }
        string Resolve(string from, string n) { for (string p = from; ;) { string k = (p.Length > 0 ? p + "/" : "") + "node_modules/" + n; if (pk.ContainsKey(k)) return k; if (p.Length == 0) return null; int i = p.LastIndexOf("node_modules/", StringComparison.Ordinal); p = i <= 0 ? "" : p.Substring(0, i - 1); } }
        void Walk()
        {
            for (int i = 0; i < lines.Length; i++) { Match m = Regex.Match(lines[i], @"^    ""([^""]*)"": \{"); if (m.Success && pk.ContainsKey(m.Groups[1].Value)) at[m.Groups[1].Value] = i + 1; } Queue<string> q = new Queue<string>(); foreach (string k in pk.Keys) if (k.IndexOf("node_modules/", StringComparison.Ordinal) < 0) { parent[k] = null; q.Enqueue(k); }
            while (q.Count > 0) { string k = q.Dequeue(); order.Add(k); foreach (string s in new string[] { "dependencies", "devDependencies", "optionalDependencies", "peerDependencies" }) foreach (KeyValuePair<string, object> d in Json.Map(pk[k], s)) { string t = Resolve(k, d.Key); if (t == null || parent.ContainsKey(t)) continue; parent[t] = k; want[t] = Convert.ToString(d.Value); q.Enqueue(t); } }
        }
        /// <summary>Kik kérik pontosan ezt a példányt, és milyen tartománnyal.</summary>
        public class Holder { public string Name = "", Version = "", Range = ""; public bool Root; }
        public List<Holder> Holders(string name, string ver)
        {
            List<Holder> r = new List<Holder>(); foreach (string k in order) foreach (string s in new string[] { "dependencies", "optionalDependencies", "devDependencies" }) { bool top = parent[k] == null; if (s == "devDependencies" && !top) continue; object v; if (!Json.Map(pk[k], s).TryGetValue(name, out v)) continue; string t = Resolve(k, name); if (t != null && Json.Str(pk[t], "version") == ver) r.Add(new Holder { Name = NameOf(k, pk[k]), Version = Json.Str(pk[k], "version"), Range = Convert.ToString(v), Root = top }); } return r;
        }
        /// <summary>A csomag sora a zárolófájlban; 0, ha nem található.</summary>
        public int LineOf(string name, string ver)
        {
            foreach (string k in order) if (at.ContainsKey(k) && Json.Str(pk[k], "version") == ver && NameOf(k, pk[k]) == name) return at[k];
            string n = Regex.Escape(name), v = Regex.Escape(ver); for (int i = 0; i < lines.Length; i++) { if (Regex.IsMatch(lines[i], @"^  ['""]?/?" + n + "[@/]" + v + @"(?![\d.])")) return i + 1; if (Regex.IsMatch(lines[i], @"^""?" + n + "@") && i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"^  version:? ""?" + v + @"""?\s*$")) return i + 1; } return 0;
        }
        /// <summary>A legrövidebb út a projekt package.json fájljától a csomagig.</summary>
        public List<TraceStep> Chain(string name, string ver, List<Dependency> deps)
        {
            List<TraceStep> r = new List<TraceStep>(); string t = order.Find(delegate (string k) { return Json.Str(pk[k], "version") == ver && NameOf(k, pk[k]) == name; }); if (t == null || !parent.ContainsKey(t)) return r;
            for (string k = t; k != null && parent[k] != null; k = parent[k]) { string p = parent[k], n = NameOf(k, pk[k]); bool top = parent[p] == null; string man = p.Length > 0 ? p + "/package.json" : File.Contains("/") ? File.Substring(0, File.LastIndexOf('/')) + "/package.json" : "package.json"; int l; at.TryGetValue(k, out l); r.Insert(0, new TraceStep { File = File, Line = l, Code = n + " " + Json.Str(pk[k], "version"), Note = top ? "" : "ezt a(z) " + NameOf(p, pk[p]) + " kéri (" + want[k] + ")" }); if (top) { Dependency d = deps.Find(delegate (Dependency x) { return !x.Transitive && x.Name == n && x.Manifest == man; }); if (d != null) { r[0] = new TraceStep { File = d.Manifest, Line = d.Line, Code = n + " " + Json.Str(pk[k], "version"), Note = "ezt a csomagot te telepítetted" + (d.Dev ? " (fejlesztéshez)" : "") }; if (k == t) r[0].Note += ", és ez a sebezhető"; } } }
            if (r.Count > 1) { TraceStep e = r[r.Count - 1]; e.Note = "ebben van a hiba; " + e.Note; } return r;
        }
    }
}
