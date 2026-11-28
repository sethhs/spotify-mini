using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Mini
{
    class ColorPicker : Form
    {
        public readonly int Role;
        readonly Mini m;
        float h, s, v;
        int drag;
        bool typing;
        readonly Rectangle rSv = new Rectangle(12, 12, 200, 130), rHue = new Rectangle(12, 154, 200, 12),
                           rSwatch = new Rectangle(12, 178, 28, 28), rHex = new Rectangle(48, 178, 96, 28), rDone = new Rectangle(152, 178, 60, 28);
        readonly TextBox hex = new TextBox();
        bool doneHot;

        public ColorPicker(Mini mini, int role, Point at, Form owner)
        {
            m = mini; Role = role;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(224, 218);
            ToHsv(Pal[role], out h, out s, out v);
            hex.BorderStyle = BorderStyle.None;
            hex.Font = UiFont(13f, FontStyle.Regular);
            hex.MaxLength = 7;
            hex.SetBounds(rHex.X + 10, rHex.Y + 6, rHex.Width - 20, 18);
            hex.TextChanged += delegate
            {
                if (typing) return;
                var t = hex.Text.TrimStart('#');
                int rgb;
                if (t.Length == 6 && int.TryParse(t, System.Globalization.NumberStyles.HexNumber, null, out rgb))
                {
                    ToHsv(Rgb(rgb), out h, out s, out v);
                    Apply(false);
                }
            };
            Controls.Add(hex);
            Recolor();
            SyncHex();
            var wa = Screen.FromPoint(at).WorkingArea;
            int y = at.Y + Height > wa.Bottom ? at.Y - Height - 36 : at.Y;
            Location = new Point(Math.Max(wa.Left, Math.Min(at.X, wa.Right - Width)), Math.Max(wa.Top, y));
        }

        Color Current { get { return FromHsv(h, s, v); } }

        void Recolor()
        {
            BackColor = MenuBg;
            hex.BackColor = MenuHot;
            hex.ForeColor = MenuText;
        }

        void SyncHex()
        {
            typing = true;
            hex.Text = "#" + (Current.ToArgb() & 0xFFFFFF).ToString("X6");
            typing = false;
        }

        void Apply(bool syncText)
        {
            m.SetColor(Role, Current);
            Recolor();
            if (syncText) SyncHex();
            Invalidate();
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2, border = Edge;
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
            DwmSetWindowAttribute(Handle, 34, ref border, 4);
        }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); BeginInvoke((Action)delegate { if (!IsDisposed) Close(); }); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Close(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var path = Rounded(rSv, 6))
            {
                using (var b = new SolidBrush(FromHsv(h, 1, 1))) g.FillPath(b, path);
                using (var b = new LinearGradientBrush(new Rectangle(rSv.X - 1, rSv.Y, rSv.Width + 2, rSv.Height), Color.White, Color.FromArgb(0, 255, 255, 255), 0f)) g.FillPath(b, path);
                using (var b = new LinearGradientBrush(new Rectangle(rSv.X, rSv.Y - 1, rSv.Width, rSv.Height + 2), Color.FromArgb(0, 0, 0, 0), Color.Black, 90f)) g.FillPath(b, path);
            }
            Ring(g, rSv.X + s * rSv.Width, rSv.Y + (1 - v) * rSv.Height, Current);
            using (var path = Rounded(rHue, rHue.Height / 2f))
            using (var b = new LinearGradientBrush(rHue, Color.Red, Color.Red, 0f))
            {
                var cb = new ColorBlend(7);
                for (int i = 0; i < 7; i++) { cb.Colors[i] = FromHsv(i * 60f, 1, 1); cb.Positions[i] = i / 6f; }
                b.InterpolationColors = cb;
                g.FillPath(b, path);
            }
            Ring(g, rHue.X + h / 360f * rHue.Width, rHue.Y + rHue.Height / 2f, FromHsv(h, 1, 1));
            using (var b = new SolidBrush(Current)) g.FillEllipse(b, rSwatch);
            using (var p = new Pen(Color.FromArgb(70, IsLight(MenuBg) ? Color.Black : Color.White))) g.DrawEllipse(p, rSwatch);
            using (var b = new SolidBrush(MenuHot)) using (var path = Rounded(rHex, 6)) g.FillPath(b, path);
            using (var b = new SolidBrush(doneHot ? GreenHot : Green)) using (var path = Rounded(rDone, rDone.Height / 2f)) g.FillPath(b, path);
            TextRenderer.DrawText(g, "Done", Settings.RowFont, rDone, Knob,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        static void Ring(Graphics g, float x, float y, Color fill)
        {
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, x - 7, y - 7, 14, 14);
            using (var p = new Pen(Color.White, 2.5f)) g.DrawEllipse(p, x - 7, y - 7, 14, 14);
            using (var p = new Pen(Color.FromArgb(90, 0, 0, 0), 1f)) g.DrawEllipse(p, x - 8.5f, y - 8.5f, 17, 17);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (rDone.Contains(e.Location)) { Close(); return; }
            var sv = Rectangle.Inflate(rSv, 6, 6); var hu = Rectangle.Inflate(rHue, 6, 6);
            drag = sv.Contains(e.Location) ? 1 : hu.Contains(e.Location) ? 2 : 0;
            if (drag != 0) { Capture = true; Track(e.Location); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag != 0) { Track(e.Location); return; }
            bool d = rDone.Contains(e.Location);
            if (d != doneHot) { doneHot = d; Invalidate(rDone); }
            Cursor = d || Rectangle.Inflate(rSv, 6, 6).Contains(e.Location) || Rectangle.Inflate(rHue, 6, 6).Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseUp(MouseEventArgs e) { drag = 0; Capture = false; }

        void Track(Point p)
        {
            if (drag == 1)
            {
                s = Math.Max(0, Math.Min(1, (p.X - rSv.X) / (float)rSv.Width));
                v = 1 - Math.Max(0, Math.Min(1, (p.Y - rSv.Y) / (float)rSv.Height));
            }
            else h = Math.Max(0, Math.Min(359.9f, (p.X - rHue.X) / (float)rHue.Width * 360));
            Apply(true);
        }

        static void ToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max;
            s = max == 0 ? 0 : d / max;
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d + 6) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
        }

        static Color FromHsv(float h, float s, float v)
        {
            float c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), mm = v - c;
            float r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return Color.FromArgb((int)Math.Round((r + mm) * 255), (int)Math.Round((g + mm) * 255), (int)Math.Round((b + mm) * 255));
        }
    }
}
