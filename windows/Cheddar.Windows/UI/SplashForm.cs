using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Cheddar.Windows.UI;

/// <summary>
/// Animated splash (~1.9 s): fade-in, the icon fills with cheese and its holes pop, then the name and tagline slide in.
/// Waits for the first battery reading (at least ~1.5 s, at most ~2.2 s), then fades out. Click or Esc skips it.
/// </summary>
internal sealed class SplashForm : Form
{
    private const int FadeInMs = 320;
    private const int FadeOutMs = 360;
    private const int MinMs = 1500;
    private const int MaxMs = 2200;

    private readonly Theme _theme = Theme.Current();
    private readonly Func<bool> _ready;
    private readonly bool _reducedMotion = !Motion.Full;
    private readonly Stopwatch _clock = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 10 };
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
            Opacity = 1 - EaseInOut(p);
            if (p >= 1) Finish();
            Invalidate();
            return;
        }
        Opacity = EaseInOut(t / (float)(_reducedMotion ? 150 : FadeInMs));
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

    private static float EaseInOut(float x)
    {
        x = Clamp01(x);
        return x < 0.5f ? 4 * x * x * x : 1 - MathF.Pow(-2 * x + 2, 3) / 2;
    }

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
        var fill = EaseInOut((t - 150) / 1000f);
        CheddarArt.Draw(g, icon, fill, i => EaseOutBack((t - 600 - i * 80) / 360f));

        // 3. Name and tagline: fade + slide-up 8 px.
        var nameP = EaseOutCubic((t - 500) / 600f);
        var tagP = EaseOutCubic((t - 680) / 600f);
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
            using (var accent = new SolidBrush(_theme.Accent))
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
