using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

partial class Mini
{
    static Color Bg, Fg, Gray, Dim, ArtistGray, Green, GreenHot, PlayBg, PlayIcon, Hover, Halo, RowText, Hint, Off, OffHot, Rule,
                 MenuBg, MenuHot, MenuText, Knob, Empty;
    static int Edge, theme;
    static Brush EmptyBrush, PlayBrush;
    static Pen TrackPen, FillPen, FillHot;
    static readonly string[] ThemeNames = { "Default", "Dark", "Light", "Custom" };
    static readonly string[] RoleNames = { "Background", "Title", "Artist", "Icons", "Times", "Accent", "Play button", "Play icon",
        "Progress", "Progress track", "Cover blank", "Settings text", "Hint text", "Hover", "Lines", "Toggle off",
        "Menu", "Menu hover", "Menu text", "Menu border" };
    static Color[] Pal = new Color[RoleNames.Length];
    static Pen BarPen(Color c) { return new Pen(c, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; }
    static Color C(int v) { return Color.FromArgb(v, v, v); }
    static Color Rgb(int rgb) { return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
    static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
    static bool IsLight(Color c) { return c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 140; }

    static Color[] Preset(int t)
    {
        bool dark = t == 1, light = t == 2;
        var green = Color.FromArgb(30, 215, 96);
        return new[] {
            light ? C(245) : dark ? C(10) : C(24),
            light ? C(18) : Color.White,
            light ? C(100) : C(165),
            light ? C(95) : C(179),
            light ? C(105) : C(167),
            green,
            light ? C(18) : Color.White,
            light ? C(245) : dark ? C(10) : C(24),
            light ? C(18) : Color.White,
            light ? C(210) : dark ? C(60) : C(77),
            light ? C(225) : dark ? C(26) : C(40),
            light ? C(30) : C(220),
            light ? C(115) : C(140),
            light ? C(228) : dark ? C(28) : C(42),
            light ? C(222) : dark ? C(36) : C(50),
            light ? C(190) : dark ? C(90) : C(114),
            light ? C(252) : dark ? C(20) : C(40),
            light ? C(232) : dark ? C(40) : C(62),
            light ? C(25) : C(235),
            light ? C(216) : dark ? C(42) : C(62) };
    }

    static Color[] CustomColors()
    {
        var p = Preset(0);
        string s;
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) s = k.GetValue("Colors") as string;
        if (s == null) return p;
        var parts = s.Split(',');
        for (int i = 0; i < p.Length && i < parts.Length; i++)
        {
            int v;
            if (int.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out v)) p[i] = Rgb(v);
        }
        return p;
    }

    static void SaveCustom()
    {
        var parts = new string[Pal.Length];
        for (int i = 0; i < Pal.Length; i++) parts[i] = (Pal[i].ToArgb() & 0xFFFFFF).ToString("X6");
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) k.SetValue("Colors", string.Join(",", parts));
    }

    static void SetTheme(int t)
    {
        theme = t < 0 || t > 3 ? 0 : t;
        Pal = theme == 3 ? CustomColors() : Preset(theme);
        UsePalette();
    }

    static void UsePalette()
    {
        Bg = Pal[0]; Fg = Pal[1]; ArtistGray = Pal[2]; Gray = Pal[3]; Dim = Pal[4]; Green = Pal[5];
        PlayBg = Pal[6]; PlayIcon = Pal[7]; Empty = Pal[10]; RowText = Pal[11]; Hint = Pal[12]; Hover = Pal[13];
        Rule = Pal[14]; Off = Pal[15]; MenuBg = Pal[16]; MenuHot = Pal[17]; MenuText = Pal[18];
        Edge = Pal[19].B << 16 | Pal[19].G << 8 | Pal[19].R;
        bool light = IsLight(Bg);
        Halo = light ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255);
        OffHot = Mix(Off, Fg, 0.2f);
        GreenHot = Mix(Green, Color.White, 0.2f);
        Knob = IsLight(Green) ? Color.Black : Color.White;
        foreach (var d in new IDisposable[] { EmptyBrush, PlayBrush, TrackPen, FillPen, FillHot }) if (d != null) d.Dispose();
        EmptyBrush = new SolidBrush(Empty);
        PlayBrush = new SolidBrush(PlayBg);
        TrackPen = BarPen(Pal[9]);
        FillPen = BarPen(Pal[8]);
        FillHot = BarPen(Green);
    }

    void ApplyTheme(int t)
    {
        SetTheme(t);
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) k.SetValue("Theme", theme);
        Repaint();
    }

    void SetColor(int role, Color c)
    {
        Pal[role] = c;
        theme = 3;
        UsePalette();
        SaveCustom();
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Spotify Mini")) k.SetValue("Theme", 3);
        Repaint();
    }

    void Repaint()
    {
        BackColor = Bg;
        sTitle.Recolor(Fg); sArtist.Recolor(ArtistGray);
        if (settingsUi != null && !settingsUi.IsDisposed) { settingsUi.BackColor = Bg; settingsUi.Invalidate(); }
        Invalidate();
    }
}
