// Fájl megnyitása a telepített kódszerkesztőben, a megadott soron. Csak a vizsgált projekten belüli fájlt nyit meg.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Mantis.Core;

namespace Mantis.App
{
    class Editor { public string Name, Exe; }

    static class Editors
    {
        static List<Editor> found; static DateTime sorted;
        /// <summary>A gépen lévő szerkesztők. Elöl a kézzel választott áll, ennek híján az, amelyik éppen fut.</summary>
        public static List<Editor> All(Session s)
        {
            if (found == null)
            {
                found = new List<Editor>(); string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Programs\", pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\";
                foreach (string[] e in new string[][] { new string[] { "VS Code", "code", "Code.exe", "Microsoft VS Code" }, new string[] { "Antigravity", "antigravity", "Antigravity.exe", "Antigravity" }, new string[] { "Cursor", "cursor", "Cursor.exe", "cursor" }, new string[] { "Windsurf", "windsurf", "Windsurf.exe", "Windsurf" } })
                {
                    string exe = null, d = Tools.Find(e[1]); for (int i = 0; i < 5 && exe == null && !string.IsNullOrEmpty(d); i++) { d = Path.GetDirectoryName(d); if (d != null && File.Exists(Path.Combine(d, e[2]))) exe = Path.Combine(d, e[2]); }
                    string live = Running(e[2]); if (live != null) exe = live; foreach (string b in new string[] { local, pf }) if (exe == null && File.Exists(b + e[3] + "\\" + e[2])) exe = b + e[3] + "\\" + e[2]; if (exe != null) found.Add(new Editor { Name = e[0], Exe = exe });
                }
            }
            if ((DateTime.Now - sorted).TotalSeconds > 5) { sorted = DateTime.Now; int k = -1; try { string last = File.ReadAllText(Pref(s)).Trim(); k = found.FindIndex(delegate (Editor x) { return x.Name == last; }); } catch { } if (k < 0) k = found.FindIndex(delegate (Editor x) { return Running(Path.GetFileName(x.Exe)) != null; }); if (k > 0) { Editor x = found[k]; found.RemoveAt(k); found.Insert(0, x); } }
            return found;
        }
        static string Running(string exe) { string r = null; foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) using (p) if (r == null) try { r = p.MainModule.FileName; } catch { } return r; }
        static string Pref(Session s) { return Path.Combine(s.DataDir, "editor.txt"); }

        /// <summary>A projekten belüli teljes útvonal; null, ha kifelé mutatna.</summary>
        public static string Resolve(Session s, string rel)
        {
            if (s.Report == null || string.IsNullOrEmpty(rel)) return null; try { string root = s.Report.Root.TrimEnd('\\') + "\\", f = Path.GetFullPath(Path.Combine(root, rel.Replace('/', '\\'))); return f.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? f : null; } catch { return null; }
        }
        /// <summary>Megnyitás a kért szerkesztőben; ha nincs megadva, az utoljára használtban, szerkesztő nélkül a Fájlkezelőben.</summary>
        public static void OpenIn(Session s, string rel, int line, Editor e)
        {
            string f = Resolve(s, rel); if (f == null || !File.Exists(f)) { MessageBox.Show("Ez a fájl már nincs meg:\n" + rel, "MANTIS"); return; } List<Editor> l = All(s); bool chosen = e != null; if (e == null && l.Count > 0) e = l[0]; if (e == null) { Reveal(s, rel); return; }
            if (chosen) { if (l.Remove(e)) l.Insert(0, e); try { File.WriteAllText(Pref(s), e.Name); } catch { } } Launch(e, f, line);
        }
        public static void OpenPath(Session s, string full) { List<Editor> l = All(s); if (l.Count > 0) Launch(l[0], full, 0); else Ui.Open(full); }
        static void Launch(Editor e, string f, int line)
        {
            // ha a MANTIS-t egy szerkesztő termináljából indították, az örökölt változók miatt az új példány ablak nélkül futna
            ProcessStartInfo p = new ProcessStartInfo(e.Exe, "-g \"" + f + (line > 0 ? ":" + line : "") + "\"") { UseShellExecute = false }; List<string> drop = new List<string>(); foreach (string k in p.EnvironmentVariables.Keys) if (k.StartsWith("ELECTRON_", StringComparison.OrdinalIgnoreCase) || k.StartsWith("VSCODE_", StringComparison.OrdinalIgnoreCase)) drop.Add(k); foreach (string k in drop) p.EnvironmentVariables.Remove(k); Process.Start(p);
        }
        public static void Reveal(Session s, string rel) { string f = Resolve(s, rel); if (f != null && File.Exists(f)) Process.Start("explorer.exe", "/select,\"" + f + "\""); else MessageBox.Show("Ez a fájl már nincs meg:\n" + rel, "MANTIS"); }
    }
}
