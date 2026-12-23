// Fájlbejárás: mit olvas a MANTIS egy projektből. Szimbolikus linket és junctiont nem követ, így a megadott mappából nem lép ki.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Mantis.Core
{
    public class SourceFile
    {
        public string Rel, Full, Ext, Name; public long Size; public bool Text, Minified; string[] lines; string text;
        public string Dir { get { int i = Rel.LastIndexOf('/'); return i < 0 ? "" : Rel.Substring(0, i); } }

        public string ReadAll()
        {
            if (text != null) return text;
            try { text = Decode(File.ReadAllBytes(Full)); } catch { text = ""; }
            return text;
        }
        public string[] Lines() { if (lines == null) lines = ReadAll().Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'); return lines; }
        /// <summary>A beolvasott tartalom elengedése (nagy projektnél ne maradjon minden a memóriában).</summary>
        public void Release() { lines = null; text = null; }

        static string Decode(byte[] b)
        {
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            return Encoding.UTF8.GetString(b);
        }
    }

    public class FileSet
    {
        public string Root; public List<SourceFile> All = new List<SourceFile>(); public List<string> SkippedDirs = new List<string>(), Worktrees = new List<string>(), Browsers = new List<string>(); public bool Truncated; Dictionary<string, SourceFile> index = new Dictionary<string, SourceFile>(StringComparer.OrdinalIgnoreCase); GitIndex git;

        // telepített vagy generált tartalom: nem a projekt saját kódja
        static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "node_modules", ".git", ".hg", ".svn", ".venv", "venv", "env", "__pycache__", ".mypy_cache", ".pytest_cache", ".ruff_cache", ".tox", "site-packages", ".next", ".nuxt", ".output", ".svelte-kit", ".astro", ".turbo", ".cache", ".parcel-cache", ".pnpm-store", ".yarn", "dist", "build", "out", "target", "bin", "obj", "coverage", ".gradle", ".idea", ".vs", "bower_components", "vendor", "Pods", ".terraform", ".dart_tool", "storybook-static" };
        // a „bin”, „env”, „vendor”… néha saját forrás: csak akkor marad ki, ha tényleg kimenetnek látszik
        static readonly HashSet<string> MaybeSource = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "env", "out", "target", "build" };
        public static readonly HashSet<string> TextExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".js", ".jsx", ".mjs", ".cjs", ".ts", ".tsx", ".mts", ".cts", ".vue", ".svelte", ".astro", ".py", ".pyw", ".cs", ".vb", ".fs", ".java", ".kt", ".kts", ".go", ".rs", ".php", ".rb", ".c", ".h", ".cpp", ".hpp", ".cc", ".swift", ".dart", ".lua", ".sh", ".bash", ".ps1", ".psm1", ".bat", ".cmd", ".sql", ".html", ".htm", ".css", ".scss", ".sass", ".less", ".json", ".jsonc", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".config", ".xml", ".csproj", ".vbproj", ".fsproj", ".sln", ".props", ".targets", ".gradle", ".properties", ".md", ".mdx", ".txt", ".env", ".graphql", ".gql", ".prisma", ".proto", ".tf", ".razor", ".cshtml", ".ejs", ".hbs", ".pug", ".twig", ".rst", ".lock", ".mod", ".sum", ".pem", ".key", ".rules", ".njk", ".j2", ".jinja", ".jinja2", ".handlebars", ".mustache", ".liquid" };
        public static readonly HashSet<string> CodeExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".js", ".jsx", ".mjs", ".cjs", ".ts", ".tsx", ".mts", ".cts", ".vue", ".svelte", ".astro", ".py", ".pyw", ".cs", ".vb", ".fs", ".java", ".kt", ".go", ".rs", ".php", ".rb", ".c", ".h", ".cpp", ".hpp", ".cc", ".swift", ".dart", ".lua", ".sh", ".ps1", ".psm1", ".sql", ".razor", ".cshtml" };

        public static FileSet Walk(string root, ScanOptions o, Action check)
        {
            FileSet s = new FileSet { Root = root }; Stack<string> st = new Stack<string>(); st.Push(root);
            while (st.Count > 0)
            {
                if (check != null) check(); string d = st.Pop(); string[] files, dirs;
                try { files = Directory.GetFiles(d); dirs = Directory.GetDirectories(d); } catch { continue; }
                foreach (string f in files)
                {
                    if (s.All.Count >= o.MaxFiles) { s.Truncated = true; return s; }
                    FileInfo fi; try { fi = new FileInfo(f); if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    SourceFile sf = new SourceFile { Full = f, Rel = Rel(root, f), Name = fi.Name, Ext = fi.Extension.ToLowerInvariant(), Size = fi.Length };
                    sf.Text = fi.Length <= o.MaxTextBytes && (TextExt.Contains(sf.Ext) || IsTextName(sf.Name)); sf.Minified = sf.Name.IndexOf(".min.", StringComparison.OrdinalIgnoreCase) > 0 || sf.Name.EndsWith(".bundle.js", StringComparison.OrdinalIgnoreCase);
                    if (sf.Text && !sf.Minified && fi.Length > 20000 && (sf.Ext == ".js" || sf.Ext == ".css" || sf.Ext == ".mjs")) { sf.Minified = LooksMinified(sf); sf.Release(); }
                    s.All.Add(sf); s.index[sf.Rel] = sf;
                }
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase); Array.Reverse(dirs);
                foreach (string x in dirs)
                {
                    string n = Path.GetFileName(x); try { if ((File.GetAttributes(x) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    if (SkipDirs.Contains(n) && !(MaybeSource.Contains(n) && !LooksGenerated(x, n))) { s.SkippedDirs.Add(Rel(root, x)); continue; }
                    if (IsWorktree(root, x)) { s.Worktrees.Add(Rel(root, x)); continue; } if (IsBrowserProfile(x)) { s.Browsers.Add(Rel(root, x)); continue; } st.Push(x);
                }
            }
            return s;
        }

        /// <summary>Böngésző felhasználói adatai (Chrome, Edge, Brave, Electron vagy Firefox): a bővítmények kódja és a gyorsítótár nem a projekt saját kódja.</summary>
        static bool IsBrowserProfile(string dir)
        {
            try { return File.Exists(Path.Combine(dir, "Local State")) || File.Exists(Path.Combine(dir, "Preferences")) && (Directory.Exists(Path.Combine(dir, "Extensions")) || File.Exists(Path.Combine(dir, "Login Data"))) || File.Exists(Path.Combine(dir, "prefs.js")) && File.Exists(Path.Combine(dir, "times.json")); } catch { return false; }
        }

        /// <summary>Ugyanennek a repónak egy másik munkapéldánya (git worktree): minden találat kétszer szerepelne.</summary>
        static bool IsWorktree(string root, string dir)
        {
            try { string f = Path.Combine(dir, ".git"); if (!File.Exists(f) || new FileInfo(f).Length > 4096) return false; string t = File.ReadAllText(f).Trim(); if (!t.StartsWith("gitdir:")) return false; return Path.GetFullPath(Path.Combine(dir, t.Substring(7).Trim())).StartsWith(Path.Combine(root, @".git\worktrees") + "\\", StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }
        static bool LooksMinified(SourceFile f) { string t = f.ReadAll(); int nl = 0; foreach (char c in t) if (c == '\n') nl++; return t.Length / (nl + 1) > 400; }
        static bool LooksGenerated(string dir, string name)
        {
            try
            {
                if (name.Equals("env", StringComparison.OrdinalIgnoreCase)) return File.Exists(Path.Combine(dir, "pyvenv.cfg"));
                if (name.Equals("bin", StringComparison.OrdinalIgnoreCase)) return Directory.Exists(Path.Combine(dir, "Debug")) || Directory.Exists(Path.Combine(dir, "Release")) || Directory.GetFiles(dir, "*.dll").Length > 0 || Directory.GetFiles(dir, "*.class").Length > 0;
                if (name.Equals("target", StringComparison.OrdinalIgnoreCase)) return Directory.Exists(Path.Combine(dir, "debug")) || Directory.Exists(Path.Combine(dir, "release")) || Directory.Exists(Path.Combine(dir, "classes"));
                if (name.Equals("build", StringComparison.OrdinalIgnoreCase)) return Directory.GetFiles(dir, "*.ps1").Length == 0 && Directory.GetFiles(dir, "*.sh").Length == 0;
            }
            catch { }
            return true;
        }
        static bool IsTextName(string n)
        {
            string l = n.ToLowerInvariant(); if (l.StartsWith(".env")) return true;
            return l.StartsWith("dockerfile") || l == "_headers" || l == "containerfile" || l == "makefile" || l == "procfile" || l == "gemfile" || l == "pipfile" || l == "license" || l == ".gitignore" || l == ".dockerignore" || l == ".npmrc" || l == ".nvmrc" || l == ".babelrc" || l == ".eslintrc" || l == ".prettierrc" || l == "caddyfile" || l == ".htaccess";
        }
        public static string Rel(string root, string full) { string r = full.Substring(root.Length).TrimStart('\\', '/'); return r.Replace('\\', '/'); }

        public SourceFile Get(string rel) { SourceFile f; return index.TryGetValue(Norm(rel), out f) ? f : null; }
        public bool Has(string rel) { return index.ContainsKey(Norm(rel)); }
        /// <summary>„a/./b/../c” → „a/c”; ha a gyökér fölé mutatna, üres.</summary>
        public static string Norm(string rel)
        {
            List<string> o = new List<string>(); foreach (string p in rel.Replace('\\', '/').Split('/')) { if (p.Length == 0 || p == ".") continue; if (p == "..") { if (o.Count == 0) return ""; o.RemoveAt(o.Count - 1); } else o.Add(p); }
            return string.Join("/", o.ToArray());
        }
        public static string Join(string dir, string rel) { return dir.Length == 0 ? rel : dir + "/" + rel; }

        /// <summary>A git által követett fájlok. A .git/index közvetlen olvasásával, a git futtatása nélkül: idegen repó beállításai programot indíthatnának.</summary>
        public GitIndex Git { get { if (git == null) git = GitIndex.Load(Root); return git; } }

        public static bool IsTest(string rel)
        {
            string l = "/" + rel.ToLowerInvariant(); return l.Contains("/test/") || l.Contains("/tests/") || l.Contains("/__tests__/") || l.Contains("/spec/") || l.Contains("/e2e/") || l.Contains("/fixtures/") || l.Contains("/__mocks__/") || l.Contains("/examples/") || l.Contains("/example/") || l.Contains(".test.") || l.Contains(".spec.") || l.Contains("/test_") || l.EndsWith("_test.py") || l.EndsWith("_test.go");
        }
    }

    public class GitIndex
    {
        public bool IsRepo, Readable; public HashSet<string> Tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static GitIndex Load(string root)
        {
            GitIndex g = new GitIndex(); string gd = Path.Combine(root, ".git"); g.IsRepo = Directory.Exists(gd) || File.Exists(gd); string f = Path.Combine(gd, "index"); if (!File.Exists(f)) return g;
            try { g.Parse(File.ReadAllBytes(f)); g.Readable = true; } catch { g.Tracked.Clear(); }
            return g;
        }
        static int U32(byte[] b, int p) { return (b[p] << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3]; }
        void Parse(byte[] b)
        {
            if (b.Length < 12 || b[0] != 'D' || b[1] != 'I' || b[2] != 'R' || b[3] != 'C') throw new InvalidDataException(); int ver = U32(b, 4), n = U32(b, 8), p = 12; string prev = "";
            for (int i = 0; i < n; i++)
            {
                int start = p; int flags = (b[p + 60] << 8) | b[p + 61]; p += 62; if (ver >= 3 && (flags & 0x4000) != 0) p += 2; string name;
                if (ver >= 4)      // 4-es változat: az előző névhez képest tömörített nevek
                {
                    int strip = b[p] & 0x7F; while ((b[p++] & 0x80) != 0) strip = ((strip + 1) << 7) | (b[p] & 0x7F);
                    int e = Array.IndexOf(b, (byte)0, p); byte[] pb = Encoding.UTF8.GetBytes(prev); name = Encoding.UTF8.GetString(pb, 0, Math.Max(0, pb.Length - strip)) + Encoding.UTF8.GetString(b, p, e - p); p = e + 1;
                }
                else { int e = Array.IndexOf(b, (byte)0, p); name = Encoding.UTF8.GetString(b, p, e - p); p = start + ((e - start + 8) & ~7); }
                prev = name; Tracked.Add(name);
            }
        }
    }
}
