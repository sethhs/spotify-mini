using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Media.Control;

partial class Mini : Form
{
    static readonly uint ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    static readonly HashSet<string> OverlayClasses = new HashSet<string> {
        "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Windows.UI.Core.CoreWindow",
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "XamlExplorerHostIslandWindow", "ControlCenterWindow",
        "TaskListThumbnailWnd", "#32768" };
    static readonly HashSet<string> OverlayProcesses = new HashSet<string> {
        "ScreenClippingHost", "SnippingTool", "ScreenSketch", "StartMenuExperienceHost", "SearchHost", "ShellExperienceHost" };
    static IntPtr overlayFor;
    static bool overlayWas, snipping;

    static string ClassOf(IntPtr h)
    {
        var sb = new System.Text.StringBuilder(64);
        GetClassName(h, sb, 64);
        return sb.ToString();
    }

    static bool SnipToolAt(Point pt) { return IsSnipTool(WindowFromPoint(pt)) || IsSnipTool(GetForegroundWindow()); }

    static bool IsSnipTool(IntPtr h)
    {
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid == 0 || pid == ownPid) return false;
        try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) return p.ProcessName == "SnippingTool" || p.ProcessName == "ScreenClippingHost" || p.ProcessName == "ScreenSketch"; }
        catch (ArgumentException) { return false; }
    }

    static bool ShellOverlay()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg != overlayFor)
        {
            overlayFor = fg;
            overlayWas = OverlayClasses.Contains(ClassOf(fg));
            snipping = false;
            if (!overlayWas)
            {
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid != 0 && pid != ownPid)
                    try
                    {
                        using (var p = System.Diagnostics.Process.GetProcessById((int)pid))
                        {
                            overlayWas = OverlayProcesses.Contains(p.ProcessName);
                            snipping = (p.ProcessName == "SnippingTool" || p.ProcessName == "ScreenClippingHost") && (GetWindowLong(fg, -20) & 8) != 0;
                        }
                    }
                    catch (ArgumentException) { }
            }
        }
        if (overlayWas) return true;
        var overflow = FindWindow("TopLevelWindowForOverflowXamlIsland", null);
        return overflow != IntPtr.Zero && IsWindowVisible(overflow);
    }

    static void TrimMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
    }

    readonly NotifyIcon tray = new NotifyIcon();
    WinEventProc onMinMax;
    List<System.Diagnostics.Process> spotProcs = new List<System.Diagnostics.Process>();
    DateTime nextScan;
    int ticks;
    bool seenSpotify;

    const int W = 320, H = 128;
    GlobalSystemMediaTransportControlsSessionManager mgr;
    GlobalSystemMediaTransportControlsSession ses, hooked;
    string title = "Nothing playing", artist = "", key;
    Bitmap art;
    bool playing, busy, again, artDirty, propsDirty = true, shuffle, canShuffle, canRepeat;
    int repeat;
    DateTime holdToggles;
    TimeSpan pos, end;
    DateTime posAt;
    readonly Timer timer = new Timer { Interval = 1000 };
    readonly Timer marquee = new Timer { Interval = 33 };
    readonly Timer gameWatch = new Timer { Interval = 200 };
    Scroller sTitle, sArtist;
    readonly Rectangle rShuf = new Rectangle(93, 57, 32, 32), rPrev = new Rectangle(134, 57, 32, 32),
                       rPlay = new Rectangle(179, 57, 32, 32), rNext = new Rectangle(224, 57, 32, 32),
                       rRep = new Rectangle(265, 57, 32, 32), rBar = new Rectangle(46, 106, W - 92, 4);
    Rectangle hover;
    readonly Font fTitle = UiFont(13.33f, FontStyle.Bold), fArtist = UiFont(10.67f, FontStyle.Bold),
                  fTime = UiFont(10f, FontStyle.Regular), fOne = UiFont(7.33f, FontStyle.Bold);

    static Mini() { SetTheme(GetInt("Theme", 0)); }
    static int GetInt(string name, int def)
    {
        try { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) return Convert.ToInt32(k.GetValue(name, def)); }
        catch (FormatException) { return def; }
        catch (InvalidCastException) { return def; }
        catch (OverflowException) { return def; }
    }
    static Font UiFont(float size, FontStyle style) { return new Font("Segoe UI", size, style, GraphicsUnit.Pixel); }
    const int ArtSize = 70;
    static readonly GraphicsPath ArtShape = Rounded(new RectangleF(14, 19, ArtSize, ArtSize), 6);
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly Rectangle rSet = new Rectangle(W - 90, 3, 28, 28), rMin = new Rectangle(W - 62, 3, 28, 28), rClose = new Rectangle(W - 34, 3, 28, 28);
    bool winHover, userHidden, closedTillRestart;
    bool onTop = Get("OnTop", true), hideWithSpotify = Get("HideWithSpotify", true),
         scrollTitle = Get("ScrollTitle", true), scrollArtist = Get("ScrollArtist", true), lookupArtists = Get("LookupArtists", true),
         openWithSpotify = Get("OpenWithSpotify", false);

    static bool Get(string name, bool def)
    {
        return GetInt(name, def ? 1 : 0) != 0;
    }
    static void Put(string name, bool v)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) k.SetValue(name, v ? 1 : 0);
    }

    bool? fullMode;

    static bool? FullscreenNow()
    {
        IntPtr h = GetForegroundWindow();
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (h == IntPtr.Zero || pid == ownPid || ShellOverlay()) return null;
        var cls = ClassOf(h);
        if (cls == "Progman" || cls == "WorkerW") return false;
        RECT r;
        if (!GetWindowRect(h, out r)) return null;
        var s = Screen.FromHandle(h).Bounds;
        if (IsZoomed(h) && (GetWindowLong(h, -16) & 0xC00000) == 0xC00000) return false;
        return r.L <= s.Left && r.T <= s.Top && r.R >= s.Right && r.B >= s.Bottom;
    }

    static IntPtr gameWnd;

    static bool Gaming(bool? full)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == gameWnd && fg != IntPtr.Zero) return true;
        if (full != true) return false;
        int state;
        bool game = SHQueryUserNotificationState(out state) == 0 && state == 3;
        RECT c;
        if (!game && GetClipCursor(out c))
        {
            var v = SystemInformation.VirtualScreen;
            game = c.R - c.L < v.Width || c.B - c.T < v.Height;
        }
        if (game) gameWnd = fg;
        return game;
    }

    static string PosKey(bool full) { return full ? "PosFullscreen" : "PosNormal"; }

    void SavePos(bool full)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) k.SetValue(PosKey(full), Left + "," + Top);
    }

    string SavedPos(bool full)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini"))
        {
            var v = k.GetValue(PosKey(full)) as string;
            return v == null ? null : v.Replace(",", ", ");
        }
    }

    void ResetPos()
    {
        var wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - W - 16, wa.Bottom - H - 16);
        ApplyPos(fullMode ?? false);
    }

    void ApplyPos(bool full)
    {
        string v;
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) v = k.GetValue(PosKey(full)) as string;
        if (v == null) return;
        var xy = v.Split(',');
        int x, y;
        if (xy.Length != 2 || !int.TryParse(xy[0], out x) || !int.TryParse(xy[1], out y)) return;
        var r = new Rectangle(x, y, Width, Height);
        foreach (var sc in Screen.AllScreens)
            if (sc.Bounds.IntersectsWith(r)) { Location = r.Location; return; }
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly FileStream self = OpenSelf();
    static FileStream OpenSelf()
    {
        try { return new FileStream(Application.ExecutablePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    static string SelfPath()
    {
        var sb = new System.Text.StringBuilder(1024);
        uint n = self == null ? 0 : GetFinalPathNameByHandle(self.SafeFileHandle, sb, 1024, 0);
        if (n == 0 || n >= 1024) return Application.ExecutablePath;
        var p = sb.ToString();
        if (p.StartsWith(@"\\?\UNC\")) return @"\\" + p.Substring(8);
        return p.StartsWith(@"\\?\") ? p.Substring(4) : p;
    }

    static void SyncStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (!on) { k.DeleteValue("Spotify Mini", false); return; }
            var v = "\"" + SelfPath() + "\" --startup";
            if (k.GetValue("Spotify Mini") as string != v) k.SetValue("Spotify Mini", v);
        }
    }

    void Uninstall()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.DeleteValue("Spotify Mini", false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Spotify Mini", false);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
            "/c ping -n 3 127.0.0.1 >nul & del \"" + SelfPath() + "\"")
            { CreateNoWindow = true, UseShellExecute = false });
        Close();
    }

    Mini()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Bg;
        ClientSize = new Size(W, H);
        StartPosition = FormStartPosition.Manual;
        ResetPos();
        TopMost = onTop;
        Opacity = 0;
        TrayMenu.Build(menu, this);
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowAgain(); };
        timer.Tick += delegate
        {
            Follow(false);
            if (++ticks % 10 == 0) { propsDirty = true; Tick(); SyncStartup(openWithSpotify); }
            if (Visible && playing && !dragging) Invalidate(new Rectangle(0, rBar.Y - 12, W, 26));
            if (Visible && onTop && !ShellOverlay() && GetForegroundWindow() != gameWnd) SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
        };
        gameWatch.Tick += delegate { Follow(false); };
        sTitle = new Scroller(new Rectangle(100, 16, W - 114, 20), fTitle, Fg);
        sArtist = new Scroller(new Rectangle(100, 34, W - 114, 16), fArtist, ArtistGray);
        marquee.Tick += delegate
        {
            if (!Visible) { marquee.Stop(); return; }
            if (scrollTitle && sTitle.Step()) Invalidate(sTitle.Area);
            if (scrollArtist && sArtist.Step()) Invalidate(sArtist.Area);
        };
        using (var s = typeof(Mini).Assembly.GetManifestResourceStream("icon"))
            tray.Icon = new Icon(s, SystemInformation.SmallIconSize);
        tray.Text = "Spotify Mini";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
    }

    protected override void OnFormClosed(FormClosedEventArgs e) { timer.Stop(); marquee.Stop(); gameWatch.Stop(); tray.Dispose(); base.OnFormClosed(e); }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        onMinMax = delegate { Follow(true); };
        System.Threading.ThreadPool.RegisterWaitForSingleObject(showSignal,
            delegate { try { BeginInvoke((Action)ShowAgain); } catch (InvalidOperationException) { } }, null, -1, false);
        SetWinEventHook(0x3, 0x3, IntPtr.Zero, onMinMax, 0, 0, 0);
        SetWinEventHook(0x16, 0x17, IntPtr.Zero, onMinMax, 0, 0, 0);
        RegisterBinds();
        Follow(true);
        Opacity = 1;
    }

    bool SpotifyRunning(bool force)
    {
        try
        {
            foreach (var p in spotProcs) if (!p.HasExited) return true;
        }
        catch (InvalidOperationException) { force = true; }
        catch (System.ComponentModel.Win32Exception) { force = true; }
        if (!force && DateTime.UtcNow < nextScan) return false;
        nextScan = DateTime.UtcNow.AddSeconds(3);
        foreach (var p in spotProcs) p.Dispose();
        spotProcs = new List<System.Diagnostics.Process>(System.Diagnostics.Process.GetProcessesByName("Spotify"));
        return spotProcs.Count > 0;
    }

    bool SpotifyInFront()
    {
        uint pid;
        IntPtr fg = GetForegroundWindow();
        if (IsIconic(fg)) return false;
        GetWindowThreadProcessId(fg, out pid);
        foreach (var p in spotProcs) if (p.Id == pid) return true;
        return false;
    }

    void Follow(bool fromEvent)
    {
        if (IsDisposed) return;
        if (!SpotifyRunning(fromEvent && !seenSpotify))
        {
            gameWatch.Enabled = false;
            if (seenSpotify && !openWithSpotify) { Close(); return; }
            if (seenSpotify || Visible)
            {
                seenSpotify = false; userHidden = false; closedTillRestart = false;
                if (Visible) Hide();
                tray.Visible = false;
            }
            return;
        }
        if (!seenSpotify) { seenSpotify = true; tray.Visible = !closedTillRestart; }
        var full = FullscreenNow();
        if (full.HasValue && full != fullMode) { fullMode = full; ApplyPos(full.Value); }
        bool gaming = Gaming(full);
        gameWatch.Enabled = full == true && !gaming;
        bool hide = userHidden || closedTillRestart || (hideWithSpotify && SpotifyInFront()) || gaming;
        bool overlay = ShellOverlay();
        if (snipping) { if (Visible) Hide(); }
        else if (hide == Visible && !overlay) { if (hide) Hide(); else Show(); }
        if (!snipping && settingsUi != null && !settingsUi.IsDisposed && !settingsUi.Visible) settingsUi.Show();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        bool hasSettings = settingsUi != null && !settingsUi.IsDisposed;
        if (Visible) { if (hasSettings && !settingsUi.Visible) settingsUi.Show(); Invalidate(); return; }
        winHover = false; hover = Rectangle.Empty; sTitle.SetHover(false); sArtist.SetHover(false);
        if (hasSettings) { if (snipping) settingsUi.Hide(); else settingsUi.Close(); }
        TrimMemory();
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x08000000; return cp; }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        timer.Start();
        try { mgr = await A(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()); }
        catch { return; }
        mgr.SessionsChanged += delegate { propsDirty = artDirty = true; Kick(); };
        Tick();
    }

    GlobalSystemMediaTransportControlsSession Pick()
    {
        foreach (var s in mgr.GetSessions())
            if (s.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0) return s;
        return mgr.GetCurrentSession();
    }

    async void Tick()
    {
        if (mgr == null || IsDisposed) return;
        if (busy) { again = true; return; }
        busy = true;
        try
        {
            ses = Pick();
            if (ses != hooked) { Hook(ses); propsDirty = artDirty = true; }
            if (ses == null)
            {
                title = "Nothing playing"; artist = ""; key = null; playing = false; end = TimeSpan.Zero; SetArt(null);
            }
            else
            {
                var pb = ses.GetPlaybackInfo();
                playing = pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                canShuffle = pb.Controls.IsShuffleEnabled; canRepeat = pb.Controls.IsRepeatEnabled;
                if (DateTime.UtcNow >= holdToggles)
                {
                    shuffle = pb.IsShuffleActive ?? false;
                    repeat = pb.AutoRepeatMode.HasValue ? (int)pb.AutoRepeatMode.Value : 0;
                }
                var tl = ses.GetTimelineProperties();
                pos = tl.Position; end = tl.EndTime - tl.StartTime; posAt = tl.LastUpdatedTime.UtcDateTime;
                if (propsDirty || key == null)
                {
                    propsDirty = false;
                    var p = await A(ses.TryGetMediaPropertiesAsync());
                    string k = p.Title + "\n" + p.Artist;
                    bool changed = k != key;
                    key = k; title = p.Title ?? ""; artist = WithFeatured(p.Title, p.Artist);
                    string full;
                    if (lookupArtists)
                    {
                        if (!fullArtists.TryGetValue(k, out full)) LookupArtists(k, p.Title, artist);
                        else if (full != null) artist = full;
                    }
                    Invalidate();
                    if (changed || art == null || artDirty)
                    {
                        artDirty = false;
                        SetArt(await LoadArt(p.Thumbnail));
                    }
                }
            }
        }
        catch { propsDirty = true; }
        finally { busy = false; }
        if (IsDisposed) return;
        Invalidate();
        if (again) { again = false; Tick(); }
    }

    void Hook(GlobalSystemMediaTransportControlsSession s)
    {
        if (hooked != null)
        {
            try
            {
                hooked.MediaPropertiesChanged -= OnProps;
                hooked.PlaybackInfoChanged -= OnPlayback;
                hooked.TimelinePropertiesChanged -= OnTimeline;
            }
            catch { }
        }
        hooked = s;
        if (s == null) return;
        s.MediaPropertiesChanged += OnProps;
        s.PlaybackInfoChanged += OnPlayback;
        s.TimelinePropertiesChanged += OnTimeline;
    }
    void OnProps(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) { propsDirty = artDirty = true; Kick(); }
    void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) { Kick(); }
    void OnTimeline(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) { Kick(); }
    void Kick()
    {
        try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)Tick); }
        catch (InvalidOperationException) { }
    }

    static async Task<Bitmap> LoadArt(Windows.Storage.Streams.IRandomAccessStreamReference r)
    {
        if (r == null) return null;
        using (var ws = await A(r.OpenReadAsync()))
        using (var rd = new Windows.Storage.Streams.DataReader(ws))
        {
            var bytes = new byte[await A(rd.LoadAsync((uint)ws.Size))];
            rd.ReadBytes(bytes);
            using (var img = Image.FromStream(new MemoryStream(bytes)))
            {
                var b = new Bitmap(ArtSize, ArtSize);
                using (var g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, 0, 0, ArtSize, ArtSize);
                }
                return b;
            }
        }
    }

    static Task<T> A<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        var tcs = new TaskCompletionSource<T>();
        op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> o, Windows.Foundation.AsyncStatus st)
        {
            if (st == Windows.Foundation.AsyncStatus.Completed) tcs.SetResult(o.GetResults());
            else tcs.SetException(o.ErrorCode ?? new OperationCanceledException());
        };
        return tcs.Task;
    }

    void SetArt(Bitmap b) { if (art != null) art.Dispose(); art = b; }

    TimeSpan Now()
    {
        var t = playing ? pos + (DateTime.UtcNow - posAt) : pos;
        return t > end ? end : t;
    }

    static readonly Regex Feat = new Regex(
        @"[\(\[]\s*(?:feat\.?|ft\.?|featuring|with)\s+([^\)\]]+)[\)\]]", RegexOptions.IgnoreCase);
    static string WithFeatured(string title, string artist)
    {
        artist = artist ?? "";
        var names = new List<string>(artist.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries));
        foreach (Match m in Feat.Matches(title ?? ""))
            foreach (var n in Regex.Split(m.Groups[1].Value, @"\s*(?:,|&)\s*"))
            {
                var name = n.Trim();
                if (name.Length > 0 && !names.Exists(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) names.Add(name);
            }
        return string.Join(", ", names);
    }

    readonly Dictionary<string, string> fullArtists = new Dictionary<string, string>();
    async void LookupArtists(string k, string songTitle, string known)
    {
        if (fullArtists.Count > 300) fullArtists.Clear();
        fullArtists[k] = null;
        string full = null;
        try { full = await DeezerArtists(songTitle, known); } catch { }
        fullArtists[k] = full;
        if (full != null && key == k && lookupArtists) { artist = full; Invalidate(sArtist.Area); }
    }

    static async Task<string> DeezerArtists(string songTitle, string known)
    {
        var names = new List<string>(known.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries));
        if (names.Count == 0 || string.IsNullOrEmpty(songTitle)) return null;
        string bare = Regex.Replace(songTitle, @"\s*[\(\[][^\)\]]*[\)\]]", "").Split(new[] { " - " }, StringSplitOptions.None)[0].Trim();
        var js = new System.Web.Script.Serialization.JavaScriptSerializer();
        using (var wc = new WebClient { Encoding = System.Text.Encoding.UTF8 })
        {
            foreach (var q in new[] { "artist:\"" + names[0] + "\" track:\"" + bare + "\"", names[0] + " " + bare })
            {
                var found = js.Deserialize<Dictionary<string, object>>(await wc.DownloadStringTaskAsync("https://api.deezer.com/search?limit=10&q=" + Uri.EscapeDataString(q)));
                object data;
                if (!found.TryGetValue("data", out data) || !(data is System.Collections.IEnumerable)) continue;
                foreach (var o in (System.Collections.IEnumerable)data)
                {
                    var tr = o as Dictionary<string, object>;
                    var ar = tr == null ? null : tr["artist"] as Dictionary<string, object>;
                    if (ar == null || !string.Equals(ar["name"] as string, names[0], StringComparison.OrdinalIgnoreCase)
                        || !string.Equals((tr["title_short"] as string ?? "").Trim(), bare, StringComparison.OrdinalIgnoreCase)) continue;
                    var track = js.Deserialize<Dictionary<string, object>>(await wc.DownloadStringTaskAsync("https://api.deezer.com/track/" + tr["id"]));
                    object contributors;
                    if (!track.TryGetValue("contributors", out contributors) || !(contributors is System.Collections.IEnumerable)) return null;
                    foreach (var c in (System.Collections.IEnumerable)contributors)
                    {
                        var cd = c as Dictionary<string, object>;
                        var name = cd == null ? null : (cd["name"] as string ?? "").Trim();
                        if (!string.IsNullOrEmpty(name) && !names.Exists(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) names.Add(name);
                    }
                    return string.Join(", ", names);
                }
            }
        }
        return null;
    }

    static string Fmt(TimeSpan t) { return string.Format("{0}:{1:00}", (int)t.TotalMinutes, t.Seconds); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (e.ClipRectangle.Top < rBar.Y - 12) PaintTop(g);
        var cur = dragging ? DragTime() : Now();
        Label(g, Fmt(cur), fTime, new RectangleF(14, rBar.Y - 6, 30, 16), Dim, StringAlignment.Near);
        Label(g, Fmt(end), fTime, new RectangleF(W - 44, rBar.Y - 6, 30, 16), Dim, StringAlignment.Far);
        float y = rBar.Y + 2;
        g.DrawLine(TrackPen, rBar.X, y, rBar.Right, y);
        if (end.Ticks > 0)
        {
            float x = rBar.X + (float)(rBar.Width * Math.Min(1, cur.TotalSeconds / end.TotalSeconds));
            bool hot = hover == rBar || dragging;
            if (x > rBar.X) g.DrawLine(hot ? FillHot : FillPen, rBar.X, y, x, y);
            if (hot) using (var kb = new SolidBrush(Fg)) g.FillEllipse(kb, x - 6, y - 6, 12, 12);
        }
    }

    void PaintTop(Graphics g)
    {
        if (art != null)
            using (var tb = new TextureBrush(art)) { tb.TranslateTransform(14, 19); g.FillPath(tb, ArtShape); }
        else g.FillPath(EmptyBrush, ArtShape);

        if (winHover || !scrollTitle)
            Label(g, title, fTitle, new RectangleF(sTitle.Area.X, sTitle.Area.Y, (winHover ? rSet.X - 4 : sTitle.Area.Right) - sTitle.Area.X, sTitle.Area.Height), Fg, StringAlignment.Near);
        else sTitle.Draw(g, title, BackColor);
        if (scrollArtist) sArtist.Draw(g, artist, BackColor);
        else Label(g, artist, fArtist, sArtist.Area, ArtistGray, StringAlignment.Near);
        marquee.Enabled = (scrollTitle && sTitle.Overflows) || (scrollArtist && sArtist.Overflows);

        Skip(g, rPrev, -1, hover == rPrev);
        Skip(g, rNext, 1, hover == rNext);
        PlayButton(g, hover == rPlay);
        if (canShuffle) Toggle(g, rShuf, shuffle, DrawShuffle);
        if (canRepeat) Toggle(g, rRep, repeat != 0, DrawRepeat);
        if (winHover) WindowButtons(g);
    }

    static readonly PointF[] Gear = MakeGear(6, 7f, 5.2f, 10f, 8f);
    static PointF[] MakeGear(int teeth, float rOut, float rIn, float topDeg, float rampDeg)
    {
        var pts = new PointF[360];
        float period = 360f / teeth;
        for (int a = 0; a < 360; a++)
        {
            float d = Math.Abs(a % period - period / 2);
            d = period / 2 - d;
            float t = d <= topDeg ? 1 : d >= topDeg + rampDeg ? 0 : 1 - (d - topDeg) / rampDeg;
            t = t * t * (3 - 2 * t);
            double r = rIn + (rOut - rIn) * t, th = (a - 90) * Math.PI / 180;
            pts[a] = new PointF((float)(r * Math.Cos(th)), (float)(r * Math.Sin(th)));
        }
        return pts;
    }

    void WindowButtons(Graphics g)
    {
        foreach (var r in new[] { rSet, rMin, rClose })
            using (var p = new Pen(hover == r ? Fg : Gray, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                if (hover == r) HoverCircle(g, cx, cy);
                if (r == rClose) DrawX(g, p, cx, cy);
                else if (r == rMin) g.DrawLine(p, cx - 4.5f, cy, cx + 4.5f, cy);
                else
                {
                    var saved = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.DrawPolygon(p, Gear);
                    g.DrawEllipse(p, -2.2f, -2.2f, 4.4f, 4.4f);
                    g.Restore(saved);
                }
            }
    }

    static void HoverCircle(Graphics g, float cx, float cy)
    {
        using (var b = new SolidBrush(Halo)) g.FillEllipse(b, cx - 11, cy - 11, 22, 22);
    }
    static void DrawX(Graphics g, Pen p, float cx, float cy)
    {
        g.DrawLine(p, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
        g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
    }

    void SetOnTop(bool v) { onTop = v; TopMost = v; Put("OnTop", v); }
    void SetHideWithSpotify(bool v) { hideWithSpotify = v; Put("HideWithSpotify", v); Follow(false); }

    Settings settingsUi;
    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (settingsUi != null && !settingsUi.IsDisposed) settingsUi.Place();
    }
    void ToggleSettings()
    {
        if (settingsUi != null && !settingsUi.IsDisposed) { settingsUi.Close(); return; }
        settingsUi = new Settings(this);
        settingsUi.Show();
    }

    static void Label(Graphics g, string s, Font f, RectangleF r, Color c, StringAlignment align)
    {
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    (align == StringAlignment.Far ? TextFormatFlags.Right : TextFormatFlags.Left);
        TextRenderer.DrawText(g, s, f, Rectangle.Round(r), c, flags);
    }

    void Toggle(Graphics g, Rectangle r, bool on, Action<Graphics, Pen, float, float> draw)
    {
        var c = on ? Green : hover == r ? Fg : Gray;
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
        using (var p = new Pen(c, 1.8f) { StartCap = LineCap.Flat, EndCap = LineCap.Flat, LineJoin = LineJoin.Round })
            draw(g, p, cx - 8, cy - 7.25f);
        if (on)
            using (var b = new SolidBrush(Green)) g.FillEllipse(b, cx - 2, cy + 12.25f, 4, 4);
    }

    static void DrawShuffle(Graphics g, Pen p, float x, float y)
    {
        g.DrawBezier(p, x + 0.5f, y + 12.5f, x + 5, y + 12.5f, x + 9, y + 3, x + 13.5f, y + 3);
        g.DrawLine(p, x + 13.5f, y + 3, x + 15.2f, y + 3);
        g.DrawBezier(p, x + 0.5f, y + 2, x + 2.5f, y + 2, x + 4, y + 3.5f, x + 5.6f, y + 5.4f);
        g.DrawBezier(p, x + 8.4f, y + 8.9f, x + 10, y + 10.8f, x + 11.5f, y + 11.5f, x + 13.5f, y + 11.5f);
        g.DrawLine(p, x + 13.5f, y + 11.5f, x + 15.2f, y + 11.5f);
        g.DrawLines(p, new[] { new PointF(x + 12.7f, y + 0.5f), new PointF(x + 15.2f, y + 3), new PointF(x + 12.7f, y + 5.5f) });
        g.DrawLines(p, new[] { new PointF(x + 12.7f, y + 9), new PointF(x + 15.2f, y + 11.5f), new PointF(x + 12.7f, y + 14) });
    }

    void DrawRepeat(Graphics g, Pen p, float x, float y)
    {
        float x0 = x + 0.75f, y0 = y + 0.75f, x1 = x + 15.25f, y1 = y + 11.5f, d = 7;
        using (var path = new GraphicsPath())
        {
            path.AddArc(x0, y1 - d, d, d, 90, 90);
            path.AddArc(x0, y0, d, d, 180, 90);
            path.AddArc(x1 - d, y0, d, d, 270, 90);
            path.AddArc(x1 - d, y1 - d, d, d, 0, 90);
            path.AddLine(x1 - d / 2, y1, x + 7.3f, y1);
            g.DrawPath(p, path);
        }
        g.DrawLines(p, new[] { new PointF(x + 10, y + 9), new PointF(x + 7.3f, y1), new PointF(x + 10, y + 14) });
        if (repeat == 1)
            TextRenderer.DrawText(g, "1", fOne, new Rectangle((int)x, (int)y + 1, 16, 10), p.Color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    static void Skip(Graphics g, Rectangle r, int dir, bool hot)
    {
        var c = hot ? Fg : Gray;
        float x0 = r.X + r.Width / 2f - 7, y0 = r.Y + r.Height / 2f - 7;
        using (var br = new SolidBrush(c))
        {
            var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(br, dir < 0 ? x0 : x0 + 11, y0, 3, 14);
            g.SmoothingMode = sm;
            if (dir < 0) g.FillPolygon(br, new[] { new PointF(x0 + 14, y0), new PointF(x0 + 14, y0 + 14), new PointF(x0 + 3, y0 + 7) });
            else g.FillPolygon(br, new[] { new PointF(x0, y0), new PointF(x0, y0 + 14), new PointF(x0 + 11, y0 + 7) });
        }
    }

    void PlayButton(Graphics g, bool hot)
    {
        float cx = rPlay.X + rPlay.Width / 2f, cy = rPlay.Y + rPlay.Height / 2f, rad = hot ? 16.6f : 16f;
        g.FillEllipse(PlayBrush, cx - rad, cy - rad, rad * 2, rad * 2);
        using (var dark = new SolidBrush(PlayIcon))
        {
            if (playing)
            {
                var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None;
                g.FillRectangle(dark, cx - 6, cy - 7, 4, 14);
                g.FillRectangle(dark, cx + 2, cy - 7, 4, 14);
                g.SmoothingMode = sm;
            }
            else
                g.FillPolygon(dark, new[] { new PointF(cx - 4.5f, cy - 7), new PointF(cx - 4.5f, cy + 7), new PointF(cx + 7.5f, cy) });
        }
    }

    bool dragging;
    int dragX;
    TimeSpan DragTime()
    {
        double f = Math.Max(0, Math.Min(1, (double)(dragX - rBar.X) / rBar.Width));
        return TimeSpan.FromTicks((long)(end.Ticks * f));
    }

    protected override async void OnMouseUp(MouseEventArgs e)
    {
        if (!dragging) return;
        var t = DragTime();
        dragging = false;
        Capture = false;
        Seek(t.Ticks);
        var s = ses;
        if (s != null) try { await A(s.TryChangePlaybackPositionAsync(t.Ticks)); } catch { }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (dragging && !Capture) { dragging = false; Invalidate(); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging) { dragX = e.X; Invalidate(new Rectangle(0, rBar.Y - 12, W, 26)); return; }
        var h = Rectangle.Empty;
        bool top = e.Y < rClose.Bottom && e.X > rSet.X - 12;
        if (top != winHover) { winHover = top; Invalidate(); }
        if (top) foreach (var r in new[] { rSet, rMin, rClose }) if (r.Contains(e.Location)) h = r;
        foreach (var r in new[] { rPrev, rPlay, rNext }) if (r.Contains(e.Location)) h = r;
        if (canShuffle && rShuf.Contains(e.Location)) h = rShuf;
        if (canRepeat && rRep.Contains(e.Location)) h = rRep;
        if (e.Y >= rBar.Y - 6 && e.X >= rBar.X && e.X <= rBar.Right) h = rBar;
        if (h != hover) { hover = h; Cursor = h.IsEmpty ? Cursors.Default : Cursors.Hand; Invalidate(); }
        if (sTitle.SetHover(sTitle.Area.Contains(e.Location))) Invalidate(sTitle.Area);
        if (sArtist.SetHover(sArtist.Area.Contains(e.Location))) Invalidate(sArtist.Area);
    }

    protected override void OnMouseLeave(EventArgs e) { winHover = false; hover = Rectangle.Empty; Cursor = Cursors.Default; sTitle.SetHover(false); sArtist.SetHover(false); Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (winHover && rClose.Contains(e.Location)) { if (openWithSpotify) { closedTillRestart = true; tray.Visible = false; Hide(); } else Close(); return; }
        if (winHover && rMin.Contains(e.Location)) { userHidden = true; Hide(); return; }
        if (winHover && rSet.Contains(e.Location)) { ToggleSettings(); return; }
        if (rPlay.Contains(e.Location)) { TogglePlay(); return; }
        if (rPrev.Contains(e.Location)) { Previous(); return; }
        if (rNext.Contains(e.Location)) { Next(); return; }
        if (canShuffle && rShuf.Contains(e.Location)) { ToggleShuffle(); return; }
        if (canRepeat && rRep.Contains(e.Location)) { CycleRepeat(); return; }
        if (ses != null && e.Y >= rBar.Y - 6 && e.X >= rBar.X - 4 && e.X <= rBar.Right + 4 && end.Ticks > 0)
        {
            dragging = true; dragX = e.X; Capture = true; Invalidate();
            return;
        }
        SetForegroundWindow(Handle);
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
    }

    static async void Send(Func<Task<bool>> op) { try { await op(); } catch { } }

    void TogglePlay()
    {
        var s = ses;
        if (s == null) return;
        pos = Now(); posAt = DateTime.UtcNow; playing = !playing; Invalidate();
        Send(() => A(s.TryTogglePlayPauseAsync()));
    }

    void Next() { var s = ses; if (s == null) return; Seek(0); Send(() => A(s.TrySkipNextAsync())); }
    void Previous() { var s = ses; if (s == null) return; Seek(0); Send(() => A(s.TrySkipPreviousAsync())); }

    void ToggleShuffle()
    {
        var s = ses;
        if (s == null || !canShuffle) return;
        shuffle = !shuffle; holdToggles = DateTime.UtcNow.AddSeconds(1.5); Invalidate();
        bool v = shuffle;
        Send(() => A(s.TryChangeShuffleActiveAsync(v)));
    }

    void CycleRepeat()
    {
        var s = ses;
        if (s == null || !canRepeat) return;
        repeat = repeat == 0 ? 2 : repeat == 2 ? 1 : 0; holdToggles = DateTime.UtcNow.AddSeconds(1.5); Invalidate();
        var mode = (Windows.Media.MediaPlaybackAutoRepeatMode)repeat;
        Send(() => A(s.TryChangeAutoRepeatModeAsync(mode)));
    }

    void ToggleVisible() { if (Visible) { userHidden = true; Hide(); } else ShowAgain(); }

    static readonly string[] KeyActions = { "Play / pause", "Next track", "Previous track", "Shuffle", "Repeat", "Show / hide player" };
    bool keybinds = Get("Keybinds", false);
    readonly Keys[] binds = LoadBinds();

    static Keys[] LoadBinds()
    {
        var k = new Keys[KeyActions.Length];
        for (int i = 0; i < k.Length; i++) k[i] = (Keys)GetInt("Key" + i, 0);
        return k;
    }

    static int Mods(Keys k)
    {
        return ((k & Keys.Alt) != 0 ? 1 : 0) | ((k & Keys.Control) != 0 ? 2 : 0) | ((k & Keys.Shift) != 0 ? 4 : 0) | 0x4000;
    }

    void UnregisterBinds() { for (int i = 0; i < binds.Length; i++) UnregisterHotKey(Handle, 100 + i); }

    void RegisterBinds()
    {
        UnregisterBinds();
        if (!keybinds) return;
        for (int i = 0; i < binds.Length; i++)
            if (binds[i] != Keys.None) RegisterHotKey(Handle, 100 + i, Mods(binds[i]), (int)(binds[i] & Keys.KeyCode));
    }

    bool SetBind(int i, Keys k)
    {
        UnregisterHotKey(Handle, 100 + i);
        if (k != Keys.None && !RegisterHotKey(Handle, 100 + i, Mods(k), (int)(k & Keys.KeyCode))) return false;
        binds[i] = k;
        using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini"))
        {
            if (k == Keys.None) key.DeleteValue("Key" + i, false);
            else key.SetValue("Key" + i, (int)k);
        }
        return true;
    }

    void SetKeybinds(bool on) { keybinds = on; Put("Keybinds", on); RegisterBinds(); }

    void RunAction(int i)
    {
        switch (i)
        {
            case 0: TogglePlay(); break;
            case 1: Next(); break;
            case 2: Previous(); break;
            case 3: ToggleShuffle(); break;
            case 4: CycleRepeat(); break;
            case 5: ToggleVisible(); break;
        }
    }

    protected override void WndProc(ref Message msg)
    {
        if (msg.Msg == 0x312 && keybinds) { RunAction((int)msg.WParam - 100); return; }
        base.WndProc(ref msg);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Space) { TogglePlay(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void Seek(long ticks) { pos = TimeSpan.FromTicks(ticks); posAt = DateTime.UtcNow; Invalidate(); }

    static System.Threading.EventWaitHandle showSignal;

    [STAThread]
    static void Main(string[] args)
    {
        bool startup = Array.IndexOf(args, "--startup") >= 0;
        if (startup && !Get("OpenWithSpotify", false)) return;
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        bool first;
        using (var one = new System.Threading.Mutex(true, @"Local\SpotifyMini", out first))
        using (showSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\SpotifyMiniShow"))
        {
            if (!first) { if (!startup) showSignal.Set(); return; }
            SyncStartup(Get("OpenWithSpotify", false));
            Application.EnableVisualStyles();
            Application.Run(new Mini());
        }
    }

    void ShowAgain()
    {
        userHidden = false;
        closedTillRestart = false;
        if (seenSpotify) { tray.Visible = true; if (!Visible && !(hideWithSpotify && SpotifyInFront())) { ResetPos(); Show(); } }
        Follow(false);
    }
}
