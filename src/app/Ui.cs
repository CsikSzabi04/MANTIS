// Közös építőelemek a MANTIS füleihez, a LUMEN formavilágával.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GlassTerm;

namespace Mantis.App
{
    static class Ui
    {
        public static readonly Brush Muted = Brand.B(Color.FromRgb(0x93, 0xA5, 0x9A)), Text = Brand.B(Color.FromRgb(0xE4, 0xEF, 0xE8)), Card = Brand.B(Colors.White, 12), CardLine = Brand.B(Colors.White, 26), Faint = Brand.B(Colors.White, 12); public static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");
        public static TextBlock Txt(string s, double size, Brush fg, bool bold) { return new TextBlock { Text = s, FontSize = size, Foreground = fg, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center }; }
        public static TextBlock Wrap(string s, double size, Brush fg) { return new TextBlock { Text = s, FontSize = size, Foreground = fg, TextWrapping = TextWrapping.Wrap }; }
        public static TextBlock Head(string s) { return new TextBlock { Text = s.ToUpper(), FontSize = 11, Foreground = Muted, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 12, 0, 6) }; }
        /// <summary>Gomb. kind: 0 semleges, 1 fő (zöld), 2 veszélyes (piros).</summary>
        public static Button Btn(string text, int kind, Action click)
        {
            Button b = new Button { Content = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Padding = new Thickness(11, 5, 11, 6), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Background = kind == 1 ? Brand.B(Brand.Accent) : kind == 2 ? Brand.B(Brand.Critical, 56) : Brand.B(Colors.White, 28), Foreground = kind == 1 ? Brand.OnAccentBrush : kind == 2 ? Brand.B(Color.FromRgb(255, 140, 130)) : Brushes.White, Template = Tpl(), FocusVisualStyle = null };
            b.GotKeyboardFocus += delegate { b.BorderBrush = Brand.B(Brand.Soft); }; b.LostKeyboardFocus += delegate { b.BorderBrush = Brushes.Transparent; }; b.MouseEnter += delegate { b.Opacity = 0.82; }; b.MouseLeave += delegate { b.Opacity = b.IsEnabled ? 1 : 0.4; }; b.IsEnabledChanged += delegate { b.Opacity = b.IsEnabled ? 1 : 0.4; }; if (click != null) b.Click += delegate { try { click(); } catch (Exception ex) { MessageBox.Show(ex.Message, "MANTIS"); } }; return b;
        }
        public static ControlTemplate Tpl() { return Tpl(9); }
        public static ControlTemplate Tpl(double r)
        {
            ControlTemplate t = new ControlTemplate(typeof(Button)); FrameworkElementFactory b = new FrameworkElementFactory(typeof(Border)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(r)); foreach (DependencyProperty[] p in new DependencyProperty[][] { new DependencyProperty[] { Border.BackgroundProperty, Control.BackgroundProperty }, new DependencyProperty[] { Border.PaddingProperty, Control.PaddingProperty }, new DependencyProperty[] { Border.BorderBrushProperty, Control.BorderBrushProperty }, new DependencyProperty[] { Border.BorderThicknessProperty, Control.BorderThicknessProperty } }) b.SetValue(p[0], new TemplateBindingExtension(p[1]));
            FrameworkElementFactory c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); b.AppendChild(c); t.VisualTree = b; return t;
        }
        public static Border Box(UIElement c) { return new Border { Background = Card, BorderBrush = CardLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 10), Child = c }; }
        public static Border Pill(string s, Color c) { return new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 0, 5, 5), Background = Brand.B(c, 44), Child = Txt(s, 11, Brand.B(c), true), VerticalAlignment = VerticalAlignment.Center }; }
        public static TextBox Field(string s) { TextBox t = new TextBox { Text = s, Background = Brand.B(Colors.Black, 110), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = CardLine, BorderThickness = new Thickness(1), Padding = new Thickness(8, 6, 8, 6), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = Brand.B(Brand.Accent) }; GlassMenu.ForTextBox(t); return t; }
        public static Grid Hint(TextBox t, string hint) { Grid g = new Grid(); TextBlock h = Txt(hint, 13, Brand.B(Colors.White, 110), false); h.Margin = new Thickness(11, 0, 0, 0); h.IsHitTestVisible = false; g.Children.Add(t); g.Children.Add(h); Action u = delegate { h.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; }; t.TextChanged += delegate { u(); }; u(); return g; }
        public static CheckBox Check(string s, bool on, string tip) { return new CheckBox { Content = s, IsChecked = on, ToolTip = tip, Foreground = Text, FontSize = 12.5, Margin = new Thickness(0, 0, 18, 4), VerticalContentAlignment = VerticalAlignment.Center }; }
        public static ScrollViewer Scroll(UIElement c) { return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = c, Focusable = false }; }
        /// <summary>Lista a rendszer kék kijelölése nélkül; csak a látható sorok épülnek fel.</summary>
        public static ListBox List()
        {
            ListBox l = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Text, HorizontalContentAlignment = HorizontalAlignment.Stretch }; ScrollViewer.SetHorizontalScrollBarVisibility(l, ScrollBarVisibility.Disabled); VirtualizingStackPanel.SetIsVirtualizing(l, true); VirtualizingStackPanel.SetVirtualizationMode(l, VirtualizationMode.Recycling); ScrollViewer.SetCanContentScroll(l, true);
            ControlTemplate t = new ControlTemplate(typeof(ListBoxItem)); FrameworkElementFactory b = new FrameworkElementFactory(typeof(Border), "B"); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); b.SetValue(Border.BackgroundProperty, Brushes.Transparent); b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); t.VisualTree = b; Trigger h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Faint, "B")); Trigger s = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; s.Setters.Add(new Setter(Border.BackgroundProperty, Brand.B(Brand.Accent, 44), "B")); t.Triggers.Add(h); t.Triggers.Add(s);
            Style st = new Style(typeof(ListBoxItem)); st.Setters.Add(new Setter(Control.TemplateProperty, t)); st.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null)); l.ItemContainerStyle = st; return l;
        }
        public static Color Of(Mantis.Core.Severity s) { return s == Core.Severity.Critical ? Brand.Critical : s == Core.Severity.High ? Brand.High : s == Core.Severity.Medium ? Brand.Medium : s == Core.Severity.Low ? Brand.Low : Brand.Info; }
        public static void Rows(Grid g, params double[] h) { foreach (double x in h) g.RowDefinitions.Add(new RowDefinition { Height = x == 0 ? GridLength.Auto : new GridLength(x < 0 ? -x : x, x < 0 ? GridUnitType.Star : GridUnitType.Pixel) }); }
        public static void Cols(Grid g, params double[] w) { foreach (double x in w) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x == 0 ? GridLength.Auto : new GridLength(x < 0 ? -x : x, x < 0 ? GridUnitType.Star : GridUnitType.Pixel) }); }
        public static T At<T>(T e, int row, int col) where T : UIElement { Grid.SetRow(e, row); Grid.SetColumn(e, col); return e; }
        public static void Open(string p) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(ex.Message, "MANTIS"); } }
    }
}
