// Kattintható elemek: fájl:sor, webcím, sebezhetőség-azonosító, és az adatfolyam lépései. Meg a Kapcsolatok fül.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Mantis.Core;

namespace Mantis.App
{
    static class Links
    {
        static readonly Regex Rx = new Regex(@"(?<u>https://[^\s<>""„”]*[^\s<>""„”.,;:)])|\b(?<v>GHSA(?:-[0-9a-z]{4}){3}|CVE-\d{4}-\d{4,}|PYSEC-\d{4}-\d+|RUSTSEC-\d{4}-\d{4}|GO-\d{4}-\d+|MAL-\d{4}-\d+)\b|(?<f>[\w@.\-/\[\]]*[\w\]]\.?[\w]+)(?::(?<l>\d+))?");
        public static Hyperlink Make(string text, string tip, Action go)
        {
            Hyperlink h = new Hyperlink(new Run(text)) { Foreground = Brand.B(Brand.Accent), Cursor = Cursors.Hand, ToolTip = tip }; h.MouseEnter += delegate { h.Foreground = Brand.B(Brand.Soft); }; h.MouseLeave += delegate { h.Foreground = Brand.B(Brand.Accent); }; h.Click += delegate { try { go(); } catch (Exception ex) { MessageBox.Show(ex.Message, "MANTIS"); } }; return h;
        }
        static string Tip(Session s) { List<Editor> l = Editors.All(s); return "Megnyitás" + (l.Count > 0 ? ": " + l[0].Name : ""); }
        static bool Real(Session s, string rel) { string p = Editors.Resolve(s, rel); return p != null && File.Exists(p); }
        /// <summary>Egy fájl és sora hivatkozásként; ha a fájl nincs meg, sima szöveg.</summary>
        public static TextBlock At(Session s, string file, int line, double size)
        {
            TextBlock t = new TextBlock { FontFamily = Ui.Mono, FontSize = size, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap }; string x = file + (line > 0 ? ":" + line : ""); if (Real(s, file)) t.Inlines.Add(Make(x, Tip(s), delegate { Editors.OpenIn(s, file, line, null); })); else t.Text = x; return t;
        }
        /// <summary>Folyó szöveg: ami benne webcím, sebezhetőség vagy a projekt létező fájlja, az kattintható.</summary>
        public static TextBlock Rich(Session s, string text, double size, Brush fg)
        {
            TextBlock t = Ui.Wrap("", size, fg); int at = 0; foreach (Match m in Rx.Matches(text))
            {
                Hyperlink h = null; string v = m.Value; if (m.Groups["u"].Success) h = Make(v, "Megnyitás a böngészőben", delegate { Ui.Open(v); }); else if (m.Groups["v"].Success) h = Make(v, "A sebezhetőség leírása (osv.dev)", delegate { Ui.Open("https://osv.dev/vulnerability/" + v); });
                else if (v.IndexOf('.') > 0 || v.IndexOf('/') > 0) { string f = m.Groups["f"].Value; int l; int.TryParse(m.Groups["l"].Value, out l); if (Real(s, f)) h = Make(v, Tip(s), delegate { Editors.OpenIn(s, f, l, null); }); }
                if (h == null) continue; if (m.Index > at) t.Inlines.Add(new Run(text.Substring(at, m.Index - at))); t.Inlines.Add(h); at = m.Index + m.Length;
            }
            if (at < text.Length) t.Inlines.Add(new Run(text.Substring(at))); return t;
        }
        /// <summary>Az érték útja a belépéstől a bajig; minden lépés egészében kattintható.</summary>
        public static UIElement Steps(Session s, List<TraceStep> l)
        {
            StackPanel p = new StackPanel(); for (int i = 0; i < l.Count; i++)
            {
                TraceStep q = l[i]; bool last = i == l.Count - 1; Color c = last ? Brand.High : i == 0 ? Brand.Info : Brand.Accent; Grid g = new Grid(); Ui.Cols(g, 30, -1, 0); Border n = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Brand.B(c, 60), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0), Child = Ui.Txt((i + 1).ToString(), 10.5, Brand.B(c), true) }; ((TextBlock)n.Child).HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(n);
                StackPanel b = new StackPanel(); if (q.Note.Length > 0) b.Children.Add(Ui.Wrap(char.ToUpper(q.Note[0]) + q.Note.Substring(1), 12.5, last ? Brushes.White : Ui.Text)); b.Children.Add(At(s, q.File, q.Line, 11.5)); if (q.Code.Length > 0) { TextBlock k = Ui.Txt(q.Code.Trim(), 11.5, Ui.Muted, false); k.FontFamily = Ui.Mono; k.TextTrimming = TextTrimming.CharacterEllipsis; k.ToolTip = q.Code; b.Children.Add(k); } g.Children.Add(Ui.At(b, 0, 1));
                Border r = new Border { Child = g, Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent }; if (Real(s, q.File)) { TextBlock o = Ui.Txt("↗", 14, Brand.B(Brand.Accent), true); g.Children.Add(Ui.At(o, 0, 2)); r.Cursor = Cursors.Hand; r.ToolTip = Tip(s); r.MouseEnter += delegate { r.Background = Ui.Faint; }; r.MouseLeave += delegate { r.Background = Brushes.Transparent; }; r.MouseLeftButtonUp += delegate (object x, MouseButtonEventArgs e) { if (e.OriginalSource is Run && ((Run)e.OriginalSource).Parent is Hyperlink) return; Editors.OpenIn(s, q.File, q.Line, null); }; } p.Children.Add(r);
            }
            return new Border { Background = Brand.B(Colors.Black, 90), CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = p };
        }
    }

    /// <summary>Mihez kapcsolódik a projekt: szolgáltatások, adatbázisok, címek, környezeti változók, mind a helyével.</summary>
    class ConnectionsView : Grid
    {
        const int Max = 60; Session s; StackPanel body = new StackPanel(); bool dirty = true;
        public ConnectionsView(Session ss) { s = ss; Children.Add(Ui.Scroll(body)); s.Changed += delegate { dirty = true; if (IsVisible) Fill(); }; IsVisibleChanged += delegate { if (IsVisible) Fill(); }; Fill(); }
        static string Title(string k) { return k == "szolgáltatás" ? "Beépített szolgáltatások" : k == "adatbázis" ? "Adatbázisok" : k == "hívás vagy betöltés" ? "Ide küld kérést, vagy innen tölt be" : k == "környezeti változó" ? "Környezeti változók" : "Egyszerű hivatkozások"; }
        void Fill()
        {
            if (!dirty) return; dirty = false; body.Children.Clear(); if (s.Report == null) { body.Children.Add(Ui.Wrap("Még nincs adat. Indíts egy vizsgálatot.", 13, Ui.Muted)); return; } List<Connection> l = s.Report.Connections; if (l.Count == 0 && s.Report.Run == null) { body.Children.Add(Ui.Wrap("Ebben a projektben nem találtam külső kapcsolatot.", 13, Ui.Muted)); return; }
            TextBlock i = Ui.Wrap("Amihez a kód szerint kapcsolódik. Kattints a helyekre: az a sor nyílik meg. A titkok értéke nem látszik.", 12.5, Ui.Muted); i.Margin = new Thickness(2, 0, 0, 2); body.Children.Add(i);
            if (s.Report.Run != null && s.Report.Run.Remotes.Count > 0) { body.Children.Add(Ui.Head("Futás közben ide csatlakozott")); WrapPanel w = new WrapPanel(); foreach (string r in s.Report.Run.Remotes) w.Children.Add(Ui.Pill(r, Brand.Medium)); body.Children.Add(Ui.Box(w)); }
            string kind = null; StackPanel box = null; int n = 0; foreach (Connection c in l)
            {
                if (c.Kind != kind) { kind = c.Kind; n = 0; body.Children.Add(Ui.Head(Title(kind) + " (" + l.FindAll(delegate (Connection x) { return x.Kind == kind; }).Count + ")")); box = new StackPanel(); body.Children.Add(Ui.Box(box)); } if (++n > Max) { if (n == Max + 1) box.Children.Add(Ui.Txt("…a többi a report.json fájlban van.", 12, Ui.Muted, false)); continue; }
                Grid g = new Grid { Margin = new Thickness(0, 4, 0, 4) }; Ui.Cols(g, 270, -1); StackPanel a = new StackPanel { Margin = new Thickness(0, 0, 12, 0) }; TextBlock t = Ui.Wrap(c.Target, 13, Brushes.White); t.FontWeight = FontWeights.SemiBold; a.Children.Add(t); if (c.Note.Length > 0) a.Children.Add(Ui.Wrap(c.Note, 11.5, c.Note.StartsWith("titok") || c.Note.StartsWith("titkosítatlan") ? Brand.B(Brand.Medium) : Ui.Muted)); g.Children.Add(a);
                WrapPanel p = new WrapPanel(); foreach (TraceStep q in c.Places) { TextBlock k = Links.At(s, q.File, q.Line, 12); k.Margin = new Thickness(0, 0, 16, 2); if (q.Code.Length > 0) k.ToolTip = q.Code; p.Children.Add(k); } g.Children.Add(Ui.At(p, 0, 1)); box.Children.Add(g);
            }
        }
    }
}
