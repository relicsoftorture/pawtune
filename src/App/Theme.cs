using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PawTune.App
{
    // Colours, fonts and pixel scaling. Every pixel constant goes through S() so the layout follows Windows scaling.
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(247, 244, 253);          // soft lavender-white
        public static readonly Color Rail = Color.FromArgb(252, 250, 255);
        public static readonly Color Card = Color.White;
        public static readonly Color Ink = Color.FromArgb(44, 38, 64);
        public static readonly Color Muted = Color.FromArgb(112, 104, 138);
        public static readonly Color Line = Color.FromArgb(233, 228, 245);
        public static readonly Color Accent = Color.FromArgb(172, 74, 184);        // pink-lilac, white text reads at 4.7:1
        public static readonly Color AccentHover = Color.FromArgb(150, 56, 166);
        public static readonly Color AccentDeep = Color.FromArgb(122, 48, 140);
        public static readonly Color AccentSoft = Color.FromArgb(245, 230, 249);
        public static readonly Color Danger = Color.FromArgb(196, 52, 84);
        public static readonly Color DangerSoft = Color.FromArgb(253, 232, 238);
        public static readonly Color MintBg = Color.FromArgb(214, 245, 230), MintFg = Color.FromArgb(18, 104, 72);
        public static readonly Color SkyBg = Color.FromArgb(219, 236, 252), SkyFg = Color.FromArgb(24, 80, 138);
        public static readonly Color AmberBg = Color.FromArgb(255, 238, 204), AmberFg = Color.FromArgb(132, 78, 4);
        public static readonly Color GreyBg = Color.FromArgb(233, 231, 240), GreyFg = Color.FromArgb(88, 84, 108);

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
    }
}
