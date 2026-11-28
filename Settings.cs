using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Mini
{
    class Settings : Form
    {
        const int SW = W, Head = 46, Row = 44, SecH = 30;
        static readonly string[] Labels = { "Always on top", "Hide when Spotify is in front", "Open with Spotify",
                                            "Scroll long titles", "Scroll long artist names", "Look up all artists online" };
        static readonly string[] Hints = { "Stay above other windows", "Show only when Spotify isn't focused", "Pops up whenever Spotify starts",
                                           "When off, long titles end in \u2026", "When off, long names end in \u2026", "Ask Deezer for featured artists" };
        static readonly string[] Sections = { "Window", null, null, "Now playing", null, null };
        static readonly Font fRow = UiFont(12.67f, FontStyle.Bold);
        public static Font RowFont { get { return fRow; } }
        static readonly Font fHint = UiFont(11.33f, FontStyle.Regular);
        static readonly Font fSection = UiFont(13.33f, FontStyle.Bold);
        readonly Rectangle[] rows = new Rectangle[Labels.Length];
        readonly int[] sectionY = new int[Labels.Length];
        readonly Mini m;
        readonly Rectangle rX = new Rectangle(SW - 38, 10, 28, 28);
        Rectangle rUninstall, rSaveNormal, rSaveFull;
        readonly Rectangle[] rPosRows = new Rectangle[2];
        readonly Rectangle[] rTheme = new Rectangle[4];
        readonly Rectangle[] rColor = new Rectangle[RoleNames.Length];
        readonly Rectangle rBack = new Rectangle(8, 10, 28, 28);
        Rectangle rReset, rKeysRow, rKeysToggle;
        readonly Rectangle[] rKeyBox = new Rectangle[KeyActions.Length], rKeyDel = new Rectangle[KeyActions.Length];
        int posY, themeY, mainH, colorsH, hot = -2, saved, page, recording = -1;
        bool confirm;
        string keyStatus;
        ColorPicker picker;
        readonly Timer savedTimer = new Timer { Interval = 1200 };

        public Settings(Mini owner)
        {
            m = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = owner.BackColor;
            int y = Head + 4;
            themeY = y;
            int segW = (SW - 36) / 4;
            for (int i = 0; i < 4; i++) rTheme[i] = new Rectangle(18 + i * segW, y + SecH + 2, i == 3 ? SW - 36 - 3 * segW : segW, 32);
            y += SecH + 44;
            for (int i = 0; i < Labels.Length; i++)
            {
                if (i == 3) { rKeysRow = new Rectangle(8, y, SW - 16, Row); y += Row; }
                if (Sections[i] != null) { sectionY[i] = y; y += SecH; }
                rows[i] = new Rectangle(8, y, SW - 16, Row);
                y += Row;
            }
            posY = y;
            y += SecH;
            rPosRows[0] = new Rectangle(8, y, SW - 16, Row);
            rPosRows[1] = new Rectangle(8, y + Row, SW - 16, Row);
            rSaveNormal = new Rectangle(SW - 8 - 82, y + 8, 70, 28);
            rSaveFull = new Rectangle(rSaveNormal.X, y + Row + 8, 70, 28);
            rUninstall = new Rectangle(18, y + 2 * Row + 24, SW - 36, 34);
            savedTimer.Tick += delegate { savedTimer.Stop(); saved = 0; Invalidate(); };
            mainH = rUninstall.Bottom + 16;
            int colW = (SW - 16) / 2, half = (RoleNames.Length + 1) / 2;
            for (int i = 0; i < RoleNames.Length; i++)
                rColor[i] = new Rectangle(8 + (i / half) * colW, Head + 4 + (i % half) * 36, colW, 36);
            rReset = new Rectangle(18, Head + 4 + half * 36 + 14, SW - 36, 34);
            colorsH = rReset.Bottom + 16;
            rKeysToggle = new Rectangle(8, Head + 4, SW - 16, Row);
            for (int i = 0; i < KeyActions.Length; i++)
            {
                int ky = rKeysToggle.Bottom + 10 + i * 40;
                rKeyBox[i] = new Rectangle(SW - 18 - 128, ky + 5, 128, 30);
                rKeyDel[i] = new Rectangle(rKeyBox[i].X - 32, ky + 8, 24, 24);
            }
            ClientSize = new Size(SW, mainH);
            StartPosition = FormStartPosition.Manual;
            Place();
        }

        public void Place()
        {
            var b = m.Bounds; var wa = Screen.FromControl(m).WorkingArea;
            int y = b.Top - Height - 8;
            if (y < wa.Top) y = b.Bottom + 8;
            if (y + Height > wa.Bottom) y = Math.Max(wa.Top, wa.Bottom - Height);
            Location = new Point(Math.Max(wa.Left, Math.Min(b.Right, wa.Right) - Width), y);
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { if (page != 0) ShowPage(0); else Close(); } }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); StopRecording(); }

        int KeysH { get { return m.keybinds ? rKeyBox[KeyActions.Length - 1].Bottom + 40 : rKeysToggle.Bottom + 16; } }

        void ShowPage(int p)
        {
            if (picker != null && !picker.IsDisposed) picker.Close();
            StopRecording();
            page = p; hot = -2; confirm = false; keyStatus = null;
            ClientSize = new Size(SW, p == 1 ? colorsH : p == 2 ? KeysH : mainH);
            Place();
            Invalidate();
        }

        void StopRecording()
        {
            if (recording < 0) return;
            recording = -1;
            m.RegisterBinds();
            Invalidate();
        }

        static string KeyText(Keys k)
        {
            var parts = new List<string>();
            if ((k & Keys.Control) != 0) parts.Add("Ctrl");
            if ((k & Keys.Alt) != 0) parts.Add("Alt");
            if ((k & Keys.Shift) != 0) parts.Add("Shift");
            var code = k & Keys.KeyCode;
            string name = code >= Keys.D0 && code <= Keys.D9 ? ((int)(code - Keys.D0)).ToString()
                : code >= Keys.NumPad0 && code <= Keys.NumPad9 ? "Num " + (int)(code - Keys.NumPad0)
                : code == Keys.MediaPlayPause ? "Play/Pause" : code == Keys.MediaNextTrack ? "Next" : code == Keys.MediaPreviousTrack ? "Previous"
                : code == Keys.Oemcomma ? "," : code == Keys.OemPeriod ? "." : code == Keys.OemMinus ? "-" : code == Keys.Oemplus ? "="
                : code == Keys.OemOpenBrackets ? "[" : code == Keys.OemCloseBrackets ? "]" : code == Keys.OemQuestion ? "/"
                : code == Keys.OemSemicolon ? ";" : code == Keys.OemQuotes ? "'" : code == Keys.OemPipe ? "\\" : code == Keys.Oemtilde ? "`"
                : code == Keys.Next ? "PageDown" : code == Keys.Prior ? "PageUp" : code.ToString();
            parts.Add(name);
            return string.Join(" + ", parts);
        }

        static bool StandsAlone(Keys code)
        {
            return (code >= Keys.F1 && code <= Keys.F24) || (code >= Keys.BrowserBack && code <= Keys.LaunchApplication2) || code == Keys.Pause || code == Keys.Scroll;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (recording < 0) return base.ProcessCmdKey(ref msg, keyData);
            var code = keyData & Keys.KeyCode;
            if (code == Keys.ShiftKey || code == Keys.ControlKey || code == Keys.Menu || code == Keys.LWin || code == Keys.RWin) return true;
            if (keyData == Keys.Escape) { keyStatus = null; StopRecording(); return true; }
            if ((keyData & Keys.Modifiers) == 0 && !StandsAlone(code)) { keyStatus = "Add Ctrl, Alt or Shift to that key"; Invalidate(); return true; }
            for (int j = 0; j < m.binds.Length; j++)
                if (j != recording && m.binds[j] == keyData) { keyStatus = KeyText(keyData) + " is already used by " + KeyActions[j]; Invalidate(); return true; }
            int i = recording;
            recording = -1;
            keyStatus = m.SetBind(i, keyData) ? null : KeyText(keyData) + " is taken by another app";
            m.RegisterBinds();
            Invalidate();
            return true;
        }

        void PaintKeys(Graphics g)
        {
            TextRenderer.DrawText(g, "Keybinds", m.fTitle, new Rectangle(40, 10, 200, 28), Fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            BackArrow(g);
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            ToggleRow(g, rKeysToggle, "Enable keybinds", "Work in any app, even when hidden", m.keybinds, hot == -20);
            if (!m.keybinds) return;
            for (int i = 0; i < KeyActions.Length; i++)
            {
                var box = rKeyBox[i];
                bool set = m.binds[i] != Keys.None, rec = recording == i;
                TextRenderer.DrawText(g, KeyActions[i], fRow, new Rectangle(18, box.Y, rKeyDel[i].X - 22, box.Height), RowText, tf);
                using (var path = Rounded(new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1, box.Height - 1), 6))
                {
                    using (var b = new SolidBrush(hot == -30 - i || rec ? Mix(Hover, Fg, 0.06f) : Hover)) g.FillPath(b, path);
                    if (rec) using (var p = new Pen(Green, 1.5f)) g.DrawPath(p, path);
                }
                TextRenderer.DrawText(g, rec ? "Press keys…" : set ? KeyText(m.binds[i]) : "Not set", rec || set ? fRow : fHint, box,
                    rec ? Green : set ? RowText : Hint, tf | TextFormatFlags.HorizontalCenter);
                if (set && !rec)
                {
                    var d = rKeyDel[i];
                    float cx = d.X + d.Width / 2f, cy = d.Y + d.Height / 2f;
                    if (hot == -40 - i) HoverCircle(g, cx, cy);
                    using (var p = new Pen(hot == -40 - i ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 3.5f, cy - 3.5f, cx + 3.5f, cy + 3.5f);
                        g.DrawLine(p, cx + 3.5f, cy - 3.5f, cx - 3.5f, cy + 3.5f);
                    }
                }
            }
            string note = keyStatus ?? (recording >= 0 ? "Press Esc to cancel" : "Click a box to set a key. Each one is optional.");
            TextRenderer.DrawText(g, note, fHint, new Rectangle(18, rKeyBox[KeyActions.Length - 1].Bottom + 10, SW - 36, 18),
                keyStatus != null ? Color.FromArgb(241, 94, 108) : Hint, tf);
        }

        void BackArrow(Graphics g)
        {
            float bx = rBack.X + rBack.Width / 2f, by = rBack.Y + rBack.Height / 2f;
            if (hot == -10) HoverCircle(g, bx, by);
            using (var p = new Pen(hot == -10 ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(bx + 2.5f, by - 5), new PointF(bx - 2.5f, by), new PointF(bx + 2.5f, by + 5) });
        }

        void ToggleRow(Graphics g, Rectangle r, string label, string hint, bool on, bool isHot)
        {
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (isHot) using (var hb = new SolidBrush(Hover)) using (var path = Rounded(r, 6)) g.FillPath(hb, path);
            TextRenderer.DrawText(g, label, fRow, new Rectangle(r.X + 10, r.Y + 5, r.Width - 70, 18), RowText, tf);
            TextRenderer.DrawText(g, hint, fHint, new Rectangle(r.X + 10, r.Y + 23, r.Width - 70, 16), Hint, tf);
            var track = new RectangleF(r.Right - 48, r.Y + (r.Height - 20) / 2f, 36, 20);
            var tc = on ? (isHot ? GreenHot : Green) : (isHot ? OffHot : Off);
            using (var tb = new SolidBrush(tc)) using (var path = Rounded(track, 10)) g.FillPath(tb, path);
            using (var kb = new SolidBrush(Knob)) g.FillEllipse(kb, on ? track.Right - 17 : track.X + 3, track.Y + 3, 14, 14);
        }

        void PaintColors(Graphics g)
        {
            TextRenderer.DrawText(g, "Colors", m.fTitle, new Rectangle(40, 10, 200, 28), Fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            BackArrow(g);
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            for (int i = 0; i < RoleNames.Length; i++)
            {
                var r = rColor[i];
                bool sel = hot == i || (picker != null && !picker.IsDisposed && picker.Role == i);
                if (sel) using (var hb = new SolidBrush(Hover)) using (var path = Rounded(new RectangleF(r.X, r.Y + 2, r.Width - 4, r.Height - 4), 6)) g.FillPath(hb, path);
                var sw = new RectangleF(r.X + 9, r.Y + 8, 20, 20);
                using (var b = new SolidBrush(Pal[i])) g.FillEllipse(b, sw);
                using (var p = new Pen(Color.FromArgb(70, IsLight(Bg) ? Color.Black : Color.White))) g.DrawEllipse(p, sw);
                TextRenderer.DrawText(g, RoleNames[i], fRow, new Rectangle(r.X + 37, r.Y, r.Width - 41, r.Height), RowText, tf);
            }
            Pill(g, rReset, "Reset to default colors", hot == -11, Color.Empty);
        }

        HookProc mouseProc;
        IntPtr mouseHook;
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            mouseProc = OnAnyClick;
            mouseHook = SetWindowsHookEx(14, mouseProc, GetModuleHandle(null), 0);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            savedTimer.Dispose();
            StopRecording();
            if (picker != null && !picker.IsDisposed) picker.Close();
            if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
            base.OnFormClosed(e);
        }
        IntPtr OnAnyClick(int code, IntPtr w, IntPtr l)
        {
            int msg = (int)w;
            if (code >= 0 && (msg == 0x201 || msg == 0x204 || msg == 0x207) && IsHandleCreated && !IsDisposed)
                BeginInvoke((Action)delegate
                {
                    var pt = Cursor.Position;
                    if (!IsDisposed && !Bounds.Contains(pt) && !(m.Visible && m.Bounds.Contains(pt))
                        && !(picker != null && !picker.IsDisposed && picker.Bounds.Contains(pt))) Close();
                });
            return CallNextHookEx(mouseHook, code, w, l);
        }

        bool Get(int i)
        {
            switch (i)
            {
                case 0: return m.onTop;
                case 1: return m.hideWithSpotify;
                case 2: return m.openWithSpotify;
                case 3: return m.scrollTitle;
                case 4: return m.scrollArtist;
                default: return m.lookupArtists;
            }
        }
        void Set(int i, bool v)
        {
            switch (i)
            {
                case 0: m.SetOnTop(v); break;
                case 1: m.SetHideWithSpotify(v); break;
                case 2: m.openWithSpotify = v; Put("OpenWithSpotify", v); break;
                case 3: m.scrollTitle = v; Put("ScrollTitle", v); break;
                case 4: m.scrollArtist = v; Put("ScrollArtist", v); break;
                default: m.lookupArtists = v; Put("LookupArtists", v); m.Tick(); break;
            }
            m.Invalidate();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float cx = rX.X + rX.Width / 2f, cy = rX.Y + rX.Height / 2f;
            if (hot == -1) HoverCircle(g, cx, cy);
            using (var p = new Pen(hot == -1 ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                DrawX(g, p, cx, cy);
            if (page == 1) { PaintColors(g); return; }
            if (page == 2) { PaintKeys(g); return; }
            TextRenderer.DrawText(g, "Settings", m.fTitle, new Rectangle(18, 10, 200, 28), Fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            Heading(g, "Theme", themeY, tf);
            var all = RectangleF.Union(rTheme[0], rTheme[3]);
            using (var tb = new SolidBrush(Hover)) using (var path = Rounded(all, all.Height / 2)) g.FillPath(tb, path);
            for (int i = 0; i < 4; i++)
            {
                var r = rTheme[i];
                bool sel = theme == i;
                if (sel)
                {
                    var rf = new RectangleF(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
                    using (var sb = new SolidBrush(hot == -6 - i ? GreenHot : Green)) using (var path = Rounded(rf, rf.Height / 2)) g.FillPath(sb, path);
                }
                TextRenderer.DrawText(g, ThemeNames[i], fRow, r, sel ? Knob : hot == -6 - i ? Fg : RowText,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            for (int i = 0; i < Labels.Length; i++)
            {
                if (Sections[i] != null) Heading(g, Sections[i], sectionY[i], tf);
                ToggleRow(g, rows[i], Labels[i], Hints[i], Get(i), hot == i);
            }
            NavRow(g, tf);
            Heading(g, "Position", posY, tf);
            for (int i = 0; i < 2; i++)
            {
                var r = rPosRows[i];
                bool full = i == 1;
                string at = m.SavedPos(full);
                TextRenderer.DrawText(g, full ? "Fullscreen" : "Desktop", fRow, new Rectangle(r.X + 10, r.Y + 5, r.Width - 100, 18), RowText, tf);
                TextRenderer.DrawText(g, at == null ? (full ? "Used in fullscreen apps" : "Used with the taskbar showing") : "Saved at " + at,
                    fHint, new Rectangle(r.X + 10, r.Y + 23, r.Width - 100, 16), Hint, tf);
                int id = full ? -5 : -4;
                Pill(g, full ? rSaveFull : rSaveNormal, saved == id ? "Saved" : "Save", hot == id, saved == id ? Green : Color.Empty);
            }
            Pill(g, rUninstall, confirm ? "Click again to uninstall" : "Uninstall Spotify Mini", hot == -3, confirm ? Color.FromArgb(241, 94, 108) : Color.Empty);
        }

        void NavRow(Graphics g, TextFormatFlags tf)
        {
            var r = rKeysRow;
            bool isHot = hot == -12;
            if (isHot) using (var hb = new SolidBrush(Hover)) using (var path = Rounded(r, 6)) g.FillPath(hb, path);
            int count = 0;
            foreach (var k in m.binds) if (k != Keys.None) count++;
            TextRenderer.DrawText(g, "Keybinds", fRow, new Rectangle(r.X + 10, r.Y + 5, r.Width - 70, 18), RowText, tf);
            TextRenderer.DrawText(g, m.keybinds ? "On, " + count + " of " + KeyActions.Length + " set" : "Off",
                fHint, new Rectangle(r.X + 10, r.Y + 23, r.Width - 70, 16), Hint, tf);
            float cx = r.Right - 22, cy = r.Y + r.Height / 2f;
            using (var p = new Pen(isHot ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(cx - 2.5f, cy - 5), new PointF(cx + 2.5f, cy), new PointF(cx - 2.5f, cy + 5) });
        }

        void Heading(Graphics g, string text, int y, TextFormatFlags tf)
        {
            var hr = new Rectangle(18, y + 8, 200, 18);
            TextRenderer.DrawText(g, text, fSection, hr, Fg, tf);
            int tw = TextRenderer.MeasureText(g, text, fSection, hr.Size, tf).Width;
            using (var lp = new Pen(Rule)) g.DrawLine(lp, 18 + tw + 10, hr.Y + 9, SW - 18, hr.Y + 9);
        }

        static void Pill(Graphics g, Rectangle r, string text, bool hot, Color accent)
        {
            bool plain = accent.IsEmpty;
            var sm = g.SmoothingMode; var po = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
            var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            using (var path = Rounded(rf, rf.Height / 2f))
            {
                if (hot) using (var hb = new SolidBrush(Hover)) g.FillPath(hb, path);
                using (var bp = new Pen(plain ? Off : accent, 1.2f)) g.DrawPath(bp, path);
            }
            g.SmoothingMode = sm; g.PixelOffsetMode = po;
            TextRenderer.DrawText(g, text, fRow, r, plain ? RowText : accent, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = rX.Contains(e.Location) ? -1 : -2;
            if (page != 0 && rBack.Contains(e.Location)) h = -10;
            if (page == 1)
            {
                if (rReset.Contains(e.Location)) h = -11;
                for (int i = 0; i < rColor.Length; i++) if (rColor[i].Contains(e.Location)) h = i;
            }
            else if (page == 2)
            {
                if (rKeysToggle.Contains(e.Location)) h = -20;
                if (m.keybinds)
                    for (int i = 0; i < KeyActions.Length; i++)
                    {
                        if (rKeyBox[i].Contains(e.Location)) h = -30 - i;
                        if (m.binds[i] != Keys.None && rKeyDel[i].Contains(e.Location)) h = -40 - i;
                    }
            }
            else
            {
                if (rKeysRow.Contains(e.Location)) h = -12;
                if (rUninstall.Contains(e.Location)) h = -3;
                if (rSaveNormal.Contains(e.Location)) h = -4;
                if (rSaveFull.Contains(e.Location)) h = -5;
                for (int i = 0; i < Labels.Length; i++) if (rows[i].Contains(e.Location)) h = i;
                for (int i = 0; i < 4; i++) if (rTheme[i].Contains(e.Location)) h = -6 - i;
            }
            if (h != -3) confirm = false;
            if (h != hot) { hot = h; Cursor = h == -2 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -2; confirm = false; Cursor = Cursors.Default; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (rX.Contains(e.Location)) { Close(); return; }
            if (page != 0 && rBack.Contains(e.Location)) { ShowPage(0); return; }
            if (page == 2)
            {
                if (rKeysToggle.Contains(e.Location))
                {
                    StopRecording();
                    m.SetKeybinds(!m.keybinds);
                    keyStatus = null;
                    ClientSize = new Size(SW, KeysH);
                    Place();
                    Invalidate();
                    return;
                }
                if (!m.keybinds) return;
                for (int i = 0; i < KeyActions.Length; i++)
                {
                    if (m.binds[i] != Keys.None && rKeyDel[i].Contains(e.Location) && recording != i)
                    {
                        m.SetBind(i, Keys.None);
                        keyStatus = null;
                        Invalidate();
                        return;
                    }
                    if (rKeyBox[i].Contains(e.Location))
                    {
                        if (recording == i) { StopRecording(); return; }
                        StopRecording();
                        recording = i;
                        keyStatus = null;
                        m.UnregisterBinds();
                        Activate();
                        Invalidate();
                        return;
                    }
                }
                StopRecording();
                return;
            }
            if (page == 1)
            {
                if (rReset.Contains(e.Location)) { Pal = Preset(0); SaveCustom(); m.ApplyTheme(3); return; }
                for (int i = 0; i < rColor.Length; i++)
                    if (rColor[i].Contains(e.Location))
                    {
                        if (picker != null && !picker.IsDisposed) picker.Close();
                        picker = new ColorPicker(m, i, PointToScreen(new Point(rColor[i].X, rColor[i].Bottom)), this);
                        picker.FormClosed += delegate { if (!IsDisposed) Invalidate(); };
                        picker.Show(this);
                        Invalidate();
                        return;
                    }
                return;
            }
            for (int i = 0; i < 3; i++) if (rTheme[i].Contains(e.Location)) { m.ApplyTheme(i); return; }
            if (rTheme[3].Contains(e.Location))
            {
                if (theme != 3)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini"))
                        if (k.GetValue("Colors") == null) SaveCustom();
                    m.ApplyTheme(3);
                }
                ShowPage(1);
                return;
            }
            if (rKeysRow.Contains(e.Location)) { ShowPage(2); return; }
            if (rSaveNormal.Contains(e.Location) || rSaveFull.Contains(e.Location))
            {
                bool full = rSaveFull.Contains(e.Location);
                m.SavePos(full);
                saved = full ? -5 : -4;
                savedTimer.Stop(); savedTimer.Start();
                Invalidate();
                return;
            }
            if (rUninstall.Contains(e.Location))
            {
                if (confirm) m.Uninstall();
                else { confirm = true; Invalidate(); }
                return;
            }
            for (int i = 0; i < Labels.Length; i++) if (rows[i].Contains(e.Location)) { Set(i, !Get(i)); return; }
        }
    }
}
