// Az Összegzés fül: a Summary által írt .md megjelenítve, kattintható fájlhivatkozásokkal.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Mantis.Core;

namespace Mantis.App
{
    class SummaryView : Grid
    {
        Session s; FlowDocumentScrollViewer view; TextBlock empty; WrapPanel bar = new WrapPanel(); bool dirty = true;
        public SummaryView(Session ss)
        {
            s = ss; Ui.Rows(this, 0, -1); bar.Children.Add(Ui.Btn("📄 Az .md megnyitása", 1, delegate { if (s.SavedTo.Length > 0) Editors.OpenPath(s, Path.Combine(s.SavedTo, "osszegzes.md")); })); bar.Children.Add(Ui.Btn("💾 Mentés másként…", 0, SaveAs)); bar.Children.Add(Ui.Btn("📋 Az egész másolása", 0, delegate { Clipboard.SetText(Text(true)); })); bar.Margin = new Thickness(0, 0, 0, 6); Children.Add(bar);
            view = new FlowDocumentScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsToolBarVisible = false, Background = Brushes.Transparent, FocusVisualStyle = null, SelectionBrush = Brand.B(Brand.Accent) }; Children.Add(Ui.At(view, 1, 0)); empty = Ui.Wrap("Még nincs összegzés. Indíts egy vizsgálatot.", 13, Ui.Muted); empty.Margin = new Thickness(6); Children.Add(Ui.At(empty, 1, 0));
            s.Changed += delegate { dirty = true; if (IsVisible) Fill(); }; s.Noted += delegate { dirty = true; if (IsVisible) Fill(); }; IsVisibleChanged += delegate { if (IsVisible) Fill(); }; Fill();
        }
        string Text(bool relative) { return Summary.Write(s.Report, relative, Engine.DefaultRulesDir); }
        void Fill() { if (!dirty) return; dirty = false; bool has = s.Report != null; bar.Visibility = view.Visibility = has ? Visibility.Visible : Visibility.Collapsed; empty.Visibility = has ? Visibility.Collapsed : Visibility.Visible; if (has) view.Document = Markdown.Render(Text(true), Go); }
        void Go(string u)
        {
            if (u.StartsWith("https://")) { Ui.Open(u); return; } Match m = Regex.Match(u, @"^(.*?)(?:#L(\d+))?$"); int n; int.TryParse(m.Groups[2].Value, out n); Editors.OpenIn(s, Uri.UnescapeDataString(m.Groups[1].Value), n, null);
        }
        void SaveAs()
        {
            Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog { Title = "Összegzés mentése", FileName = "MANTIS-OSSZEGZES.md", Filter = "Markdown (*.md)|*.md", InitialDirectory = s.Report.Root }; if (d.ShowDialog() != true) return;
            bool inRoot = Path.GetDirectoryName(d.FileName).TrimEnd('\\').Equals(s.Report.Root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); File.WriteAllText(d.FileName, Text(inRoot), new UTF8Encoding(false));
        }
    }

    /// <summary>Kis Markdown-megjelenítő ahhoz a részhalmazhoz, amelyet a Summary ír: címsor, lista, táblázat, kód, idézet, félkövér, hivatkozás.</summary>
    static class Markdown
    {
        public static FlowDocument Render(string md, Action<string> open)
        {
            FlowDocument d = new FlowDocument { FontFamily = new FontFamily("Inter, Segoe UI"), FontSize = 13, Foreground = Ui.Text, PagePadding = new Thickness(4, 0, 14, 20), TextAlignment = TextAlignment.Left, IsOptimalParagraphEnabled = false }; string[] l = md.Split('\n');
            for (int i = 0; i < l.Length; i++)
            {
                string x = l[i]; if (x.Trim().Length == 0) continue; Match h = Regex.Match(x, "^(#{1,4}) (.*)$"), f = Regex.Match(x, "^(`{3,})(\\w*)$");
                if (h.Success) { int k = h.Groups[1].Length; Paragraph p = new Paragraph { FontSize = k == 1 ? 23 : k == 2 ? 17.5 : 14.5, FontWeight = FontWeights.SemiBold, Foreground = k == 2 ? Brand.B(Brand.Soft) : Brushes.White, Margin = new Thickness(0, k == 1 ? 0 : k == 2 ? 24 : 18, 0, 6), KeepWithNext = true }; Inline(p.Inlines, h.Groups[2].Value, open); d.Blocks.Add(p); }
                else if (f.Success) { StringBuilder c = new StringBuilder(); for (i++; i < l.Length && l[i] != f.Groups[1].Value; i++) c.Append(c.Length > 0 ? "\n" : "").Append(l[i]); d.Blocks.Add(CodeBlock(c.ToString())); }
                else if (x.StartsWith("|")) { List<string> t = new List<string>(); for (; i < l.Length && l[i].StartsWith("|"); i++) t.Add(l[i]); i--; d.Blocks.Add(TableOf(t, open)); }
                else if (x.StartsWith("- ")) { List n = new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new Thickness(0, 4, 0, 4), Padding = new Thickness(18, 0, 0, 0), Foreground = Ui.Text }; for (; i < l.Length && l[i].StartsWith("- "); i++) { Paragraph p = new Paragraph { Margin = new Thickness(0, 2, 0, 2) }; Inline(p.Inlines, l[i].Substring(2), open); n.ListItems.Add(new ListItem(p)); } i--; d.Blocks.Add(n); }
                else { bool q = x.StartsWith("> "); Paragraph p = new Paragraph { Margin = new Thickness(0, 5, 0, 5) }; if (q) { p.BorderBrush = Brand.B(Brand.Accent); p.BorderThickness = new Thickness(3, 0, 0, 0); p.Padding = new Thickness(10, 2, 0, 2); p.Foreground = Ui.Muted; } Inline(p.Inlines, q ? x.Substring(2) : x, open); d.Blocks.Add(p); }
            }
            return d;
        }
        static Block CodeBlock(string c)
        {
            Grid g = new Grid(); Ui.Cols(g, -1, 0); TextBlock t = Ui.Wrap(c, 12.5, Ui.Text); t.FontFamily = Ui.Mono; t.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(t); Button b = Ui.Btn("📋", 0, delegate { Clipboard.SetText(c.Replace("\n", "\r\n")); }); b.ToolTip = "Másolás"; b.Margin = new Thickness(10, 0, 0, 0); b.Padding = new Thickness(7, 2, 7, 3); b.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(Ui.At(b, 0, 1));
            return new BlockUIContainer(new Border { Background = Brand.B(Colors.Black, 130), BorderBrush = Ui.CardLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(11, 7, 7, 7), Child = g }) { Margin = new Thickness(0, 4, 0, 6) };
        }
        static List<string> Cells(string row) { List<string> c = new List<string>(); StringBuilder b = new StringBuilder(); for (int i = 1; i < row.Length; i++) { if (row[i] == '\\' && i + 1 < row.Length) { b.Append(row[i]).Append(row[++i]); continue; } if (row[i] == '|') { c.Add(b.ToString().Trim()); b.Clear(); } else b.Append(row[i]); } return c; }
        static Block TableOf(List<string> rows, Action<string> open)
        {
            Table t = new Table { CellSpacing = 0, Margin = new Thickness(0, 6, 0, 8), BorderBrush = Ui.CardLine, BorderThickness = new Thickness(1, 1, 0, 0) }; TableRowGroup g = new TableRowGroup(); t.RowGroups.Add(g); List<int> w = new List<int>();
            for (int r = 0; r < rows.Count; r++)
            {
                if (r == 1) continue; List<string> c = Cells(rows[r]); TableRow tr = new TableRow { Background = r == 0 ? Brand.B(Brand.Accent, 26) : Brushes.Transparent }; g.Rows.Add(tr);
                for (int k = 0; k < c.Count; k++) { if (w.Count <= k) w.Add(5); w[k] = Math.Max(w[k], Math.Min(44, c[k].Length + 3)); Paragraph p = new Paragraph { FontSize = 12.5, FontWeight = r == 0 ? FontWeights.SemiBold : FontWeights.Normal }; Severity? sv = SevOf(c[k]); if (sv.HasValue) { p.Foreground = Brand.B(Ui.Of(sv.Value)); p.FontWeight = FontWeights.SemiBold; } Inline(p.Inlines, c[k], open); tr.Cells.Add(new TableCell(p) { Padding = new Thickness(8, 4, 8, 4), BorderBrush = Ui.CardLine, BorderThickness = new Thickness(0, 0, 1, 1) }); }
            }
            foreach (int x in w) t.Columns.Add(new TableColumn { Width = new GridLength(x, GridUnitType.Star) }); return t;
        }
        static Severity? SevOf(string s) { foreach (Severity v in Enum.GetValues(typeof(Severity))) if (Names.Of(v) == s) return v; return null; }
        static void Inline(InlineCollection o, string s, Action<string> open)
        {
            StringBuilder b = new StringBuilder(); bool bold = false; Action flush = delegate { if (b.Length > 0) { Run r = new Run(b.ToString()); if (bold) { r.FontWeight = FontWeights.SemiBold; r.Foreground = Brushes.White; } o.Add(r); } b.Clear(); };
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; if (c == '\\' && i + 1 < s.Length && char.IsPunctuation(s[i + 1]) | "`<>|".IndexOf(s[i + 1]) >= 0) { b.Append(s[++i]); continue; }
                if (c == '*' && i + 1 < s.Length && s[i + 1] == '*') { flush(); bold = !bold; i++; continue; }
                if (c == '`') { int n = 1; while (i + n < s.Length && s[i + n] == '`') n++; string t = new string('`', n); int e = s.IndexOf(t, i + n, StringComparison.Ordinal); if (e > 0) { flush(); o.Add(new Run(s.Substring(i + n, e - i - n).Trim()) { FontFamily = Ui.Mono, FontSize = 12, Background = Brand.B(Colors.White, 20) }); i = e + n - 1; continue; } }
                if (c == '[') { Match m = Regex.Match(s.Substring(i), @"^\[((?:\\.|[^\]\\])*)\]\(([^)]*)\)"); if (m.Success) { flush(); string u = m.Groups[2].Value; Hyperlink h = new Hyperlink(new Run(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1"))) { Foreground = Brand.B(Brand.Accent), TextDecorations = null, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = u.StartsWith("https://") ? u : "Megnyitás a szerkesztőben" }; h.MouseEnter += delegate { h.TextDecorations = TextDecorations.Underline; }; h.MouseLeave += delegate { h.TextDecorations = null; }; h.Click += delegate { try { open(u); } catch (Exception ex) { MessageBox.Show(ex.Message, "MANTIS"); } }; o.Add(h); i += m.Length - 1; continue; } }
                b.Append(c);
            }
            flush();
        }
    }
}
