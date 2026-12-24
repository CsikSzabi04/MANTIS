// A MANTIS három saját füle: Vizsgálat, Élő futás, Jelentés.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Mantis.Core;

namespace Mantis.App
{
    /// <summary>A fülek közös állapota: az utolsó vizsgálat és a futás.</summary>
    class Session
    {
        public string DataDir; public ScanReport Report; public string SavedTo = ""; public event Action Changed; public Action<int> Go; public Action<string> Preview; public AuriHost Auri; /// <summary>A jelentés szövege bővült (Auri véleménye), de a vizsgálat ugyanaz.</summary>
        public event Action Noted;
        public void Notify() { if (Changed != null) Changed(); } public void Note() { if (Noted != null) Noted(); }
        public void Save() { try { SavedTo = Reports.Save(Report, Path.Combine(DataDir, "reports")); } catch (Exception ex) { SavedTo = ""; MessageBox.Show("A jelentés nem menthető: " + ex.Message, "MANTIS"); } }
    }

    class ScanView : Grid
    {
        Session s; TextBox path; CheckBox online; Button go; StackPanel steps = new StackPanel(), project = new StackPanel(), left = new StackPanel(); WrapPanel recent = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; TextBlock status = Ui.Txt("", 12, Ui.Muted, false); Engine eng; Dictionary<string, TextBlock[]> rows = new Dictionary<string, TextBlock[]>(); string RecentFile { get { return Path.Combine(s.DataDir, "recent.txt"); } }
        public ScanView(Session ss)
        {
            s = ss; AllowDrop = true; Background = Brushes.Transparent; Ui.Rows(this, 0, -1); StackPanel top = new StackPanel(); Grid bar = new Grid(); Ui.Cols(bar, -1, 0, 0); path = Ui.Field(""); path.KeyDown += delegate (object o, KeyEventArgs e) { if (e.Key == Key.Enter && go.IsEnabled) Toggle(); }; Grid ph = Ui.Hint(path, "Projektmappa útvonala – írd be, tallózd, vagy húzd ide"); ph.Margin = new Thickness(0, 0, 8, 0); bar.Children.Add(ph);
            Button br = Ui.Btn("📂 Tallózás", 0, Browse); br.Margin = new Thickness(0, 0, 8, 0); bar.Children.Add(Ui.At(br, 0, 1)); go = Ui.Btn("🔍 Vizsgálat", 1, Toggle); go.Margin = new Thickness(0); bar.Children.Add(Ui.At(go, 0, 2)); top.Children.Add(bar);
            WrapPanel op = new WrapPanel { Margin = new Thickness(2, 9, 0, 0) }; online = Ui.Check("Hálózati ellenőrzés", true, "Elavult és sebezhető csomagok keresése. Csak a csomagok neve és változata megy ki (npm, PyPI, NuGet, OSV.dev), a forráskód nem."); op.Children.Add(online); op.Children.Add(status); top.Children.Add(op); top.Children.Add(recent); Children.Add(top);
            Grid body = new Grid { Margin = new Thickness(0, 8, 0, 0) }; Ui.Cols(body, -1, 16, -1); left.Children.Add(Ui.Head("Futószalag")); left.Children.Add(Ui.Box(steps)); body.Children.Add(Ui.Scroll(left)); body.Children.Add(Ui.At(Ui.Scroll(project), 0, 2)); Children.Add(Ui.At(body, 1, 0));
            foreach (IScanModule m in new Engine().Modules) { Grid g = new Grid { Margin = new Thickness(0, 4, 0, 4) }; Ui.Cols(g, 24, -1, 0); TextBlock i = Ui.Txt("○", 13, Ui.Muted, true), t = Ui.Txt("", 11.5, Ui.Muted, false), n = Ui.Txt("", 12, Ui.Text, true); t.TextWrapping = TextWrapping.Wrap; StackPanel sp = new StackPanel(); sp.Children.Add(Ui.Txt(m.Name, 13, Ui.Text, true)); sp.Children.Add(t); i.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(i); g.Children.Add(Ui.At(sp, 0, 1)); g.Children.Add(Ui.At(n, 0, 2)); steps.Children.Add(g); rows[m.Id] = new TextBlock[] { i, t, n }; }
            DragOver += delegate (object o, DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }; Drop += delegate (object o, DragEventArgs e) { string[] f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0 && Directory.Exists(f[0])) path.Text = f[0]; };
            Recent(null); Project(); s.Changed += Project;
        }
        void Browse() { using (System.Windows.Forms.FolderBrowserDialog d = new System.Windows.Forms.FolderBrowserDialog { Description = "Melyik projektet vizsgáljam?", SelectedPath = Directory.Exists(path.Text) ? path.Text : "" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) path.Text = d.SelectedPath; }
        void Recent(string add)
        {
            List<string> l = new List<string>(); try { if (File.Exists(RecentFile)) l.AddRange(File.ReadAllLines(RecentFile)); } catch { } if (add != null) { l.RemoveAll(delegate (string x) { return x.Equals(add, StringComparison.OrdinalIgnoreCase); }); l.Insert(0, add); if (l.Count > 6) l.RemoveRange(6, l.Count - 6); try { File.WriteAllLines(RecentFile, l.ToArray()); } catch { } }
            recent.Children.Clear(); foreach (string x in l) { string p = x; if (!Directory.Exists(p)) continue; Button b = Ui.Btn("↺ " + Util.Trunc(Path.GetFileName(p), 32), 0, delegate { path.Text = p; }); b.ToolTip = p; recent.Children.Add(b); } if (path.Text.Length == 0 && l.Count > 0) path.Text = l[0];
        }
        public void Scan(string p) { path.Text = p; if (eng == null) Toggle(); }
        void Toggle()
        {
            if (eng != null) { eng.Cancel(); status.Text = "Megszakítás…"; return; } string root = path.Text.Trim().Trim('"'); if (!Directory.Exists(root)) { status.Text = "Ez a mappa nem létezik."; return; }
            eng = new Engine(); Engine e = eng; go.Content = "■ Megszakítás"; status.Text = ""; foreach (TextBlock[] r in rows.Values) { r[0].Text = "○"; r[0].Foreground = Ui.Muted; r[1].Text = r[2].Text = ""; } bool net = online.IsChecked == true;
            e.ModuleChanged = delegate (ModuleResult m) { string st = m.State, msg = m.Message; int n = m.Findings; double sec = m.Seconds; Post(delegate { TextBlock[] r = rows[m.Id]; r[0].Text = st == "run" ? "◐" : st == "ok" ? "✓" : st == "skip" ? "–" : "✗"; r[0].Foreground = st == "error" ? Brand.B(Brand.Critical) : st == "skip" ? Ui.Muted : Brand.B(Brand.Accent); r[1].Text = st == "run" ? "folyamatban…" : msg + "  ·  " + sec.ToString("0.0") + " mp"; r[2].Text = st == "ok" ? n + " találat" : ""; if (st == "run") status.Text = ""; }); }; e.Progress = delegate (string t) { Post(delegate { status.Text = t; }); };
            ThreadPool.QueueUserWorkItem(delegate { ScanReport r = null; string err = null; try { r = e.Scan(new ScanOptions { Root = root, Online = net }); s.Auri.Recall(r); } catch (Exception ex) { err = ex.Message; } Post(delegate { eng = null; go.Content = "🔍 Vizsgálat"; if (r == null) { status.Text = "Hiba: " + err; return; } s.Report = r; s.Save(); Recent(r.Root); status.Text = r.Findings.Count + " találat, " + (r.Finished - r.Started).TotalSeconds.ToString("0.0") + " mp alatt"; s.Notify(); }); });
        }
        void Post(Action a) { Dispatcher.BeginInvoke(a); }
        void Project()
        {
            project.Children.Clear(); project.Children.Add(Ui.Head("Eredmény")); ScanReport r = s.Report; if (r == null) { project.Children.Add(Ui.Box(Ui.Wrap("Válassz egy mappát, és indítsd el a vizsgálatot.\n\nA MANTIS beolvassa a projektet, megkeresi a hibákat, a kockázatos részeket és az elavult csomagokat. A vizsgálat csak olvas; a projektet futtatni csak a te jóváhagyásoddal fogja, elkülönített másolatban.", 13, Ui.Muted))); return; }
            StackPanel p = new StackPanel(); p.Children.Add(Ui.Txt(r.Project.Name, 19, Brushes.White, true)); p.Children.Add(Ui.Wrap(r.Project.Summary() + "\n" + r.Project.FileCount + " fájl · " + r.Project.LineCount.ToString("N0") + " sor · " + r.Dependencies.FindAll(delegate (Dependency d) { return !d.Transitive; }).Count + " közvetlen csomag", 12.5, Ui.Muted)); foreach (string n in r.Project.Notes) p.Children.Add(Ui.Wrap("• " + n, 12, Brand.B(Brand.High))); project.Children.Add(Ui.Box(p));
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 4) }; Ui.Cols(g, -1, -1, -1, -1, -1); int k = 0; foreach (Severity v in new Severity[] { Severity.Critical, Severity.High, Severity.Medium, Severity.Low, Severity.Info }) { StackPanel t = new StackPanel(); t.Children.Add(new TextBlock { Text = r.Count(v).ToString(), FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Brand.B(Ui.Of(v)) }); t.Children.Add(Ui.Txt(Names.Of(v), 11, Ui.Muted, false)); Border b = Ui.Box(t); b.Padding = new Thickness(10, 6, 6, 8); b.Margin = new Thickness(k == 0 ? 0 : 6, 0, 0, 0); g.Children.Add(Ui.At(b, 0, k++)); } project.Children.Add(g);
            WrapPanel w = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; w.Children.Add(Ui.Btn("📋 Jelentés megnyitása", 1, delegate { s.Go(2); })); w.Children.Add(Ui.Btn("📝 Összegzés", 0, delegate { s.Go(4); })); if (r.Project.Starts.Count > 0) w.Children.Add(Ui.Btn("📡 Indítás és megfigyelés", 0, delegate { s.Go(1); })); project.Children.Add(w); project.Children.Add(Ui.Txt("Pontszám: " + r.Score + " / 100 (tájékoztató érték)", 12, Ui.Muted, false));
        }
    }

    class LogLine { public string Text { get; set; } public Brush Color { get; set; } }

    class LiveView : Grid
    {
        Session s; ComboBox pick; Button go; CheckBox env, install, routes; TextBlock info, stats; WrapPanel ports = new WrapPanel(); ListBox log; ObservableCollection<LogLine> lines = new ObservableCollection<LogLine>(); List<LogLine> pending = new List<LogLine>(); ProjectRunner run; DispatcherTimer flush; ScanReport shown; Thread worker; int lastPorts = -1;
        public LiveView(Session ss)
        {
            s = ss; Ui.Rows(this, 0, 0, -1); StackPanel top = new StackPanel(); Grid bar = new Grid(); Ui.Cols(bar, -1, 0); pick = new ComboBox { FontSize = 13, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 8, 0) }; pick.SelectionChanged += delegate { Info(); }; bar.Children.Add(pick); go = Ui.Btn("▶ Indítás izoláltan", 1, Toggle); go.Margin = new Thickness(0); bar.Children.Add(Ui.At(go, 0, 1)); top.Children.Add(bar);
            info = Ui.Wrap("", 12, Ui.Muted); info.Margin = new Thickness(2, 8, 0, 6); top.Children.Add(info); WrapPanel op = new WrapPanel { Margin = new Thickness(2, 0, 0, 4) }; install = Ui.Check("Függőségek telepítése", false, "A munkamásolatban, a csomagok telepítő szkriptjei nélkül (--ignore-scripts, ahol a csomagkezelő támogatja)."); env = Ui.Check(".env átadása", true, "Kikapcsolva a másolatból kimaradnak a .env fájlok, így a program nem éri el a valódi szolgáltatásokat."); routes = Ui.Check("Végpontok próbája (GET)", false, "A forrásban talált, paraméter nélküli GET végpontok lekérése a futó programtól."); op.Children.Add(install); op.Children.Add(env); op.Children.Add(routes); top.Children.Add(op); Children.Add(top);
            StackPanel mid = new StackPanel(); stats = Ui.Txt("Nem fut", 12.5, Ui.Text, true); mid.Children.Add(stats); mid.Children.Add(ports); ports.Margin = new Thickness(0, 6, 0, 0); Children.Add(Ui.At(Ui.Box(mid), 1, 0));
            log = Ui.List(); log.ItemsSource = lines; log.FontFamily = Ui.Mono; log.FontSize = 12.5; FrameworkElementFactory f = new FrameworkElementFactory(typeof(TextBlock)); f.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text")); f.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Color")); f.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap); f.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 1, 6, 1)); log.ItemTemplate = new DataTemplate { VisualTree = f }; Children.Add(Ui.At(new Border { Background = Brand.B(Colors.Black, 120), BorderBrush = Ui.CardLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(6), Child = log }, 2, 0));
            log.KeyDown += delegate (object o, KeyEventArgs e) { if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && log.SelectedItem != null) try { Clipboard.SetText(((LogLine)log.SelectedItem).Text); } catch { } };
            flush = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; flush.Tick += delegate { Flush(); }; s.Changed += Reload; Reload();
        }
        void Reload()
        {
            if (run != null || s.Report == shown && shown != null) return; shown = s.Report; pick.ItemsSource = shown == null ? null : shown.Project.Starts; pick.IsEnabled = go.IsEnabled = shown != null && shown.Project.Starts.Count > 0; if (go.IsEnabled) { int i = shown.Project.Starts.FindIndex(delegate (StartCandidate c) { return c.ToolFound; }); pick.SelectedIndex = Math.Max(0, i); } lines.Clear(); ports.Children.Clear(); stats.Text = "Nem fut"; Info();
        }
        void Info()
        {
            StartCandidate c = pick.SelectedItem as StartCandidate; if (shown == null) { info.Text = "Előbb vizsgálj meg egy projektet a Vizsgálat fülön."; return; } if (c == null) { info.Text = "Ebben a projektben nem találtam elindítható programot."; return; }
            install.IsEnabled = c.Install.Length > 0; install.IsChecked = c.NeedsInstall; env.IsEnabled = shown.Project.EnvFiles.Count > 0; go.IsEnabled = c.ToolFound || run != null;
            info.Text = (c.ToolFound ? "" : "⚠ Hiányzik ez az eszköz: " + c.Tool + ". A Fejlesztői Hubban telepítheted.\n") + "Honnan: " + c.Why + "  ·  Mappa: " + (c.Dir.Length > 0 ? c.Dir : "gyökér") + "\nEldobható másolatban fut: a projektedbe és a fájljaid közé nem tud írni, a gép környezeti titkait nem kapja meg. Olvasni és hálózatot használni tud, ezért ismeretlen eredetű kódot így se indíts.";
        }
        void Toggle()
        {
            if (run != null) { run.Stop(); go.IsEnabled = false; stats.Text = "Leállítás…"; return; } StartCandidate c = pick.SelectedItem as StartCandidate; if (c == null) return; lines.Clear(); ports.Children.Clear(); lastPorts = -1; ScanReport rep = shown; rep.Findings.RemoveAll(delegate (Finding f) { return f.RuleId.StartsWith("run."); }); int found = 0; pick.IsEnabled = false; go.Content = "■ Leállítás"; stats.Text = "Előkészítés…"; flush.Start(); run = new ProjectRunner(); ProjectRunner r = run;
            r.Log = delegate (string t, int k) { lock (pending) pending.Add(new LogLine { Text = t, Color = k == 2 ? Brand.B(Brand.Accent) : k == 1 ? Brand.B(Color.FromRgb(255, 176, 120)) : Ui.Text }); }; r.Found = delegate { Interlocked.Increment(ref found); }; r.Stats = delegate (LiveStats x) { Dispatcher.BeginInvoke(new Action(delegate { if (run == r) Show(x, found); })); };
            RunOptions o = new RunOptions { Root = rep.Root, Start = c, Install = install.IsChecked == true && install.IsEnabled, WithEnv = env.IsChecked == true, ProbeRoutes = routes.IsChecked == true };
            worker = new Thread(delegate () { List<Finding> fs = new List<Finding>(); RunResult res = null; string err = null; try { res = r.Run(o, fs); } catch (Exception ex) { err = ex.Message; } Dispatcher.BeginInvoke(new Action(delegate { run = null; Flush(); flush.Stop(); go.Content = "▶ Indítás izoláltan"; go.IsEnabled = pick.IsEnabled = true; if (res == null) { stats.Text = "Nem indult el: " + err; return; } stats.Text = "Vége: " + res.State + (res.ExitCode.HasValue ? " (kód " + res.ExitCode + ")" : "") + "  ·  " + res.Seconds.ToString("0") + " mp  ·  " + fs.Count + " futásidejű találat"; ports.Children.Clear(); rep.Run = res; rep.Findings.AddRange(fs); rep.Sort(); rep.Finished = DateTime.Now; if (s.Report == rep) { s.Save(); s.Notify(); } })); }) { IsBackground = true }; worker.Start();
        }
        void Show(LiveStats x, int found)
        {
            stats.Text = "● " + x.State + "  ·  " + x.Seconds.ToString("0") + " mp  ·  CPU " + x.CpuPct.ToString("0") + "%  ·  " + x.MemMb.ToString("0") + " MB  ·  " + x.Procs + " folyamat  ·  " + x.Remotes.Count + " kimenő kapcsolat  ·  " + found + " találat"; int sig = 0; foreach (PortHit p in x.Ports) sig += p.Port * 3 + (p.Http ? 1 : 0); if (sig == lastPorts) return; lastPorts = sig; ports.Children.Clear();
            foreach (PortHit p in x.Ports) { string u = p.Url; ports.Children.Add(Ui.Pill(p.Address + ":" + p.Port + (p.Http ? "  HTTP " + p.Status + (p.Title.Length > 0 ? "  „" + Util.Trunc(p.Title, 40) + "”" : "") : ""), Brand.Soft)); if (p.Http) { ports.Children.Add(Ui.Btn("🌐 Böngésző", 0, delegate { Ui.Open(u); })); ports.Children.Add(Ui.Btn("📺 Előnézet a terminálban", 0, delegate { s.Preview(u); })); } }
        }
        void Flush()
        {
            List<LogLine> l; lock (pending) { if (pending.Count == 0) return; l = new List<LogLine>(pending); pending.Clear(); } if (l.Count > 2000) l = l.GetRange(l.Count - 2000, 2000); foreach (LogLine x in l) lines.Add(x); while (lines.Count > 5000) lines.RemoveAt(0); log.ScrollIntoView(lines[lines.Count - 1]);
        }
        /// <summary>Az ablak bezárásakor: leállítás, és a munkamásolat törlésének megvárása.</summary>
        public void Shutdown() { if (run != null) { run.Stop(); if (worker != null) worker.Join(8000); } }
        public void AutoStart() { if (run == null && go.IsEnabled) Toggle(); }
    }

    class ReportView : Grid
    {
        Session s; ListBox list; StackPanel detail = new StackPanel(); WrapPanel sev = new WrapPanel(); ComboBox cat; TextBox find; Severity? only; TextBlock empty; ScrollViewer side; bool building; Button auri; Border box; Finding shown;
        public ReportView(Session ss)
        {
            s = ss; Ui.Rows(this, 0, 0, -1); Children.Add(sev); Grid f = new Grid { Margin = new Thickness(0, 2, 0, 8) }; Ui.Cols(f, 190, 8, -1, 8, 0); cat = new ComboBox { FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5) }; cat.SelectionChanged += delegate { if (!building) Fill(); }; f.Children.Add(cat); find = Ui.Field(""); find.TextChanged += delegate { Fill(); }; f.Children.Add(Ui.At(Ui.Hint(find, "Szűrés (cím, fájl, szabály)"), 0, 2));
            StackPanel ex = new StackPanel { Orientation = Orientation.Horizontal }; auri = Ui.Btn("✨ Auri", 0, AuriAll); ex.Children.Add(auri); ex.Children.Add(Ui.Btn("🌐 HTML", 1, delegate { File_("report.html"); })); ex.Children.Add(Ui.Btn("MD", 0, delegate { File_("report.md"); })); ex.Children.Add(Ui.Btn("📂 Mappa", 0, delegate { if (s.SavedTo.Length > 0) Ui.Open(s.SavedTo); })); f.Children.Add(Ui.At(ex, 0, 4)); Children.Add(Ui.At(f, 1, 0));
            Grid b = new Grid(); Ui.Cols(b, -1, 14, -1); list = Ui.List(); list.SelectionChanged += delegate { Detail(); }; list.MouseDoubleClick += delegate (object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Left && ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) != null) OpenSelected(); }; list.PreviewKeyDown += delegate (object o, KeyEventArgs e) { if (e.Key == Key.Enter) { OpenSelected(); e.Handled = true; } }; FrameworkElementFactory cc = new FrameworkElementFactory(typeof(ContentControl)); cc.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding { Converter = new RowMaker { Open = delegate (Finding x) { list.SelectedItem = x; Edit(x, null); } } }); list.ItemTemplate = new DataTemplate { VisualTree = cc }; b.Children.Add(list); empty = Ui.Wrap("", 13, Ui.Muted); empty.Margin = new Thickness(6); empty.IsHitTestVisible = false; /* a lista fölött fekszik: üresen is elnyelné a kattintást és a görgőt */ b.Children.Add(empty); side = Ui.Scroll(detail); b.Children.Add(Ui.At(side, 0, 2)); Children.Add(Ui.At(b, 2, 0)); s.Changed += Reload; s.Auri.Changed += AuriSaid; Reload();
        }
        // ---- Auri véleménye
        List<Finding> AuriTodo() { List<Finding> l = list.ItemsSource as List<Finding>; return l == null ? new List<Finding>() : l.FindAll(delegate (Finding f) { return f.Severity > Severity.Info && (f.Ai == null || !f.Ai.Has) && AiQuestion.WhyNot(f).Length == 0; }); }
        void AuriAll() { if (s.Auri.Busy) { s.Auri.Stop(); return; } List<Finding> l = AuriTodo(); if (!s.Auri.On || l.Count == 0) AuriSettings(); else s.Auri.Ask(l, false); }
        public void AuriSettings() { Card(s.Auri.Settings(Detail)); }
        void Card(UIElement e) { detail.Children.Clear(); detail.Children.Add(e); box = null; side.ScrollToTop(); }
        void AuriButton()
        {
            int n = AuriTodo().Count; bool on = s.Auri.On; auri.Content = s.Auri.Busy ? "■ Auri " + s.Auri.Done + "/" + s.Auri.Total : on && n > 0 ? "✨ Auri (" + n + ")" : "✨ Auri"; auri.ToolTip = s.Auri.Busy ? "Leállítás. " + s.Auri.Status : !on ? "Második vélemény egy nyelvi modelltől. Ki van kapcsolva; kattints a beállításhoz." : n > 0 ? "Megkérdezi Aurit a listában látható " + n + " biztonsági találatról, egyenként. A szűrőkkel szűkítheted." : "A látható találatok közül nincs mit megkérdezni. Kattints a beállításhoz.";
        }
        void AuriSaid(Finding f) { AuriButton(); if (f != null || !s.Auri.Busy) list.Items.Refresh(); if (box != null && shown != null && (f == null || f == shown)) box.Child = s.Auri.Box(shown, AuriSettings, AuriShow); }
        void AuriShow(AiQuestion q) { Card(s.Auri.Preview(q, Detail)); }
        void OpenSelected() { Finding f = list.SelectedItem as Finding; if (f != null && f.File.Length > 0) Edit(f, null); }
        void File_(string n) { if (s.SavedTo.Length > 0) Ui.Open(Path.Combine(s.SavedTo, n)); }
        void Reload()
        {
            building = true; object old = cat.SelectedItem; cat.Items.Clear(); cat.Items.Add("Minden kategória"); if (s.Report != null) foreach (Category c in Enum.GetValues(typeof(Category))) if (s.Report.Findings.Exists(delegate (Finding f) { return f.Category == c; })) cat.Items.Add(Names.Of(c)); cat.SelectedItem = old != null && cat.Items.Contains(old) ? old : cat.Items[0]; building = false; Chips(); Fill();
        }
        void Chips()
        {
            sev.Children.Clear(); if (s.Report == null) return; Action<string, Severity?, Color> add = delegate (string t, Severity? v, Color c) { Button b = Ui.Btn(t, 0, delegate { only = v; Chips(); Fill(); }); b.Foreground = Brand.B(c); if (only == v) b.Background = Brand.B(c, 60); sev.Children.Add(b); };
            add("Összes " + s.Report.Findings.Count, null, Brand.Accent); foreach (Severity v in new Severity[] { Severity.Critical, Severity.High, Severity.Medium, Severity.Low, Severity.Info }) add(Names.Of(v) + " " + s.Report.Count(v), v, Ui.Of(v));
        }
        void Fill()
        {
            string q = find.Text.Trim().ToLowerInvariant(), k = cat.SelectedIndex > 0 ? (string)cat.SelectedItem : null; List<Finding> l = s.Report == null ? new List<Finding>() : s.Report.Findings.FindAll(delegate (Finding f) { return (only == null || f.Severity == only) && (k == null || Names.Of(f.Category) == k) && (q.Length == 0 || (f.Title + " " + f.File + " " + f.RuleId).ToLowerInvariant().Contains(q)); });
            Finding was = list.SelectedItem as Finding; list.ItemsSource = l; AuriButton(); empty.Text = l.Count > 0 ? "" : s.Report == null ? "Még nincs jelentés. Indíts egy vizsgálatot." : "Nincs ilyen találat."; if (l.Count > 0) list.SelectedItem = was != null && l.Contains(was) ? was : l[0]; else { detail.Children.Clear(); box = null; }
        }
        class RowMaker : System.Windows.Data.IValueConverter
        {
            public Action<Finding> Open;
            public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c)
            {
                Finding f = v as Finding; if (f == null) return null; Grid g = new Grid { Margin = new Thickness(8, 6, 8, 6) }; Ui.Cols(g, 12, -1, 0); g.Children.Add(new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Brand.B(Ui.Of(f.Severity)), HorizontalAlignment = HorizontalAlignment.Left }); StackPanel s = new StackPanel(); TextBlock a = Ui.Txt(f.Title, 13, Ui.Text, true), b = Ui.Txt(Names.Of(f.Severity) + "  ·  " + (f.File.Length > 0 ? f.Where : Names.Of(f.Category)), 11, Ui.Muted, false); if (f.Ai != null && f.Ai.Has) b.Inlines.Add(new Run("  ·  ✨ " + f.Ai.Short) { Foreground = Brand.B(AuriHost.Of(f.Ai)) }); a.TextTrimming = b.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(a); s.Children.Add(b); g.Children.Add(Ui.At(s, 0, 1)); if (f.File.Length > 0) { Button o = Ui.Btn("↗", 0, delegate { Open(f); }); o.ToolTip = "Megnyitás a szerkesztőben: " + f.Where; o.FontSize = 13; o.Padding = new Thickness(9, 2, 9, 4); o.Margin = new Thickness(8, 0, 0, 0); o.VerticalAlignment = VerticalAlignment.Center; o.Foreground = Brand.B(Brand.Soft); g.Children.Add(Ui.At(o, 0, 2)); } return g;
            }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return null; }
        }
        void Detail()
        {
            detail.Children.Clear(); box = null; Finding f = list.SelectedItem as Finding; if (f != shown) side.ScrollToTop(); shown = f; if (f == null) return; StackPanel d = new StackPanel(); WrapPanel w = new WrapPanel(); w.Children.Add(Ui.Pill(Names.Of(f.Severity), Ui.Of(f.Severity))); w.Children.Add(Ui.Pill(Names.Of(f.Category), Brand.Info)); w.Children.Add(Ui.Pill(Names.Of(f.Confidence), Brand.Info)); d.Children.Add(w); TextBlock h = Ui.Wrap(f.Title, 17, Brushes.White); h.FontWeight = FontWeights.SemiBold; d.Children.Add(h);
            if (f.File.Length > 0) { TextBlock p = Links.At(s, f.File, f.Line, 12.5); p.Margin = new Thickness(0, 4, 0, 0); d.Children.Add(p); } TextBlock x = Links.Rich(s, f.Detail, 13, Ui.Text); x.Margin = new Thickness(0, 10, 0, 0); d.Children.Add(x);
            UIElement code = CodeOf(f); if (code != null) d.Children.Add(code); if (f.Trace.Count > 0) { d.Children.Add(Ui.Head(f.Category == Category.Dependency ? "Így kerül a projektbe" : "Az érték útja")); d.Children.Add(Links.Steps(s, f.Trace)); } Mono(d, "Bizonyíték az élő próbából", f.Proof); Mono(d, "Így használná ki egy támadó", f.Attack);
            if (f.Fix.Length > 0) { d.Children.Add(Ui.Head("Javítás")); d.Children.Add(Links.Rich(s, f.Fix, 13, Brand.B(Brand.Soft))); }
            box = new Border { Child = s.Auri.Box(f, AuriSettings, AuriShow) }; d.Children.Add(box);
            WrapPanel b = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; if (f.File.Length > 0) { bool first = true; foreach (Editor ed in Editors.All(s)) { Editor e = ed; b.Children.Add(Ui.Btn("💠 " + e.Name, first ? 1 : 0, delegate { Edit(f, e); })); first = false; } b.Children.Add(Ui.Btn("📂 Mappában", 0, delegate { Editors.Reveal(s, f.File); })); } if (f.Reference.StartsWith("https://")) b.Children.Add(Ui.Btn("🌐 Leírás", 0, delegate { Ui.Open(f.Reference); })); b.Children.Add(Ui.Btn("📋 Másolás", 0, delegate { string way = ""; foreach (TraceStep q in f.Trace) way += "\n  " + q.Where + "  " + q.Note; Clipboard.SetText(f.Title + "\n" + f.Where + "\n" + f.Detail + (way.Length > 0 ? "\nÚtja:" + way : "") + (f.Proof.Length > 0 ? "\nBizonyíték: " + f.Proof : "") + "\nJavítás: " + f.Fix); })); d.Children.Add(b); TextBlock id = Ui.Txt(f.RuleId + (f.File.Length > 0 ? "  ·  megnyitás: ↗, a zöld hivatkozások, a kódsorok, vagy dupla kattintás a listában" : ""), 11, Ui.Muted, false); d.Children.Add(id); detail.Children.Add(Ui.Box(d));
        }
        static void Mono(StackPanel d, string head, string t) { if (t.Length == 0) return; d.Children.Add(Ui.Head(head)); TextBlock x = Ui.Wrap(t, 12, Ui.Text); x.FontFamily = Ui.Mono; d.Children.Add(new Border { Background = Brand.B(Colors.Black, 130), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 8), Child = x }); }
        void Edit(Finding f, Editor e) { Editors.OpenIn(s, f.File, f.Line, e); }
        /// <summary>A hibás sor a környezetével, közvetlenül a lemezről. Titkot tartalmazó találatnál csak a kitakart részlet látszik.</summary>
        UIElement CodeOf(Finding f)
        {
            string[] l = null; string file = Editors.Resolve(s, f.File); try { if (f.Line > 0 && f.Category != Category.Secret && file != null && File.Exists(file) && new FileInfo(file).Length < 2000000) l = File.ReadAllLines(file); } catch { }
            StackPanel p = new StackPanel(); if (l == null || f.Line > l.Length) { if (f.Snippet.Length == 0) return null; TextBlock c = Ui.Wrap(f.Snippet, 12.5, Ui.Text); c.FontFamily = Ui.Mono; p.Children.Add(c); }
            else for (int i = Math.Max(1, f.Line - 4); i <= Math.Min(l.Length, f.Line + 4); i++) { bool hit = i == f.Line; Grid g = new Grid { Background = hit ? Brand.B(Brand.Accent, 40) : Brushes.Transparent }; Ui.Cols(g, 44, -1); TextBlock n = Ui.Txt(i.ToString(), 12, hit ? Brand.B(Brand.Soft) : Ui.Muted, false), t = Ui.Txt(SecretModule.MaskLine(Util.Trunc(l[i - 1].Replace("\t", "    "), 400)), 12, Ui.Text, false); n.FontFamily = t.FontFamily = Ui.Mono; n.HorizontalAlignment = HorizontalAlignment.Right; n.VerticalAlignment = VerticalAlignment.Top; n.Margin = new Thickness(0, 1, 10, 1); t.Margin = new Thickness(0, 1, 0, 1); if (hit) t.TextWrapping = TextWrapping.Wrap; else t.TextTrimming = TextTrimming.CharacterEllipsis; g.Children.Add(n); g.Children.Add(Ui.At(t, 0, 1)); int ln = i; g.Cursor = Cursors.Hand; g.ToolTip = "Megnyitás ezen a soron"; if (!hit) { g.MouseEnter += delegate { g.Background = Ui.Faint; }; g.MouseLeave += delegate { g.Background = Brushes.Transparent; }; } g.MouseLeftButtonUp += delegate { Editors.OpenIn(s, f.File, ln, null); }; p.Children.Add(g); }
            return new Border { Background = Brand.B(Colors.Black, 130), CornerRadius = new CornerRadius(8), Padding = new Thickness(4, 8, 8, 8), Margin = new Thickness(0, 10, 0, 0), Child = p };
        }
    }
}
