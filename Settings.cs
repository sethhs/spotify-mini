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
        Rectangle rUninstall;
        readonly Rectangle[] rPosBtn = new Rectangle[6];
        static readonly string[] PosBtn = { "Load", "Save", "Reset" };
        readonly Rectangle[] rPosRows = new Rectangle[2];
        readonly Rectangle[] rTheme = new Rectangle[4];
        readonly Rectangle[] rColor = new Rectangle[RoleNames.Length];
        readonly Rectangle rBack = new Rectangle(8, 10, 28, 28);
        Rectangle rReset, rKeysRow, rSpotRow, rKeysToggle, rSecMinus, rSecPlus;
        readonly Rectangle[] rKeyBox = new Rectangle[KeyActions.Length], rKeyDel = new Rectangle[KeyActions.Length];
        int posY, themeY, mainH, colorsH, hot = -2, saved, page, recording = -1;
        bool confirm, spotConfirm, connecting, copied, spotErr;
        string spotStatus;
        readonly TextBox idBox = new TextBox { BorderStyle = BorderStyle.None, Visible = false };
        readonly Rectangle rOpen, rCopy, rIdBox, rConnect;
        readonly Rectangle rCard;
        readonly int spotH;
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
            int y = Head + 3;
            themeY = y;
            int segW = (SW - 36) / 4;
            for (int i = 0; i < 4; i++) rTheme[i] = new Rectangle(18 + i * segW, y + SecH + 2, i == 3 ? SW - 36 - 3 * segW : segW, 32);
            y += SecH + 44;
            for (int i = 0; i < Labels.Length; i++)
            {
                if (i == 3) { rKeysRow = new Rectangle(8, y, SW - 16, Row); y += Row; rSpotRow = new Rectangle(8, y, SW - 16, Row); y += Row; }
                if (Sections[i] != null) { sectionY[i] = y; y += SecH; }
                rows[i] = new Rectangle(8, y, SW - 16, Row);
                y += Row;
            }
            posY = y;
            y += SecH;
            rPosRows[0] = new Rectangle(8, y, SW - 16, Row);
            rPosRows[1] = new Rectangle(8, y + Row, SW - 16, Row);
            for (int i = 0; i < 6; i++)
                rPosBtn[i] = new Rectangle(SW - 20 - 162 + (i % 3 == 0 ? 0 : 6 + (i % 3) * 50), y + (i / 3) * Row + 7, i % 3 == 1 ? 50 : 56, 30);
            rUninstall = new Rectangle(18, y + 2 * Row + 24, SW - 36, 34);
            savedTimer.Tick += delegate { savedTimer.Stop(); saved = 0; copied = false; Invalidate(); };
            mainH = rUninstall.Bottom + 16;
            int colW = (SW - 16) / 2, half = (RoleNames.Length + 1) / 2;
            for (int i = 0; i < RoleNames.Length; i++)
                rColor[i] = new Rectangle(8 + (i / half) * colW, Head + 4 + (i % half) * 36, colW, 36);
            rReset = new Rectangle(18, Head + 4 + half * 36 + 14, SW - 36, 34);
            colorsH = rReset.Bottom + 16;
            rKeysToggle = new Rectangle(8, Head + 1, SW - 16, Row);
            for (int i = 0; i < KeyActions.Length; i++)
            {
                int ky = rKeysToggle.Bottom + 15 + i * 40;
                rKeyBox[i] = new Rectangle(SW - 20 - 150, ky + 5, 150, 30);
                rKeyDel[i] = new Rectangle(rKeyBox[i].Right - 27, ky + 8, 24, 24);
            }
            var last = rKeyBox[KeyActions.Length - 1];
            rSecMinus = new Rectangle(last.X, last.Bottom + 10, 30, 30);
            rSecPlus = new Rectangle(last.Right - 30, rSecMinus.Y, 30, 30);
            rCard = new Rectangle(18, Head + 2, SW - 36, 3 * StepH);
            rOpen = new Rectangle(rCard.Right - 9 - 58, rCard.Y + StepH / 2 - 14, 58, 28);
            rCopy = new Rectangle(rOpen.X, rOpen.Y + StepH, 58, 28);
            rIdBox = new Rectangle(18, rCard.Bottom + 44, SW - 36, 36);
            rConnect = new Rectangle(18, rIdBox.Bottom + 14, SW - 36, 36);
            spotH = rConnect.Bottom + 18;
            idBox.Font = UiFont(12.67f, FontStyle.Regular);
            idBox.SetBounds(rIdBox.X + 12, rIdBox.Y + (rIdBox.Height - idBox.PreferredHeight) / 2 + 1, rIdBox.Width - 24, idBox.PreferredHeight);
            idBox.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connect(); } };
            idBox.GotFocus += delegate { Invalidate(rIdBox); };
            idBox.LostFocus += delegate { Invalidate(rIdBox); };
            Controls.Add(idBox);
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

        int KeysH { get { return m.keybinds ? rSecMinus.Bottom + 56 : rKeysToggle.Bottom + 16; } }

        void ShowPage(int p)
        {
            if (picker != null && !picker.IsDisposed) picker.Close();
            StopRecording();
            page = p; hot = -2; confirm = false; keyStatus = null;
            ClientSize = new Size(SW, p == 1 ? colorsH : p == 2 ? KeysH : p == 3 ? spotH : mainH);
            Place();
            idBox.Visible = p == 3;
            if (p == 3)
            {
                spotStatus = null;
                idBox.BackColor = Hover; idBox.ForeColor = Fg;
                if (idBox.Text == "") idBox.Text = SpotifyApi.ClientId ?? "";
                var cue = System.Runtime.InteropServices.Marshal.StringToHGlobalUni("Paste your Client ID");
                SendMessage(idBox.Handle, 0x1501, (IntPtr)1, cue);
                System.Runtime.InteropServices.Marshal.FreeHGlobal(cue);
                Activate(); idBox.Focus();
            }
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
                : code == Keys.Next ? "PageDown" : code == Keys.Prior ? "PageUp"
                : code == Keys.MButton ? "Mouse 3" : code == Keys.XButton1 ? "Mouse 4" : code == Keys.XButton2 ? "Mouse 5" : code.ToString();
            parts.Add(name);
            return string.Join(" + ", parts);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (recording < 0) return base.ProcessCmdKey(ref msg, keyData);
            var code = keyData & Keys.KeyCode;
            if (code == Keys.ShiftKey || code == Keys.ControlKey || code == Keys.Menu || code == Keys.LWin || code == Keys.RWin) return true;
            if (keyData == Keys.Escape) { keyStatus = null; StopRecording(); return true; }
            Assign(keyData);
            return true;
        }

        void Assign(Keys keyData)
        {
            for (int j = 0; j < m.binds.Length; j++)
                if (j != recording && m.binds[j] == keyData) m.SetBind(j, Keys.None);
            int i = recording;
            recording = -1;
            keyStatus = m.SetBind(i, keyData) ? null : KeyText(keyData) + " is taken by another app";
            m.RegisterBinds();
            Invalidate();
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
                bool showDel = set && !rec, delHot = hot == -40 - i;
                TextRenderer.DrawText(g, KeyActions[i], fRow, new Rectangle(18, box.Y - 2, box.X - 26, box.Height), RowText, tf);
                using (var path = Rounded(new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1, box.Height - 1), 6))
                {
                    using (var b = new SolidBrush(hot == -30 - i || delHot || rec ? Mix(Hover, Fg, 0.06f) : Hover)) g.FillPath(b, path);
                    if (rec) using (var p = new Pen(Green, 1.5f)) g.DrawPath(p, path);
                }
                TextRenderer.DrawText(g, rec ? "Press any key…" : set ? KeyText(m.binds[i]) : "Not set", rec || set ? fRow : fHint,
                    new Rectangle(box.X + 10, box.Y, box.Width - (showDel ? 38 : 20), box.Height), rec ? Green : set ? RowText : Hint, tf);
                if (showDel)
                {
                    var d = rKeyDel[i];
                    float cx = d.X + d.Width / 2f, cy = d.Y + d.Height / 2f;
                    if (delHot) using (var b = new SolidBrush(Mix(Hover, Fg, 0.16f))) g.FillEllipse(b, cx - 9, cy - 9, 18, 18);
                    using (var p = new Pen(delHot ? Fg : Gray, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 3, cy - 3, cx + 3, cy + 3);
                        g.DrawLine(p, cx + 3, cy - 3, cx - 3, cy + 3);
                    }
                }
            }
            TextRenderer.DrawText(g, "Hide for", fRow, new Rectangle(18, rSecMinus.Y - 2, rSecMinus.X - 26, rSecMinus.Height), RowText, tf);
            var all = Rectangle.Union(rSecMinus, rSecPlus);
            using (var b = new SolidBrush(Hover)) using (var path = Rounded(new RectangleF(all.X + 0.5f, all.Y + 0.5f, all.Width - 1, all.Height - 1), 6)) g.FillPath(b, path);
            TextRenderer.DrawText(g, m.tempHideSecs + (m.tempHideSecs == 1 ? " second" : " seconds"), fRow, all, RowText, tf | TextFormatFlags.HorizontalCenter);
            for (int s = 0; s < 2; s++)
            {
                var r = s == 0 ? rSecMinus : rSecPlus;
                bool isHot = hot == -50 - s, can = s == 0 ? m.tempHideSecs > 1 : m.tempHideSecs < 60;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                if (isHot && can) using (var b = new SolidBrush(Mix(Hover, Fg, 0.16f))) g.FillEllipse(b, cx - 11, cy - 11, 22, 22);
                using (var p = new Pen(!can ? Mix(Gray, Hover, 0.6f) : isHot ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(p, cx - 4.5f, cy, cx + 4.5f, cy);
                    if (s == 1) g.DrawLine(p, cx, cy - 4.5f, cx, cy + 4.5f);
                }
            }
            string note = keyStatus ?? (recording >= 0 ? "Press Esc to cancel" : "Click a box, then press a key or mouse button.");
            TextRenderer.DrawText(g, note, fHint, new Rectangle(18, rSecMinus.Bottom + 18, SW - 36, 18),
                keyStatus != null ? Color.FromArgb(241, 94, 108) : Hint, tf);
        }

        const int StepH = 54;
        static readonly string[] StepTitle = { "Create an app", "Add the redirect URI", "Tick Web API and save" };
        static readonly string[] StepHint = { "On Spotify's dashboard", SpotifyApi.Redirect, "In your new app's settings" };
        static readonly Font fBadge = UiFont(11f, FontStyle.Bold);

        void PaintSpotify(Graphics g)
        {
            const TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, "Volume control", m.fTitle, new Rectangle(40, 10, 200, 28), Fg, tf);
            BackArrow(g);
            if (spotStatus != null)
                TextRenderer.DrawText(g, spotStatus, fHint, new Rectangle(18, rConnect.Bottom + 10, SW - 36, 18),
                    spotErr ? Color.FromArgb(241, 94, 108) : Hint, tf | TextFormatFlags.HorizontalCenter);

            for (int i = 0; i < 3; i++)
            {
                int y = rCard.Y + i * StepH, cy = y + StepH / 2;
                if (i > 0) using (var lp = new Pen(Rule)) g.DrawLine(lp, rCard.X + 41, y, rCard.Right - 9, y);
                using (var b = new SolidBrush(Green)) g.FillEllipse(b, rCard.X + 9, cy - 10, 20, 20);
                Digit(g, (i + 1).ToString(), rCard.X + 19, cy);
                int textW = (i < 2 ? rOpen.X - 10 : rCard.Right - 9) - (rCard.X + 41);
                TextRenderer.DrawText(g, StepTitle[i], fRow, new Rectangle(rCard.X + 41, cy - 18, textW, 18), RowText, tf);
                TextRenderer.DrawText(g, StepHint[i], i == 1 ? m.fTime : fHint, new Rectangle(rCard.X + 41, cy + 1, textW, 16), Hint, tf);
            }
            SmallButton(g, rOpen, "Open", hot == -70, false);
            SmallButton(g, rCopy, copied ? "Copied" : "Copy", hot == -71, copied);

            TextRenderer.DrawText(g, "Client ID", fRow, new Rectangle(18, rIdBox.Y - 26, 200, 18), RowText, tf);
            TextRenderer.DrawText(g, "Shown on your app's page", fHint, new Rectangle(SW - 218, rIdBox.Y - 26, 200, 18), Hint, tf | TextFormatFlags.Right);
            var rf = new RectangleF(rIdBox.X + 0.5f, rIdBox.Y + 0.5f, rIdBox.Width - 1, rIdBox.Height - 1);
            using (var path = Rounded(rf, 8))
            {
                using (var b = new SolidBrush(Hover)) g.FillPath(b, path);
                if (idBox.Focused) using (var p = new Pen(Green, 1.5f)) g.DrawPath(p, path);
            }

            var cr = new RectangleF(rConnect.X, rConnect.Y, rConnect.Width, rConnect.Height);
            using (var path = Rounded(cr, cr.Height / 2))
            using (var b = new SolidBrush(connecting ? Mix(Green, Hover, 0.5f) : hot == -72 ? GreenHot : Green)) g.FillPath(b, path);
            TextRenderer.DrawText(g, connecting ? "Waiting for login \u2013 click to retry" : "Connect", fRow, rConnect, Knob, tf | TextFormatFlags.HorizontalCenter);
        }

        static void Digit(Graphics g, string d, float cx, float cy)
        {
            using (var path = new GraphicsPath())
            {
                path.AddString(d, fBadge.FontFamily, (int)FontStyle.Bold, fBadge.Size, PointF.Empty, StringFormat.GenericTypographic);
                var b = path.GetBounds();
                using (var m = new Matrix()) { m.Translate(cx - b.X - b.Width / 2, cy - b.Y - b.Height / 2); path.Transform(m); }
                using (var br = new SolidBrush(Knob)) g.FillPath(br, path);
            }
        }

        void SetStatus(string text, bool err)
        {
            spotStatus = text; spotErr = err;
            if (page == 3) { ClientSize = new Size(SW, spotH + (text != null ? 24 : 0)); Place(); }
            Invalidate();
        }

        static void SmallButton(Graphics g, Rectangle r, string text, bool hot, bool done)
        {
            using (var b = new SolidBrush(Mix(Hover, Fg, hot ? 0.16f : 0.08f))) using (var path = Rounded(r, r.Height / 2)) g.FillPath(b, path);
            TextRenderer.DrawText(g, text, fRow, r, done ? Green : hot ? Fg : RowText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        async void Connect()
        {
            var cid = idBox.Text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(cid, "^[0-9a-fA-F]{32}$"))
            {
                SetStatus("That doesn't look like a Client ID", true); return;
            }
            connecting = true; SetStatus("Approve the login in your browser", false);
            try { await SpotifyApi.Login(cid); connecting = false; if (!IsDisposed) ShowPage(0); }
            catch (SpotifyApi.Cancelled) { }
            catch (Exception x) { connecting = false; if (!IsDisposed) SetStatus(SpotifyApi.Explain(x), true); }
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
        Keys swallowUp;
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
            if (code >= 0 && msg >= 0x207 && msg <= 0x20C && msg != 0x209 && msg != 0x20A && IsHandleCreated && !IsDisposed)
            {
                int x = (System.Runtime.InteropServices.Marshal.ReadInt32(l, 8) >> 16) & 0xFFFF;
                var btn = msg <= 0x208 ? Keys.MButton : x == 1 ? Keys.XButton1 : x == 2 ? Keys.XButton2 : Keys.None;
                bool down = msg == 0x207 || msg == 0x20B;
                if (btn != Keys.None && !down && swallowUp == btn) { swallowUp = Keys.None; return (IntPtr)1; }
                if (btn != Keys.None && down && recording >= 0)
                {
                    var k = btn | HeldMods();
                    swallowUp = btn;
                    BeginInvoke((Action)delegate { if (recording >= 0) Assign(k); });
                    return (IntPtr)1;
                }
            }
            if (code >= 0 && (msg == 0x201 || msg == 0x204) && recording < 0 && IsHandleCreated && !IsDisposed)
                BeginInvoke((Action)delegate
                {
                    var pt = Cursor.Position;
                    if (!IsDisposed && Visible && !SnipToolAt(pt) && !Bounds.Contains(pt) && !(m.Visible && m.Bounds.Contains(pt))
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
                case 2: m.openWithSpotify = v; Put("OpenWithSpotify", v); SyncStartup(v); break;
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
            if (page == 3) { PaintSpotify(g); return; }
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
            SpotRow(g, tf);
            Heading(g, "Position", posY, tf);
            for (int i = 0; i < 2; i++)
            {
                var r = rPosRows[i];
                bool full = i == 1;
                string at = m.SavedPos(full);
                int lw = rPosBtn[i * 3].X - r.X - 18;
                TextRenderer.DrawText(g, full ? "Fullscreen" : "Desktop", fRow, new Rectangle(r.X + 10, r.Y + 5, lw, 18), RowText, tf);
                TextRenderer.DrawText(g, at == null ? "Not saved yet" : at, fHint, new Rectangle(r.X + 10, r.Y + 23, lw, 16), Hint, tf);
                var group = RectangleF.Union(rPosBtn[i * 3], rPosBtn[i * 3 + 2]);
                using (var gb = new SolidBrush(Hover)) using (var path = Rounded(group, group.Height / 2)) g.FillPath(gb, path);
                for (int b = 0; b < 3; b++)
                {
                    var seg = rPosBtn[i * 3 + b];
                    int id = -60 - (i * 3 + b);
                    bool off = at == null && b != 1, isHot = hot == id && !off;
                    if (isHot)
                    {
                        var hr = new RectangleF(seg.X + 3, seg.Y + 3, seg.Width - 6, seg.Height - 6);
                        using (var hb = new SolidBrush(Mix(Hover, Fg, 0.1f))) using (var path = Rounded(hr, hr.Height / 2)) g.FillPath(hb, path);
                    }
                    else if (b > 0 && hot != id + 1)
                        using (var lp = new Pen(Mix(Hover, Fg, 0.12f))) g.DrawLine(lp, seg.X, seg.Y + 8, seg.X, seg.Bottom - 8);
                    TextRenderer.DrawText(g, b == 1 && saved == id ? "Saved" : PosBtn[b], fRow, new Rectangle(seg.X + (b == 0 ? 6 : 0), seg.Y, 50, seg.Height),
                        off ? Mix(Hint, Hover, 0.5f) : saved == id ? Green : isHot ? Fg : RowText,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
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
            TextRenderer.DrawText(g, m.keybinds ? "Enabled, " + count + " of " + KeyActions.Length + " set" : "Disabled",
                fHint, new Rectangle(r.X + 10, r.Y + 23, r.Width - 70, 16), Hint, tf);
            float cx = r.Right - 22, cy = r.Y + r.Height / 2f;
            using (var p = new Pen(isHot ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(cx - 2.5f, cy - 5), new PointF(cx + 2.5f, cy), new PointF(cx - 2.5f, cy + 5) });
        }

        void SpotRow(Graphics g, TextFormatFlags tf)
        {
            var r = rSpotRow;
            if (hot == -13) using (var hb = new SolidBrush(Hover)) using (var path = Rounded(r, 6)) g.FillPath(hb, path);
            bool on = SpotifyApi.Connected;
            TextRenderer.DrawText(g, "Volume control", fRow, new Rectangle(r.X + 10, r.Y + 5, r.Width - 110, 18), RowText, tf);
            TextRenderer.DrawText(g, on ? "Scroll on the player to adjust" : "Spotify Premium required",
                fHint, new Rectangle(r.X + 10, r.Y + 23, r.Width - 110, 16), Hint, tf);
            TextRenderer.DrawText(g, spotConfirm ? "Disconnect?" : on ? "Connected" : "Connect", fRow, new Rectangle(r.Right - 110, r.Y, 100, r.Height),
                spotConfirm ? Color.FromArgb(241, 94, 108) : on ? Green : hot == -13 ? Fg : RowText, tf | TextFormatFlags.Right);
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
                if (m.keybinds && rSecMinus.Contains(e.Location)) h = -50;
                if (m.keybinds && rSecPlus.Contains(e.Location)) h = -51;
                if (m.keybinds)
                    for (int i = 0; i < KeyActions.Length; i++)
                    {
                        if (rKeyBox[i].Contains(e.Location)) h = -30 - i;
                        if (m.binds[i] != Keys.None && rKeyDel[i].Contains(e.Location)) h = -40 - i;
                    }
            }
            else if (page == 3)
            {
                if (rOpen.Contains(e.Location)) h = -70;
                if (rCopy.Contains(e.Location)) h = -71;
                if (rConnect.Contains(e.Location)) h = -72;
            }
            else
            {
                if (rKeysRow.Contains(e.Location)) h = -12;
                if (rSpotRow.Contains(e.Location)) h = -13;
                if (rUninstall.Contains(e.Location)) h = -3;
                for (int i = 0; i < 6; i++) if (rPosBtn[i].Contains(e.Location)) h = -60 - i;
                for (int i = 0; i < Labels.Length; i++) if (rows[i].Contains(e.Location)) h = i;
                for (int i = 0; i < 4; i++) if (rTheme[i].Contains(e.Location)) h = -6 - i;
            }
            if (h != -3) confirm = false;
            if (h != -13 && spotConfirm) { spotConfirm = false; Invalidate(); }
            if (h != hot) { hot = h; Cursor = h == -2 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -2; confirm = spotConfirm = false; Cursor = Cursors.Default; Invalidate(); }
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
                if (rSecMinus.Contains(e.Location) || rSecPlus.Contains(e.Location))
                {
                    StopRecording();
                    m.SetTempHideSecs(m.tempHideSecs + (rSecPlus.Contains(e.Location) ? 1 : -1));
                    Invalidate();
                    return;
                }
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
            if (page == 3)
            {
                if (rOpen.Contains(e.Location)) { try { System.Diagnostics.Process.Start("https://developer.spotify.com/dashboard"); } catch (System.ComponentModel.Win32Exception) { SetStatus("Couldn't open a browser, go to developer.spotify.com", true); } }
                else if (rCopy.Contains(e.Location)) { Clipboard.SetText(SpotifyApi.Redirect); copied = true; savedTimer.Stop(); savedTimer.Start(); Invalidate(); }
                else if (rConnect.Contains(e.Location)) Connect();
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
            if (rSpotRow.Contains(e.Location))
            {
                if (!SpotifyApi.Connected) ShowPage(3);
                else if (spotConfirm) { SpotifyApi.Disconnect(); spotConfirm = false; }
                else spotConfirm = true;
                Invalidate();
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                if (!rPosBtn[i].Contains(e.Location)) continue;
                bool full = i >= 3;
                int b = i % 3;
                if (b != 1 && m.SavedPos(full) == null) return;
                if (b == 0) m.ApplyPos(full);
                else if (b == 1) m.SavePos(full);
                else m.ClearPos(full);
                saved = -60 - i;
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
