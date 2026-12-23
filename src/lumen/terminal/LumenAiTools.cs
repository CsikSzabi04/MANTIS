// LUMEN AI – eszközök: a terminál (és a GlassControl) vezérlése a modell számára. A veszélyes vagy adatot küldő eszközök jóváhagyást kérnek.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace GlassTerm
{
    public static class AiToolbox
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        // amit az AI nem indíthat (rendszergazdai shell, az ablak bezárása, önmaga kikapcsolása)
        static readonly HashSet<string> Denied = new HashSet<string> { "win.close", "sh.admin" };
        // ezeknél kérdezünk: adatot vagy futó munkát veszíthet a felhasználó
        static readonly HashSet<string> NeedsOk = new HashSet<string> { "tab.close", "tab.closeothers", "tab.closeright", "pane.close", "sh.restart", "sh.clearsb", "sh.clearall" };
        static readonly Regex Danger = new Regex(@"(?i)(\brm\s+-\w*[rf]|\bremove-item\b|\bdel\s+/|\brmdir\b|\brd\s+/|\bformat(-volume)?\b|\bgit\s+(push\b.*(--force|\s-f\b)|reset\s+--hard|clean\b)|\bshutdown\b|\brestart-computer\b|\bstop-computer\b|\bstop-process\b|\btaskkill\b|\breg\s+delete\b|\bdiskpart\b|\bclear-disk\b|\bdd\s+if=|\bsc\s+delete\b|\bnet\s+user\b|\bset-executionpolicy\b|\binvoke-expression\b|\biex\b|\|\s*(sh|bash)\b)", RegexOptions.None, TimeSpan.FromMilliseconds(200));

        // ---- segédek (a GlassControl eszközei is használják)
        public static string S(Dictionary<string, object> a, string k) { object v; return a != null && a.TryGetValue(k, out v) && v != null ? Convert.ToString(v, IC) : ""; }
        public static int I(Dictionary<string, object> a, string k, int def) { int n; return int.TryParse(S(a, k), NumberStyles.Integer, IC, out n) ? n : def; }
        // props: "név|típus|leírás"; required: vesszővel elválasztott nevek
        public static Dictionary<string, object> Schema(string required, params string[] props)
        {
            Dictionary<string, object> ps = new Dictionary<string, object>();
            foreach (string p in props) { string[] x = p.Split(new char[] { '|' }, 3); Dictionary<string, object> d = new Dictionary<string, object>(); d["type"] = x[1]; d["description"] = x[2]; ps[x[0]] = d; }
            Dictionary<string, object> o = new Dictionary<string, object>(); o["type"] = "object"; o["properties"] = ps; if (required.Length > 0) o["required"] = new List<object>(required.Split(','));
            return o;
        }
        // a hálózati / lemez-műveletek háttérszálon futnak, hogy a felület ne akadjon (az eredmény a done visszahívással érkezik)
        static Action<Dictionary<string, object>, Action<string>> Bg(Func<Dictionary<string, object>, string> work)
        {
            return delegate (Dictionary<string, object> a, Action<string> done)
            {
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { string r; try { r = work(a); } catch (Exception ex) { r = "error: " + ex.Message; } done(r); });
            };
        }

        // felolvasott mondat: a beszéd nyelvén (nem a felület nyelvén)
        public static string VT(string hu) { return Loc.TL(hu, VoiceConfig.Lang); }

        // a jóváhagyás hangos kérdése: a "SAY:" sort a felület felolvassa (ha hangon beszélgetünk), a többi a kártyán látszik
        static string SayRun(string cmd, bool danger)
        {
            if (danger) return "SAY:" + string.Format(VT("Ez veszélyesnek tűnik: {0}. Ezt csak kattintással engedélyezheted."), cmd.Length > 60 ? cmd.Substring(0, 60) + "…" : cmd);
            return "SAY:" + (cmd.Length <= 80 ? string.Format(VT("Lefuttassam ezt: {0}?"), cmd) : VT("Lefuttassak egy hosszabb parancsot? Nézd meg a képernyőn."));
        }
        public static string Tail(string s, int max) { s = s ?? ""; return s.Length > max ? "[…truncated]\n" + s.Substring(s.Length - max) : s; }
        // a modellnek visszaadott terminál-szövegből kikerülnek a kulcsok / tokenek
        static string Out(string s) { return Tail(TermView.RedactSecrets((s ?? "").Replace("\r\n", "\n").Trim()), 3500); }
        static bool IsDanger(string cmd) { try { return Danger.IsMatch(cmd); } catch { return true; } }
        static TermAction Find(TermHost h, string id) { foreach (TermAction x in h.AllActions) if (x.Id == id) return x; return null; }
        static string Screen(TermView v) { string[] l = v.AllText(false).Replace("\r\n", "\n").Split('\n'); int from = Math.Max(0, l.Length - 60); return string.Join("\n", l, from, l.Length - from); }

        public static void Register(TermHost h)
        {
            h.AiAddTool(new AiTool { Name = "list_tabs", Description = "List the terminal tabs: number (1-based, * = active), title, shell, working folder, running command.", Schema = Schema(""), Run = delegate (Dictionary<string, object> a) { return h.TabInfo(); } });

            h.AiAddTool(new AiTool
            {
                Name = "list_actions", Description = "Find LUMEN terminal actions (themes, panes, tabs, fonts, preview, export, settings...). Pass a keyword; without it only the categories are listed. Returns 'id: title [category]' lines for run_action.",
                Schema = Schema("", "query|string|keyword to search in action ids, titles and categories (e.g. 'theme', 'split', 'font', 'preview')"),
                Run = delegate (Dictionary<string, object> a)
                {
                    string q = S(a, "query").Trim().ToLowerInvariant(); StringBuilder sb = new StringBuilder(); int n = 0;
                    if (q.Length == 0) { Dictionary<string, int> cats = new Dictionary<string, int>(); foreach (TermAction x in h.AllActions) { string c = x.Cat ?? ""; int k; cats.TryGetValue(c, out k); cats[c] = k + 1; } foreach (KeyValuePair<string, int> kv in cats) sb.Append(kv.Key + " (" + kv.Value + "), "); return "categories: " + sb + "\ncall list_actions again with a keyword to see the actions."; }
                    foreach (TermAction x in h.AllActions) { if (x.Id.StartsWith("profile.WSL")) continue; string line = x.Id + ": " + x.Title + " [" + x.Cat + "]"; if (line.ToLowerInvariant().Contains(q)) { sb.Append(line).Append('\n'); if (++n >= 40) break; } }
                    return n == 0 ? "no match; try another keyword" : sb.ToString();
                }
            });

            h.AiAddTool(new AiTool
            {
                Name = "run_action", Description = "Run a LUMEN terminal action by its id (see list_actions). Toggles report their new state.",
                Schema = Schema("id", "id|string|the action id, e.g. 'theme.Dracula', 'pane.right', 'view.zoomin'"),
                Confirm = delegate (Dictionary<string, object> a)
                {
                    string id = S(a, "id"); if (Denied.Contains(id) || id.StartsWith("ai.")) return "ERR:this action is not available to the AI";
                    TermAction x = Find(h, id); if (x == null) return "ERR:unknown action id (use list_actions)";
                    return NeedsOk.Contains(id) ? "SAY:" + string.Format(VT("Biztosan: {0}?"), x.Title) + "\n" + string.Format(Loc.T("LUMEN művelet: {0}"), x.Title) : null;
                },
                Run = delegate (Dictionary<string, object> a)
                {
                    TermAction x = Find(h, S(a, "id")); if (x == null) return "error: unknown action id";
                    if (x.Enabled != null && !x.Enabled()) return "error: this action is not available right now";
                    x.Run(); return "ok" + (x.Checked != null ? (x.Checked() ? " (now on)" : " (now off)") : "");
                }
            });

            h.AiAddTool(new AiTool
            {
                Name = "run_command", Description = "Run ONE single-line shell command in a terminal tab (PowerShell syntax by default) and return its exit code and output. The user approves every command. Use ';' to chain.",
                Schema = Schema("command", "command|string|the command line", "tab|integer|tab number from list_tabs; default: the active tab", "wait_seconds|integer|how long to wait for it to finish (3-120, default 30)"),
                TimeoutSec = 150,
                Confirm = delegate (Dictionary<string, object> a)
                {
                    string cmd = S(a, "command").Trim(); TermView v = h.ViewOfTab(I(a, "tab", 0)); string bad = Check(v, cmd); if (bad != null) return "ERR:" + bad;
                    int n = I(a, "tab", 0) > 0 ? I(a, "tab", 0) : h.ActiveTab; bool dg = IsDanger(cmd);
                    return SayRun(cmd, dg) + "\n" + (dg ? "⚠ " : "") + string.Format(Loc.T("Parancs futtatása a(z) {0}. lapon ({1}):"), n, v.Cwd) + "\n" + cmd + "\n\n" + Loc.T("A kimenet visszakerül az AI-hoz (felhő); a kulcsok és tokenek kiszűrve.");
                },
                RunAsync = delegate (Dictionary<string, object> a, Action<string> done) { RunCommand(h, a, done); }
            });

            h.AiAddTool(new AiTool
            {
                Name = "read_terminal", Description = "Read terminal text: the last command's output (default) or the visible screen. Sent to the cloud with keys/tokens removed, so the user is asked first.",
                Schema = Schema("", "scope|string|'last_output' (default) or 'screen'", "tab|integer|tab number; default: the active tab"), AllowRemember = true,
                Confirm = delegate (Dictionary<string, object> a) { return h.ViewOfTab(I(a, "tab", 0)) == null ? "ERR:no such tab" : "SAY:" + VT("Elolvashatom a terminál kimenetét?") + "\n" + Loc.T("Az AI el szeretné olvasni a terminál kimenetét (felhőbe kerül; a kulcsok és tokenek kiszűrve)."); },
                Run = delegate (Dictionary<string, object> a)
                {
                    TermView v = h.ViewOfTab(I(a, "tab", 0)); if (v == null) return "error: no such tab";
                    if (S(a, "scope") == "screen") return Out(Screen(v));
                    PromptMark m = v.LastMark; return m == null ? "no command has been run in this pane yet" : "command: " + TermView.RedactSecrets(m.Cmd) + (m.Done ? "\nexit_code: " + (m.Exit == int.MinValue ? "unknown" : m.Exit.ToString()) : "\n(still running)") + "\noutput:\n" + Out(v.LastOutputText());
                }
            });

            h.AiAddTool(new AiTool
            {
                Name = "new_tab", Description = "Open a new terminal tab, optionally in a folder and running a command (the user approves the command).",
                Schema = Schema("", "cwd|string|working folder", "command|string|single-line command to run in the new tab"),
                Confirm = delegate (Dictionary<string, object> a) { string cmd = S(a, "command").Trim(); if (cmd.Length == 0) return null; if (cmd.IndexOf('\n') >= 0) return "ERR:the command must be a single line"; bool dg = IsDanger(cmd); return SayRun(cmd, dg) + "\n" + (dg ? "⚠ " : "") + Loc.T("Új lap parancs futtatásával:") + "\n" + cmd; },
                Run = delegate (Dictionary<string, object> a) { h.RunInNewTab(null, S(a, "cwd"), S(a, "command").Trim()); return "ok: opened tab " + h.TabCount; }
            });

            h.AiAddTool(new AiTool
            {
                Name = "switch_tab", Description = "Switch to a terminal tab by its number.",
                Schema = Schema("tab", "tab|integer|tab number from list_tabs"),
                Run = delegate (Dictionary<string, object> a) { int n = I(a, "tab", 0); if (n < 1 || n > h.TabCount) return "error: no such tab"; h.SelectIndex(n - 1); return "ok"; }
            });

            h.AiAddTool(new AiTool
            {
                Name = "open_preview", Description = "Open a localhost page in the live preview below the terminal. Only localhost addresses are allowed.",
                Schema = Schema("url", "url|string|a localhost URL or just a port number, e.g. 5173 or http://localhost:3000"),
                Run = delegate (Dictionary<string, object> a)
                {
                    string u = S(a, "url").Trim(); int port; if (int.TryParse(u, out port)) u = "http://localhost:" + port; else if (u.IndexOf("://") < 0) u = "http://" + u;
                    Uri uri; if (!Uri.TryCreate(u, UriKind.Absolute, out uri) || !uri.IsLoopback || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return "error: only localhost http(s) addresses are allowed";
                    h.OpenPreview(u); return "ok";
                }
            });

            // ---- internet és fájlok: "bármit megkeres"
            h.AiAddTool(new AiTool
            {
                Name = "web_search", Description = "Search the internet (web search engine) for anything: news, people, companies, facts, weather, prices, documentation, how-tos. Returns titles, URLs and text snippets. Use it whenever you do not know something or need current information; follow up with web_fetch to read a page in detail.",
                Schema = Schema("query", "query|string|the search query, as you would type it into a search engine (use the language that fits the topic)", "max_results|integer|number of results, 1-8, default 5"), TimeoutSec = 60,
                RunAsync = Bg(delegate (Dictionary<string, object> a) { return AiWeb.Search(S(a, "query"), I(a, "max_results", 5)); })
            });
            h.AiAddTool(new AiTool
            {
                Name = "web_fetch", Description = "Read the main text of a web page (for example a search result). Pages the user mentioned or that a search returned open directly; other addresses need the user's approval.",
                Schema = Schema("url", "url|string|the full http(s) address of the page"), TimeoutSec = 60, AllowRemember = true,
                Confirm = delegate (Dictionary<string, object> a)
                {
                    string url = S(a, "url").Trim(); Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return "ERR:invalid http(s) address";
                    return AiWeb.IsKnown(url) ? null : "SAY:" + string.Format(VT("Megnyithatom ezt az oldalt: {0}?"), u.Host) + "\n" + Loc.T("Az AI el akarja olvasni ezt az oldalt (a felhő tölti le): ") + url;
                },
                RunAsync = Bg(delegate (Dictionary<string, object> a) { return AiWeb.Fetch(S(a, "url")); })
            });
            h.AiAddTool(new AiTool
            {
                Name = "open_url", Description = "Open a web page in the user's browser (Brave/Chrome) so they can see it, for example search results, a video or a map. To show a search, open a search URL such as https://search.brave.com/search?q=... or https://www.google.com/search?q=... (URL-encode the query).",
                Schema = Schema("url", "url|string|the full http(s) address to open"),
                Confirm = delegate (Dictionary<string, object> a)
                {
                    string url = S(a, "url").Trim(); Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return "ERR:invalid http(s) address";
                    return AiWeb.IsKnown(url) || AiWeb.IsSearchPage(url) ? null : "SAY:" + string.Format(VT("Megnyissam a böngészőben ezt az oldalt: {0}?"), u.Host) + "\n" + Loc.T("Az AI meg akarja nyitni ezt az oldalt a böngészőben: ") + url;
                },
                Run = delegate (Dictionary<string, object> a) { return AiWeb.Open(S(a, "url")); }
            });
            h.AiAddTool(new AiTool
            {
                Name = "find_files", Description = "Find files on the user's computer with the Windows search index: by file name (default) or by words inside the files (content=true). Returns paths, sizes and dates only. Use read_file to read one.",
                Schema = Schema("query", "query|string|part of the file name, or the words to look for inside files", "content|boolean|true to search inside file contents instead of names", "folder|string|optional folder to search in", "max_results|integer|1-25, default 15"), TimeoutSec = 30,
                RunAsync = Bg(delegate (Dictionary<string, object> a) { return AiWeb.FindFiles(S(a, "query"), S(a, "content").ToLowerInvariant() == "true", S(a, "folder"), I(a, "max_results", 15)); })
            });
            h.AiAddTool(new AiTool
            {
                Name = "read_file", Description = "Read a text file from the user's computer (the content goes to the cloud with keys/tokens removed, so the user is asked first).",
                Schema = Schema("path", "path|string|full path of the file", "max_chars|integer|how much to read, 500-15000, default 8000"), AllowRemember = true,
                Confirm = delegate (Dictionary<string, object> a)
                {
                    string p = S(a, "path").Trim().Trim('"'); if (p.Length == 0 || !System.IO.File.Exists(p)) return "ERR:no such file";
                    return "SAY:" + string.Format(VT("Elolvashatom ezt a fájlt: {0}?"), System.IO.Path.GetFileName(p)) + "\n" + Loc.T("Az AI el szeretné olvasni ezt a fájlt (a tartalma a felhőbe kerül; a kulcsok és tokenek kiszűrve): ") + p;
                },
                RunAsync = Bg(delegate (Dictionary<string, object> a) { return AiWeb.ReadFile(S(a, "path"), I(a, "max_chars", 8000)); })
            });
        }

        // a parancs és a panel ellenőrzése futtatás előtt; hibaszöveg vagy null
        static string Check(TermView v, string cmd)
        {
            if (v == null) return "no such tab"; if (cmd.Length == 0) return "empty command"; if (cmd.IndexOf('\n') >= 0 || cmd.IndexOf('\r') >= 0) return "the command must be a single line (chain with ';')"; if (cmd.Length > 2000) return "command too long";
            if (!v.Alive) return "the shell in that pane has exited"; if (v.Scr.Alt) return "that pane runs a full-screen program (vim, less...); quit it first";
            PromptMark m = v.LastMark; if (m != null && m.Started && !m.Done) return "a command is still running in that pane; wait, interrupt it with run_action sh.ctrlc, or use another tab";
            return null;
        }

        // beírja és lefuttatja a parancsot, megvárja a végét (a következő prompt megjelenését), és visszaadja a kimenetet
        static void RunCommand(TermHost h, Dictionary<string, object> a, Action<string> done)
        {
            string cmd = S(a, "command").Trim(); int tab = I(a, "tab", 0), wait = Math.Max(3, Math.Min(120, I(a, "wait_seconds", 30)));
            TermView v = h.ViewOfTab(tab); string bad = Check(v, cmd); if (bad != null) { done("error: " + bad); return; }
            if (tab > 0 && tab != h.ActiveTab) h.SelectIndex(tab - 1);
            DateTime t0 = DateTime.Now; v.RunCommand(cmd, true); PromptMark mine = null; bool finished = false;
            DispatcherTimer tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            tm.Tick += delegate
            {
                if (finished) return; double el = (DateTime.Now - t0).TotalSeconds; PromptMark m = v.LastMark; if (m != null && m.Started && m.T0 >= t0.AddMilliseconds(-100)) mine = m; string res = null;
                if (mine != null && mine.Done) res = "exit_code: " + (mine.Exit == int.MinValue ? "unknown" : mine.Exit.ToString()) + "\nduration_seconds: " + mine.Seconds.ToString("0.0", IC) + "\noutput:\n" + Out(v.LastOutputText());
                else if (mine == null && el > 6) res = "the command was sent, but LUMEN could not track its completion in this shell. Visible screen:\n" + Out(Screen(v));
                else if (el > wait) res = "still running after " + wait + " s. Output so far:\n" + Out(v.LastOutputText()) + "\n(read_terminal later, or run_action sh.ctrlc to interrupt)";
                if (res != null) { finished = true; tm.Stop(); done(res); }
            };
            tm.Start();
        }
    }
}
