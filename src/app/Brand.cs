// A márka színei egy helyen: LUMEN-forma, zöld-fekete paletta. Az áthozott LUMEN-fájlok is innen veszik a kiemelőszínt.
using System.Windows;
using System.Windows.Media;

public static class Brand
{
    public static readonly Color Accent = Color.FromRgb(0x35, 0xE0, 0x6F);      // fő zöld: gombok, aktív jelzések
    public static readonly Color Soft = Color.FromRgb(0x7C, 0xF5, 0xA5);        // világos zöld: szöveg sötét zöld alapon
    public static readonly Color Deep = Color.FromRgb(0x12, 0x7A, 0x3A);        // mély zöld: fehér felirat alá
    public static readonly Color OnAccent = Color.FromRgb(0x04, 0x14, 0x0A);    // közel fekete: felirat a fő zöldön
    public static readonly Color Window = Color.FromRgb(0x0B, 0x0E, 0x0C);      // ablakháttér
    public static readonly Color HeadTop = Color.FromRgb(0x1C, 0x23, 0x1F), HeadBottom = Color.FromRgb(0x12, 0x17, 0x14);
    public static readonly Color Line = Color.FromRgb(0x2C, 0x3A, 0x32);

    public static readonly Color Critical = Color.FromRgb(0xFF, 0x45, 0x3A), High = Color.FromRgb(0xFF, 0x9F, 0x0A), Medium = Color.FromRgb(0xFF, 0xD6, 0x0A), Low = Color.FromRgb(0x8F, 0xC7, 0xA6), Info = Color.FromRgb(0x8A, 0x96, 0x8F);

    public static readonly Brush OnAccentBrush = B(OnAccent);

    public static Color A(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }
    public static SolidColorBrush B(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static SolidColorBrush B(Color c, byte a) { return B(A(c, a)); }
    public static LinearGradientBrush Grad(Color a, Color b, double angle) { LinearGradientBrush g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
}
