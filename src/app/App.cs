// MANTIS.exe: a LUMEN ablakkerete zöld-feketében, hat füllel. A Hub és a Terminál csak első megnyitáskor épül fel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using GlassControlWpf;
using GlassTerm;
using IOPath = System.IO.Path;

namespace Mantis.App
{
    public static class Program
    {
        static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
        static void Crash(Exception e) { try { string f = IOPath.Combine(Base, @"data\crash.log"); if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now + " " + e + Environment.NewLine); } catch { } }
        // Kapcsolók: [mappa]  /tab <0-6>  /run  /shot <png> [/after <ms>] (az utóbbiak teszteléshez)
        [STAThread] public static void Main(string[] a)
        {
            string data = IOPath.Combine(Base, "data"); Directory.CreateDirectory(data); Loc.UseFile(IOPath.Combine(data, "language.txt")); Loc.Add(Assembly.GetExecutingAssembly(), "lang.tsv"); if (!File.Exists(IOPath.Combine(Base, "hwrender.txt"))) RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            Application app = new Application(); app.DispatcherUnhandledException += delegate (object o, DispatcherUnhandledExceptionEventArgs e) { Crash(e.Exception); e.Handled = true; }; AppDomain.CurrentDomain.UnhandledException += delegate (object o, UnhandledExceptionEventArgs e) { Crash(e.ExceptionObject as Exception); }; GlassMenu.ApplyTheme();
            try { Shell w = new Shell(Base, data); string dir = a.Length > 0 && Directory.Exists(a[0]) ? a[0] : null; Func<string, string> opt = delegate (string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }; w.Loaded += delegate { if (dir != null) w.ScanProject(dir); int t; if (int.TryParse(opt("/tab"), out t)) w.Select(t); if (Array.IndexOf(a, "/run") >= 0) w.RunWhenReady(); string shot = opt("/shot"); int ms; if (!int.TryParse(opt("/after"), out ms)) ms = 3000; if (shot != null) { DispatcherTimer d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; d.Tick += delegate { d.Stop(); if (int.TryParse(opt("/tab"), out t)) w.Select(t); w.Dispatcher.BeginInvoke(new Action(delegate { try { w.Shot(shot); } catch (Exception ex) { Crash(ex); } w.Close(); }), DispatcherPriority.ApplicationIdle); }; d.Start(); } }; app.Run(w); } catch (Exception ex) { Crash(ex); MessageBox.Show(ex.Message, "MANTIS"); }
        }
    }

    class Shell : Window
    {
        const double WM = 20; static readonly string[] Titles = { "🔍 Vizsgálat", "📡 Élő futás", "📋 Jelentés", "🔌 Kapcsolatok", "📝 Összegzés", "🛠️ Fejlesztői Hub", "💻 Terminál" }, Short = { "vizsgálat", "élő futás", "jelentés", "kapcsolatok", "összegzés", "fejlesztés", "terminál" };
        readonly string baseDir, data; Session s; ScanView scan; LiveView live; ReportView report; UIElement[] views = new UIElement[7]; List<Button> tabs = new List<Button>(); Grid content; TextBlock title; Border root, shadow; RectangleGeometry clip; Grid handles; int cur; bool max; Rect restore; TermHost term; DateTime termAt; int quick;

        public Shell(string b, string d)
        {
            baseDir = b; data = d; Title = "MANTIS"; Rect wa = SystemParameters.WorkArea; Width = Math.Min(1080 + 2 * WM, wa.Width); Height = Math.Min(740 + 2 * WM, wa.Height); MinWidth = Math.Min(860 + 2 * WM, Width); MinHeight = Math.Min(580 + 2 * WM, Height); ResizeMode = ResizeMode.CanMinimize; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Inter, Segoe UI"); ScrollTheme.Apply(this); ComboTheme.Apply(this); try { Icon = BitmapFrame.Create(new Uri(IOPath.Combine(baseDir, @"assets\Mantis.ico"))); } catch { }
            s = new Session { DataDir = data, Go = Select, Preview = Preview }; s.Auri = new AuriHost(s); Build(); views[0] = scan = new ScanView(s); views[1] = live = new LiveView(s); views[2] = report = new ReportView(s); views[3] = new ConnectionsView(s); views[4] = new SummaryView(s); foreach (UIElement v in views) if (v != null) { v.Visibility = Visibility.Collapsed; content.Children.Add(v); } Select(0); SizeChanged += delegate { SetTitle(); };
        }
        void Build()
        {
            clip = new RectangleGeometry { RadiusX = 16, RadiusY = 16 }; root = new Border { CornerRadius = new CornerRadius(16), Background = Brand.B(Brand.Window, 250), BorderBrush = Brand.B(Brand.Line), BorderThickness = new Thickness(1), Clip = clip, Margin = new Thickness(WM) }; root.SizeChanged += delegate { clip.Rect = new Rect(0, 0, root.ActualWidth, root.ActualHeight); }; Grid g = new Grid(); Ui.Rows(g, 34, 40, -1);
            Grid head = new Grid { Background = Brand.Grad(Brand.HeadTop, Brand.HeadBottom, 90) }; StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(13, 0, 0, 0) }; dots.Children.Add(Dot(Color.FromRgb(255, 95, 86), "Bezárás", Close)); dots.Children.Add(Dot(Color.FromRgb(254, 188, 46), "Kis méret", delegate { WindowState = WindowState.Minimized; })); dots.Children.Add(Dot(Color.FromRgb(40, 200, 64), "Teljes méret", ToggleMax));
            title = Ui.Txt("", 13, Ui.Muted, true); title.HorizontalAlignment = HorizontalAlignment.Center; title.IsHitTestVisible = false; head.Children.Add(title); head.Children.Add(dots); head.Children.Add(Logo()); head.MouseLeftButtonDown += Drag; g.Children.Add(head);
            StackPanel nav = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; for (int i = 0; i < Titles.Length; i++) { int k = i; Button t = Ui.Btn(Titles[i], 0, delegate { Select(k); }); t.FontSize = 12.5; t.Padding = new Thickness(14, 4, 14, 5); t.Margin = new Thickness(3, 0, 3, 0); tabs.Add(t); nav.Children.Add(t); }
            Border bar = new Border { Background = Brand.B(Color.FromRgb(0x10, 0x15, 0x12)), BorderBrush = Brand.B(Colors.White, 30), BorderThickness = new Thickness(0, 1, 0, 1), Child = nav }; bar.MouseLeftButtonDown += Drag; g.Children.Add(Ui.At(bar, 1, 0)); GlassMenu.Attach(head, Menu); GlassMenu.Attach(bar, Menu); content = new Grid { Margin = new Thickness(20) }; g.Children.Add(Ui.At(content, 2, 0)); root.Child = g;
            Border sh = null; int[] al = { 8, 14, 22, 32, 46, 64 }; for (int i = 5; i >= 0; i--) sh = new Border { CornerRadius = new CornerRadius(16 + i * 2), BorderThickness = new Thickness(2), BorderBrush = Brand.B(Colors.Black, (byte)al[5 - i]), Child = sh }; shadow = new Border { Margin = new Thickness(WM - 12, WM - 8, WM - 12, WM - 16), IsHitTestVisible = false, Child = sh }; handles = new Grid { Margin = new Thickness(WM - 5) }; foreach (string h in new string[] { "N", "S", "W", "E", "NW", "NE", "SW", "SE" }) Handle(h); Grid o = new Grid(); o.Children.Add(shadow); o.Children.Add(root); o.Children.Add(handles); Content = o;
        }
        /// <summary>A logó: a termék neve, fekete felirat zöld lapkán.</summary>
        static UIElement Logo()
        {
            StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), IsHitTestVisible = false }; TextBlock m = Ui.Txt("MANTIS", 9.5, Brand.OnAccentBrush, true); m.FontWeight = FontWeights.Bold; b.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = Brand.B(Brand.Accent), Padding = new Thickness(5, 1, 5, 1), VerticalAlignment = VerticalAlignment.Center, Child = m }); return b;
        }
        Button Dot(Color c, string tip, Action a) { Button b = Ui.Btn("", 0, a); b.Width = b.Height = 12; b.Padding = new Thickness(0); b.Margin = new Thickness(0, 0, 8, 0); b.Background = Brand.B(c); b.Template = Ui.Tpl(6); b.ToolTip = tip; return b; }
        MenuEntry[] Menu() { List<MenuEntry> l = new List<MenuEntry>(); for (int i = 0; i < Loc.Codes.Length; i++) { string c = Loc.Codes[i]; l.Add(GlassMenu.Check(Loc.Names[i], Loc.Lang == c, delegate { Loc.SetLang(c); MessageBox.Show("A nyelv a következő indításkor vált. Egyelőre a Hub és a Terminál van lefordítva.", "MANTIS"); })); } return new MenuEntry[] { GlassMenu.Check("Mindig felül", Topmost, delegate { Topmost = !Topmost; }), GlassMenu.Item(max ? "Visszaállítás" : "Teljes méret", "dupla kattintás", ToggleMax), GlassMenu.Item("Auri véleménye…", delegate { Select(2); report.AuriSettings(); }), GlassMenu.Item("Adatmappa megnyitása", delegate { Ui.Open(data); }), new MenuEntry { Header = "Nyelv", Sub = l }, GlassMenu.Sep(), GlassMenu.Item("Kilépés", Close) }; }
        void SetTitle() { if (cur == 6 && term != null) title.Text = term.TitleText; else title.Text = Environment.UserName.ToLower() + " — " + Short[cur] + (s.Report != null && cur < 5 ? " — " + s.Report.Project.Name : ""); }

        public void Select(int i)
        {
            if (i < 0 || i > 6) return; cur = i; if (views[i] == null) { try { views[i] = i == 5 ? (UIElement)MakeHub() : MakeTerm(); } catch (Exception ex) { views[i] = Ui.Wrap("A fül nem tölthető be: " + ex.Message, 13, Brand.B(Brand.High)); } content.Children.Add(views[i]); }
            for (int k = 0; k < 7; k++) { bool on = k == i; tabs[k].Background = on ? Brand.B(Brand.Accent, 48) : Brushes.Transparent; tabs[k].Foreground = on ? Brand.B(Brand.Soft) : Ui.Muted; if (views[k] != null) views[k].Visibility = on ? Visibility.Visible : Visibility.Collapsed; } SetTitle(); if (i == 6) StartTerm(true);
        }
        DevHub MakeHub() { DevHub h = new DevHub(data, delegate (string t, string cwd, string cmd) { Select(6); StartTerm(false); term.RunInNewTab(t, cwd, cmd); }); h.PreviewInTerm = Preview; h.ScanInMantis = ScanProject; return h; }
        UIElement MakeTerm()
        {
            Cfg.Dir = IOPath.Combine(data, "terminal"); Directory.CreateDirectory(Cfg.Dir); term = new TermHost(IOPath.Combine(baseDir, @"assets\fonts"), true); term.Win.WindowActive = delegate { return IsActive; }; term.TitleChanged += SetTitle; term.GridChanged += SetTitle;
            term.AllTabsClosed += delegate { if ((DateTime.Now - termAt).TotalSeconds < 3 && ++quick >= 3) { term.Toast("A shell azonnal leáll – nézd meg a profilt (term.ini)"); termAt = DateTime.MinValue; return; } termAt = DateTime.Now; term.NewTab(ShellProfiles.Default(), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)); }; return new Border { Background = Brand.B(Brand.Window), Margin = new Thickness(-20), Child = term };
        }
        void StartTerm(bool focus) { if (term == null) return; if (termAt == DateTime.MinValue) { termAt = DateTime.Now; quick = 0; term.UpdateLayout(); term.OpenFirst(false); } if (focus) term.FocusCurrent(); }
        void Preview(string url) { Select(6); if (term != null) term.OpenPreview(url); }
        public void ScanProject(string dir) { Select(0); scan.Scan(dir); }
        public void RunWhenReady() { Action h = null; h = delegate { s.Changed -= h; Dispatcher.BeginInvoke(new Action(live.AutoStart), DispatcherPriority.Background); }; s.Changed += h; }
        public void Shot(string f) { root.UpdateLayout(); RenderTargetBitmap r = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32); DrawingVisual v = new DrawingVisual(); using (DrawingContext c = v.RenderOpen()) c.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); r.Render(v); PngBitmapEncoder e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (FileStream o = File.Create(f)) e.Save(o); }
        protected override void OnClosed(EventArgs e) { try { live.Shutdown(); } catch { } try { s.Auri.Stop(); } catch { } try { if (term != null) term.Shutdown(); } catch { } base.OnClosed(e); }

        void Drag(object o, MouseButtonEventArgs e) { if (e.ClickCount == 2) ToggleMax(); else if (!max) try { DragMove(); } catch { } }
        void ToggleMax()
        {
            if (!max) { restore = new Rect(Left, Top, Width, Height); double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11; System.Drawing.Rectangle w = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).WorkingArea; Left = w.X / k; Top = w.Y / k; Width = w.Width / k; Height = w.Height / k; } else { Left = restore.X; Top = restore.Y; Width = restore.Width; Height = restore.Height; }
            max = !max; double r = max ? 0 : 16; root.Margin = new Thickness(max ? 0 : WM); root.CornerRadius = new CornerRadius(r); clip.RadiusX = clip.RadiusY = r; shadow.Visibility = handles.Visibility = max ? Visibility.Collapsed : Visibility.Visible;
        }
        void Handle(string d)
        {
            Border b = new Border { Background = Brushes.Transparent, HorizontalAlignment = d.Contains("W") ? HorizontalAlignment.Left : d.Contains("E") ? HorizontalAlignment.Right : HorizontalAlignment.Stretch, VerticalAlignment = d.Contains("N") ? VerticalAlignment.Top : d.Contains("S") ? VerticalAlignment.Bottom : VerticalAlignment.Stretch, Cursor = d == "N" || d == "S" ? Cursors.SizeNS : d == "W" || d == "E" ? Cursors.SizeWE : d == "NW" || d == "SE" ? Cursors.SizeNWSE : Cursors.SizeNESW }; if (d.Length == 2) b.Width = b.Height = 14; else if (d == "N" || d == "S") { b.Height = 8; b.Margin = new Thickness(14, 0, 14, 0); } else { b.Width = 8; b.Margin = new Thickness(0, 14, 0, 14); }
            Point p0 = new Point(); Rect r0 = new Rect(); b.MouseLeftButtonDown += delegate (object o, MouseButtonEventArgs e) { p0 = PointToScreen(e.GetPosition(this)); r0 = new Rect(Left, Top, Width, Height); b.CaptureMouse(); e.Handled = true; }; b.MouseLeftButtonUp += delegate { b.ReleaseMouseCapture(); };
            b.MouseMove += delegate (object o, MouseEventArgs e) { if (!b.IsMouseCaptured) return; Point p = PointToScreen(e.GetPosition(this)); double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11, dx = (p.X - p0.X) / k, dy = (p.Y - p0.Y) / k, w = r0.Width, h = r0.Height; if (d.Contains("E")) w += dx; if (d.Contains("W")) w -= dx; if (d.Contains("S")) h += dy; if (d.Contains("N")) h -= dy; w = Math.Max(MinWidth, w); h = Math.Max(MinHeight, h); if (d.Contains("W")) Left = r0.Right - w; if (d.Contains("N")) Top = r0.Bottom - h; Width = w; Height = h; }; handles.Children.Add(b);
        }
    }

    /// <summary>Sötét legördülő lista (a rendszeré fehér lenne).</summary>
    static class ComboTheme
    {
        const string X = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='#E4EFE8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='B' Background='Transparent' CornerRadius='7' Padding='9,5'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='B' Property='Background' Value='#4435E06F'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBox'><Setter Property='Foreground' Value='#E4EFE8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='#6E000000' BorderBrush='#30FFFFFF' BorderThickness='1'><TextBlock Text='▾' Foreground='#93A59A' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,10,0'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton><ContentPresenter IsHitTestVisible='False' Margin='10,6,28,6' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/><Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}'><Border Background='#F6101512' BorderBrush='#2C3A32' BorderThickness='1' CornerRadius='10' Padding='4' Margin='0,4,0,0' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='320'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate></Setter.Value></Setter></Style></ResourceDictionary>";
        public static void Apply(FrameworkElement e) { e.Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(X)); }
    }
}
