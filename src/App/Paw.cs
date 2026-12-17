using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PawTune.App
{
    // The paw motif, drawn with GDI+ so no image files ship with the app.
    internal static class Paw
    {
        public static void Draw(Graphics g, RectangleF r, Color c)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(c))
            {
                float w = r.Width, h = r.Height;
                // main pad: a soft rounded triangle
                g.FillEllipse(b, r.X + w * 0.22f, r.Y + h * 0.5f, w * 0.56f, h * 0.44f);
                g.FillEllipse(b, r.X + w * 0.32f, r.Y + h * 0.42f, w * 0.36f, h * 0.3f);
                // four toes
                g.FillEllipse(b, r.X + w * 0.02f, r.Y + h * 0.36f, w * 0.2f, h * 0.26f);
                g.FillEllipse(b, r.X + w * 0.2f, r.Y + h * 0.08f, w * 0.2f, h * 0.28f);
                g.FillEllipse(b, r.X + w * 0.6f, r.Y + h * 0.08f, w * 0.2f, h * 0.28f);
                g.FillEllipse(b, r.X + w * 0.78f, r.Y + h * 0.36f, w * 0.2f, h * 0.26f);
            }
            g.SmoothingMode = old;
        }

        public static Icon MakeIcon(int size)
        {
            try
            {
                using (Bitmap bmp = new Bitmap(size, size))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, size - 1, size - 1), size / 4))
                        using (SolidBrush bg = new SolidBrush(Theme.Accent))
                            g.FillPath(bg, p);
                        Draw(g, new RectangleF(size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f), Color.White);
                    }
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch (Exception) { return null; }
        }
    }
}
