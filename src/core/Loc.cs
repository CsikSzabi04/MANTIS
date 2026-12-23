// Nyelvkezelés (a LUMEN Loc.cs-ből): a forrásban magyar kulcsok állnak, a fordítások beágyazott .tsv fájlokban (hu TAB en TAB de).
// Eltérés a LUMEN-től: több szótár tölthető be (motor + felület), és nyelvválasztás híján a Windows nyelve dönt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

public static class Loc
{
    public static readonly string[] Codes = { "en", "hu", "de" };
    public static readonly string[] Names = { "English", "Magyar", "Deutsch" };

    static readonly object gate = new object();
    static readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>();
    static string lang, file;

    static Loc() { Add(Assembly.GetExecutingAssembly(), "mantis.tsv"); }

    /// <summary>További szótár betöltése egy szerelvény erőforrásából (a felület így adja hozzá a LUMEN szótárát).</summary>
    public static void Add(Assembly asm, string resource)
    {
        try
        {
            using (Stream s = asm.GetManifestResourceStream(resource))
            {
                if (s == null) return;
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    string line;
                    lock (gate) while ((line = r.ReadLine()) != null)
                    {
                        string[] f = line.Split('\t'); if (f.Length < 2 || line.StartsWith("##")) continue;
                        map[Un(f[0])] = new string[] { Un(f[1]), f.Length > 2 ? Un(f[2]) : "" };
                    }
                }
            }
        }
        catch { }
    }

    /// <summary>A nyelvválasztás fájlja (language.txt); a program indulásakor kell beállítani.</summary>
    public static void UseFile(string path)
    {
        file = path;
        try { if (File.Exists(path)) { string c = File.ReadAllText(path).Trim().ToLowerInvariant(); if (Array.IndexOf(Codes, c) >= 0) lang = c; } } catch { }
    }

    public static string Lang
    {
        get
        {
            if (lang == null) { string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; lang = Array.IndexOf(Codes, c) >= 0 ? c : "en"; }
            return lang;
        }
    }
    public static string LangName { get { return Names[Array.IndexOf(Codes, Lang)]; } }

    public static void SetLang(string code)
    {
        if (Array.IndexOf(Codes, code) < 0) return; lang = code;
        try { if (file != null) { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, code, new UTF8Encoding(false)); } } catch { }
    }

    public static string T(string hu) { return TL(hu, Lang); }
    public static string F(string hu, params object[] a) { return string.Format(CultureInfo.InvariantCulture, T(hu), a); }

    public static string TL(string hu, string code)
    {
        if (string.IsNullOrEmpty(hu) || code == "hu") return hu;
        lock (gate)
        {
            string[] v; if (!map.TryGetValue(hu, out v)) return hu;
            string s = code == "de" && v[1].Length > 0 ? v[1] : v[0]; return s.Length == 0 ? hu : s;
        }
    }

    /// <summary>Van-e fordítása a kulcsnak (a tesztek ellenőrzik vele a szótár teljességét).</summary>
    public static bool Has(string hu) { lock (gate) return map.ContainsKey(hu); }

    static string Un(string s)
    {
        if (s.IndexOf('\\') < 0) return s; StringBuilder b = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; if (c != '\\' || i + 1 >= s.Length) { b.Append(c); continue; }
            char n = s[++i]; b.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
        }
        return b.ToString();
    }
}
