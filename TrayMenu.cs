using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Mini
{
    class TrayMenu : ToolStripRenderer
    {

        const int MenuW = 232, MaxW = 400, ItemW = MenuW - 2, In = 8, ArtW = 40, TextX = In + ArtW + 10;
        static readonly Color Danger = Color.FromArgb(241, 94, 108);
        static readonly Font fHead = UiFont(13.33f, FontStyle.Bold), fSub = UiFont(11.33f, FontStyle.Regular);
        readonly Mini m;
        TrayMenu(Mini mini) { m = mini; }

        public static void Build(ContextMenuStrip menu, Mini m)
        {
            menu.Renderer = new TrayMenu(m);
            menu.ShowImageMargin = false;
            menu.Padding = new Padding(0, 6, 0, 6);
            menu.Font = UiFont(13.33f, FontStyle.Regular);
            var head = new ToolStripMenuItem { Tag = "head", AutoSize = false, Size = new Size(ItemW, 54), Enabled = false };
            var toggle = Item("", "window", delegate { m.ToggleVisible(); });
            menu.Items.Add(head);
            menu.Items.Add(Separator());
            menu.Items.Add(toggle);
            menu.Items.Add(Item("Settings", "gear", delegate { m.ToggleSettings(); }));
            menu.Items.Add(Separator());
            menu.Items.Add(Item("Quit", "power", delegate { m.Close(); }));
            menu.AutoSize = false;
            menu.Size = new Size(MenuW, 12 + 54 + 9 + 36 * 3 + 9);
            menu.Opening += delegate
            {
                toggle.Text = m.Visible ? "Hide player" : "Show player";
                const TextFormatFlags nf = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int text = Math.Max(TextRenderer.MeasureText(m.title, fHead, Size.Empty, nf).Width,
                                    TextRenderer.MeasureText(ArtistLine(m), fSub, Size.Empty, nf).Width);
                int w = Math.Max(MenuW, Math.Min(MaxW, TextX + text + In + 2 + 2));
                foreach (ToolStripItem it in menu.Items) it.Width = w - 2;
                menu.Width = w;
            };
            menu.Opened += delegate
            {
                int round = 2, border = Edge;
                DwmSetWindowAttribute(menu.Handle, 33, ref round, 4);
                DwmSetWindowAttribute(menu.Handle, 34, ref border, 4);
            };
        }

        static ToolStripSeparator Separator() { return new ToolStripSeparator { AutoSize = false, Size = new Size(ItemW, 9) }; }

        static ToolStripMenuItem Item(string text, string icon, Action click)
        {
            var it = new ToolStripMenuItem(text) { Tag = icon, AutoSize = false, Size = new Size(ItemW, 36) };
            it.Click += delegate { click(); };
            return it;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(MenuBg); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var c = (string)e.Item.Tag == "power" ? Mix(MenuBg, Danger, 0.22f) : MenuHot;
            using (var b = new SolidBrush(c)) using (var p = Rounded(new RectangleF(In - 4, 0, e.Item.Width - 2 * (In - 4), e.Item.Height), 6)) e.Graphics.FillPath(b, p);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var p = new Pen(MenuHot)) e.Graphics.DrawLine(p, In, e.Item.Height / 2, e.Item.Width - In, e.Item.Height / 2);
        }

        static string ArtistLine(Mini m) { return m.artist.Length > 0 ? m.artist : "Spotify Mini"; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var tag = (string)e.Item.Tag;
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (tag == "head") { Head(g, e.Item); return; }
            bool quit = tag == "power";
            var fg = quit && e.Item.Selected ? Danger : e.Item.Selected ? MenuText : Mix(MenuText, MenuBg, 0.25f);
            float cx = In + ArtW / 2f, cy = e.Item.Height / 2f;
            using (var p = new Pen(fg, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (tag == "gear")
                {
                    var s = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.DrawPolygon(p, Gear);
                    g.DrawEllipse(p, -2.2f, -2.2f, 4.4f, 4.4f);
                    g.Restore(s);
                }
                else if (tag == "power")
                {
                    g.DrawArc(p, cx - 6, cy - 5.5f, 12, 12, -60, 300);
                    g.DrawLine(p, cx, cy - 7, cx, cy - 1);
                }
                else
                {
                    using (var path = Rounded(new RectangleF(cx - 7, cy - 5.5f, 14, 11), 2)) g.DrawPath(p, path);
                    g.DrawLine(p, cx - 7, cy - 2, cx + 7, cy - 2);
                }
            }
            TextRenderer.DrawText(g, e.Text, e.TextFont, new Rectangle(TextX, 0, e.Item.Width - TextX - In, e.Item.Height), fg, tf);
        }

        void Head(Graphics g, ToolStripItem item)
        {
            var art = new RectangleF(In, 7, ArtW, ArtW);
            using (var path = Rounded(art, 5))
            {
                if (m.art != null)
                    using (var tb = new TextureBrush(m.art))
                    {
                        tb.ScaleTransform(art.Width / ArtSize, art.Height / ArtSize);
                        tb.TranslateTransform(art.X * ArtSize / art.Width, art.Y * ArtSize / art.Height);
                        g.FillPath(tb, path);
                    }
                else using (var b = new SolidBrush(MenuHot)) g.FillPath(b, path);
            }
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int x = TextX, w = item.Width - x - In;
            TextRenderer.DrawText(g, m.title, fHead, new Rectangle(x, 8, w, 20), MenuText, tf);
            TextRenderer.DrawText(g, ArtistLine(m), fSub, new Rectangle(x, 28, w, 18), Mix(MenuText, MenuBg, 0.4f), tf);
        }
    }
}
