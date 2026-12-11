using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Cheddar.Windows.UI;

/// <summary>
/// Cheddar's app icon drawn with GDI+ (same geometry as <c>scripts/make-icon.swift</c>): a dark squircle with a mouse
/// filled with cheddar cheese. <paramref name="fill"/> and the hole scales allow the splash animation.
/// </summary>
internal static class CheddarArt
{
    private static readonly Color CheeseTop = Color.FromArgb(0xFF, 0xC8, 0x3D);
    private static readonly Color CheeseBottom = Color.FromArgb(0xFF, 0xB0, 0x20);
    private static readonly Color HoleColor = Color.FromArgb(140, 0xD9, 0x80, 0x14);
    private static readonly Color Outline = Color.FromArgb(0xEB, 0xEB, 0xEB);

    /// <summary>Holes as (x, y from the bottom, radius) relative to the cheese level, like the macOS icon.</summary>
    public static readonly (float X, float Y, float R)[] Holes = [(0.30f, 0.62f, 0.11f), (0.66f, 0.36f, 0.14f), (0.40f, 0.20f, 0.07f), (0.78f, 0.74f, 0.06f)];

    public static Bitmap Render(int size)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        Draw(g, new RectangleF(0, 0, size, size), 1f, _ => 1f);
        return bitmap;
    }

    /// <param name="bounds">Square area of the 1024-unit icon canvas.</param>
    /// <param name="fill">Cheese level 0…1 (1 = the icon's level).</param>
    /// <param name="holeScale">Scale 0…1 (may overshoot) of each hole.</param>
    public static void Draw(Graphics g, RectangleF bounds, float fill, Func<int, float> holeScale)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var u = bounds.Width / 1024f;
        float X(float v) => bounds.X + v * u;
        float Y(float v) => bounds.Y + v * u;

        // Squircle background with a vertical gradient and a subtle top gloss.
        var bg = new RectangleF(X(100), Y(100), 824 * u, 824 * u);
        using (var squircle = Px.Rounded(bg, 185 * u))
        {
            using (var gradient = new LinearGradientBrush(bg, Color.FromArgb(0x33, 0x38, 0x45), Color.FromArgb(0x0F, 0x12, 0x17), LinearGradientMode.Vertical))
                g.FillPath(gradient, squircle);
            var top = new RectangleF(bg.X, bg.Y, bg.Width, bg.Height / 2);
            var state = g.Save();
            g.SetClip(squircle);
            using (var gloss = new LinearGradientBrush(new RectangleF(top.X, top.Y - 1, top.Width, top.Height + 2), Color.FromArgb(26, Color.White), Color.FromArgb(0, Color.White), LinearGradientMode.Vertical))
                g.FillRectangle(gloss, top);
            g.Restore(state);
        }

        // Mouse outline and wheel.
        var mw = 330 * u;
        var mh = 520 * u;
        var mouse = new RectangleF(bounds.X + (bounds.Width - mw) / 2, bounds.Y + (bounds.Height - mh) / 2 + 10 * u, mw, mh);
        using (var body = Px.Rounded(mouse, mw / 2))
        using (var pen = new Pen(Outline, 34 * u))
            g.DrawPath(pen, body);
        using (var wheel = Px.Rounded(new RectangleF(bounds.X + bounds.Width / 2 - 17 * u, mouse.Y + 85 * u, 34 * u, 90 * u), 17 * u))
        using (var wheelBrush = new SolidBrush(Outline))
            g.FillPath(wheelBrush, wheel);

        // Cheese: fills the inside of the mouse from the bottom.
        if (fill <= 0) return;
        var inner = RectangleF.Inflate(mouse, -62 * u, -62 * u);
        var full = new RectangleF(inner.X, inner.Bottom - inner.Height * 0.55f, inner.Width, inner.Height * 0.55f);
        var levelHeight = full.Height * Math.Clamp(fill, 0f, 1.05f);
        var level = new RectangleF(inner.X, inner.Bottom - levelHeight, inner.Width, levelHeight);
        var saved = g.Save();
        using (var clip = Px.Rounded(inner, inner.Width / 2))
        {
            g.SetClip(clip);
            g.IntersectClip(level);
            using (var cheese = new LinearGradientBrush(new RectangleF(full.X, full.Y - 1, full.Width, full.Height + 2), CheeseTop, CheeseBottom, LinearGradientMode.Vertical))
                g.FillRectangle(cheese, full);
            using var holeBrush = new SolidBrush(HoleColor);
            for (var i = 0; i < Holes.Length; i++)
            {
                var scale = holeScale(i);
                if (scale <= 0) continue;
                var h = Holes[i];
                var r = h.R * inner.Width * scale;
                var cx = full.X + h.X * full.Width;
                var cy = full.Bottom - h.Y * full.Height;
                g.FillEllipse(holeBrush, cx - r, cy - r, r * 2, r * 2);
            }
        }
        g.Restore(saved);
    }
}

/// <summary>
/// Animated splash (~1.6 s): fade-in, the icon fills with cheese and its holes pop, then the name and tagline slide in.
/// Waits for the first battery reading (at least ~1.2 s, at most ~2 s), then fades out. Click or Esc skips it.
/// </summary>
internal sealed class SplashForm : Form
{
    private const int FadeInMs = 200;
    private const int FadeOutMs = 250;
    private const int MinMs = 1200;
    private const int MaxMs = 2000;

    private readonly Theme _theme = Theme.Current();
    private readonly Func<bool> _ready;
    private readonly bool _reducedMotion = !ClientAreaAnimation();
    private readonly Stopwatch _clock = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly string _tagline = L.T("Your mouse's battery, always in sight");
    private long _fadeOutStart = -1;
    private bool _finished;
    private bool _highResolution;

    /// <summary>Raised when the fade-out starts: the main window can appear underneath.</summary>
    public event Action? Revealing;

    public SplashForm(Func<bool> ready)
    {
        _ready = ready;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        KeyPreview = true;
        // No title: the CI smoke test waits for the main window titled "Cheddar".
        Text = "";
        AccessibleName = "Cheddar";
        BackColor = _theme.Card;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Size = new Size(this.S(360), this.S(260));
        Opacity = 0;
        Cursor = Cursors.AppStarting;
        _timer.Tick += (_, _) => Step();
        MouseClick += (_, _) => Skip();
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space) Skip(); };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int CS_DROPSHADOW = 0x00020000;
            var cp = base.CreateParams;
            cp.ClassStyle |= CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Environment.OSVersion.Version.Build >= 22000)
        {
            // Windows 11: rounded corners and shadow from DWM.
            var round = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
        else
        {
            using var path = Px.Rounded(new RectangleF(0, 0, Width, Height), this.Sf(12));
            Region = new Region(path);
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _highResolution = timeBeginPeriod(1) == 0;
        _clock.Start();
        _timer.Start();
        Activate();
    }

    private void Skip()
    {
        if (_fadeOutStart < 0) StartFadeOut(fast: true);
    }

    private int _fadeOutMs = FadeOutMs;

    private void StartFadeOut(bool fast = false)
    {
        _fadeOutStart = _clock.ElapsedMilliseconds;
        _fadeOutMs = fast || _reducedMotion ? 150 : FadeOutMs;
        Revealing?.Invoke();
        TopMost = true;
        BringToFront();
    }

    private void Step()
    {
        var t = _clock.ElapsedMilliseconds;
        if (_fadeOutStart >= 0)
        {
            var p = Math.Clamp((t - _fadeOutStart) / (float)_fadeOutMs, 0f, 1f);
            Opacity = 1 - p;
            if (p >= 1) Finish();
            Invalidate();
            return;
        }
        Opacity = Math.Clamp(t / (float)(_reducedMotion ? 150 : FadeInMs), 0f, 1f);
        var min = _reducedMotion ? 600 : MinMs;
        if ((t >= min && _ready()) || t >= MaxMs) StartFadeOut();
        Invalidate();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        _timer.Stop();
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Dispose();
        if (_highResolution) timeEndPeriod(1);
        if (_fadeOutStart < 0) Revealing?.Invoke();
        base.OnFormClosed(e);
    }

    private static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);
    private static float EaseOutCubic(float x) => 1 - MathF.Pow(1 - Clamp01(x), 3);

    private static float EaseOutBack(float x)
    {
        x = Clamp01(x);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1;
        return 1 + c3 * MathF.Pow(x - 1, 3) + c1 * MathF.Pow(x - 1, 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_theme.Card);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float t = _reducedMotion ? 10_000 : _clock.ElapsedMilliseconds;

        // Thin border (Windows 10 has no DWM border for borderless windows).
        using (var border = new Pen(_theme.CardBorder))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        // 1. Slight scale-up of the whole content during the fade-in.
        var scale = 0.96f + 0.04f * EaseOutCubic(t / FadeInMs);
        var state = g.Save();
        g.TranslateTransform(Width / 2f, Height / 2f);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-Width / 2f, -Height / 2f);

        // 2. Icon: cheese fills from the bottom (easeOutCubic), then the holes pop one after another.
        var iconSize = this.Sf(112);
        var icon = new RectangleF((Width - iconSize) / 2, this.Sf(28), iconSize, iconSize);
        var fill = EaseOutCubic((t - 150) / 750f);
        CheddarArt.Draw(g, icon, fill, i => EaseOutBack((t - 520 - i * 90) / 220f));

        // 3. Name and tagline: fade + slide-up 8 px.
        var nameP = EaseOutCubic((t - 650) / 400f);
        var tagP = EaseOutCubic((t - 800) / 400f);
        using (var nameFont = Theme.Semibold(20f))
            DrawCentered(g, "Cheddar", nameFont, _theme.Text, icon.Bottom + this.Sf(10) + this.Sf(8) * (1 - nameP), nameP);
        using (var tagFont = Theme.Ui(10f))
            DrawCentered(g, _tagline, tagFont, _theme.Muted, icon.Bottom + this.Sf(46) + this.Sf(8) * (1 - tagP), tagP);
        g.Restore(state);

        // 4. Indeterminate bar while the first reading is still running.
        if (!_ready() && _clock.ElapsedMilliseconds > 700 && _fadeOutStart < 0)
        {
            var barWidth = this.Sf(120);
            var track = new RectangleF((Width - barWidth) / 2, Height - this.Sf(20), barWidth, this.Sf(3));
            using (var trackPath = Px.Rounded(track, track.Height / 2))
            using (var trackBrush = new SolidBrush(_theme.Track))
                g.FillPath(trackBrush, trackPath);
            var phase = _clock.ElapsedMilliseconds % 1100 / 1100f;
            var segment = barWidth * 0.35f;
            var x = track.X - segment + (barWidth + segment) * phase;
            var state2 = g.Save();
            g.SetClip(track);
            using (var seg = Px.Rounded(new RectangleF(x, track.Y, segment, track.Height), track.Height / 2))
            using (var accent = new SolidBrush(Theme.Accent))
                g.FillPath(accent, seg);
            g.Restore(state2);
        }
    }

    private void DrawCentered(Graphics g, string text, Font font, Color color, float y, float alpha)
    {
        if (alpha <= 0) return;
        using var brush = new SolidBrush(Color.FromArgb((int)(255 * Clamp01(alpha)), color));
        using var format = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, font, brush, new RectangleF(this.Sf(12), y, Width - this.Sf(24), font.GetHeight(g) + 4), format);
    }

    // ---- Native ----

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

    /// <summary>"Show animations in Windows" (Settings → Accessibility → Visual effects). Off = reduced motion.</summary>
    public static bool ClientAreaAnimation()
    {
        try
        {
            var enabled = true;
            return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref enabled, 0) || enabled;
        }
        catch
        {
            return true;
        }
    }
}
