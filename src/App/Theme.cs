using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PawTune.App
{
    // Colours, fonts and pixel scaling. Every pixel constant goes through S() so the layout follows Windows scaling.
    // Dark, deep-plum-ink palette (not black); every text/background pair here is checked by the contrast
    // self-test in AppMain.cs (ContrastSelfTest) against the WCAG AA floor of 4.5:1 for normal text.
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(20, 18, 28);
        public static readonly Color Rail = Color.FromArgb(16, 14, 23);
        public static readonly Color Card = Color.FromArgb(29, 26, 41);
        public static readonly Color Raised = Color.FromArgb(38, 34, 54);         // inputs, hover panels, inactive toggle track
        public static readonly Color Ink = Color.FromArgb(236, 232, 245);
        public static readonly Color Muted = Color.FromArgb(154, 147, 178);
        public static readonly Color Line = Color.FromArgb(50, 45, 70);
        public static readonly Color Accent = Color.FromArgb(172, 74, 184);        // pink-lilac, white text reads at 4.7:1
        public static readonly Color AccentText = Color.FromArgb(225, 160, 235);   // the accent hue, as text/ink on a dark surface
        public static readonly Color AccentHover = Color.FromArgb(150, 56, 166);
        public static readonly Color AccentDeep = Color.FromArgb(122, 48, 140);    // a button's own pressed fill, not used as text
        public static readonly Color AccentSoft = Color.FromArgb(46, 36, 64);
        public static readonly Color Danger = Color.FromArgb(240, 130, 150);
        public static readonly Color DangerSoft = Color.FromArgb(56, 24, 34);
        public static readonly Color MintBg = Color.FromArgb(22, 46, 38), MintFg = Color.FromArgb(120, 224, 178);
        public static readonly Color SkyBg = Color.FromArgb(20, 38, 58), SkyFg = Color.FromArgb(140, 196, 242);
        public static readonly Color AmberBg = Color.FromArgb(56, 42, 18), AmberFg = Color.FromArgb(240, 190, 110);
        public static readonly Color GreyBg = Color.FromArgb(44, 40, 56), GreyFg = Color.FromArgb(168, 162, 188);

        public static float Scale = 1f;
        public static Font Body, Small, Bold, Heading, Title, Mono;

        public static int S(int px) { return (int)Math.Round(px * Scale); }

        public static void Init()
        {
            try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Scale = Math.Max(1f, g.DpiX / 96f); }
            catch (Exception) { Scale = 1f; }
            string family = Pick("Segoe UI", SystemFonts.MessageBoxFont.FontFamily.Name);
            Body = new Font(family, 9.5f);
            Small = new Font(family, 8.5f);
            Bold = new Font(family, 9.5f, FontStyle.Bold);
            Heading = new Font(family, 12f, FontStyle.Bold);
            Title = new Font(family, 19f, FontStyle.Bold);
            Mono = new Font(Pick("Consolas", FontFamily.GenericMonospace.Name), 9f);
        }

        static string Pick(string wanted, string fallback)
        {
            foreach (FontFamily f in FontFamily.Families)
                if (string.Equals(f.Name, wanted, StringComparison.OrdinalIgnoreCase)) return f.Name;
            return fallback;
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // WCAG 2.x contrast ratio between two colours, 1:1 (none) to 21:1 (black on white).
        public static double Contrast(Color a, Color b)
        {
            double la = RelLuminance(a), lb = RelLuminance(b);
            double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        static double RelLuminance(Color c)
        {
            return 0.2126 * LinearChannel(c.R) + 0.7152 * LinearChannel(c.G) + 0.0722 * LinearChannel(c.B);
        }

        static double LinearChannel(byte v)
        {
            double c = v / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }
}
