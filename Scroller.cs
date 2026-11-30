using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Mini
{
    class Scroller
    {
        const int Gap = 10, Pause = 2500;
        const TextFormatFlags Tf = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        public readonly Rectangle Area;
        public bool Overflows, Hover;
        readonly Font font; Color color;
        int off, w, wait;
        Bitmap strip; string stripFor;

        public Scroller(Rectangle area, Font f, Color c) { Area = area; font = f; color = c; }
        void Reset() { off = 0; wait = Environment.TickCount + Pause; }
        public void Recolor(Color c) { color = c; stripFor = null; }

        public bool Step()
        {
            if (!Overflows || Hover || Environment.TickCount - wait < 0) return false;
            if (++off >= w + Gap) Reset();
            return true;
        }

        public bool SetHover(bool on) { if (on == Hover) return false; Hover = on; Reset(); return true; }

        public void Draw(Graphics g, string s, Color bg)
        {
            s = s ?? "";
            if (s != stripFor)
            {
                w = TextRenderer.MeasureText(g, s, font, Size.Empty, Tf).Width;
                Overflows = w > Area.Width;
                Reset();
                if (strip != null) { strip.Dispose(); strip = null; }
                if (Overflows)
                {
                    strip = new Bitmap(w * 2 + Gap + 4, Area.Height);
                    using (var sg = Graphics.FromImage(strip))
                    {
                        sg.Clear(bg);
                        for (int i = 0; i < 2; i++)
                            TextRenderer.DrawText(sg, s, font, new Rectangle(i * (w + Gap), 0, w + 4, Area.Height), color, bg, Tf);
                    }
                }
                stripFor = s;
            }
            if (!Overflows) { TextRenderer.DrawText(g, s, font, Area, color, Tf); return; }
            int o = Hover ? 0 : off;
            g.DrawImage(strip, Area, new Rectangle(o, 0, Area.Width, Area.Height), GraphicsUnit.Pixel);
            Fade(g, new Rectangle(Area.Right - 14, Area.Y, 14, Area.Height), bg, false);
            if (o > 0) Fade(g, new Rectangle(Area.X, Area.Y, 10, Area.Height), bg, true);
        }

        public void DrawStill(Graphics g, string s, int right)
        {
            TextRenderer.DrawText(g, s ?? "", font, new Rectangle(Area.X, Area.Y, right - Area.X, Area.Height), color, Tf | TextFormatFlags.EndEllipsis);
        }

        static void Fade(Graphics g, Rectangle r, Color bg, bool fromLeft)
        {
            Color solid = bg, clear = Color.FromArgb(0, bg);
            using (var b = new LinearGradientBrush(new Rectangle(r.X - 1, r.Y, r.Width + 2, r.Height), fromLeft ? solid : clear, fromLeft ? clear : solid, 0f))
                g.FillRectangle(b, r);
        }
    }
}
