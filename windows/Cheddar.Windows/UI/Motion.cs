using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Cheddar.Windows.UI;

/// <summary>
/// A value that glides to its target (fast start, soft landing) and repaints its control on the way. Changing the
/// target halfway continues from where it is.
/// </summary>
internal sealed class Motion
{
    /// <summary>0 = like Windows, 1 = always, 2 = never (Preferences → General).</summary>
    public static int Mode { get; set; }

    private static readonly bool WindowsAnimates = SplashForm.ClientAreaAnimation();

    /// <summary>Things may slide, grow and fill.</summary>
    public static bool Full => Mode == 1 || (Mode == 0 && WindowsAnimates);

    /// <summary>Colors may fade and pages dissolve: nothing moves, so it stays with "Show animations in Windows" off.</summary>
    public static bool Fades => Mode != 2;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    // One of each per thread: the taskbar widget runs on its own.
    [ThreadStatic] private static List<Motion>? _active;
    [ThreadStatic] private static System.Windows.Forms.Timer? _timer;
    private static List<Motion> Active => _active ??= [];

    private readonly Control _owner;
    private readonly Action _changed;
    private readonly int _ms;
    private readonly bool _moves;
    private float _from;
    private float _target;
    private double _start;

    public float Value { get; private set; }
    public bool Running => Active.Contains(this);

    /// <param name="moves">It moves or resizes something, instead of only changing colors.</param>
    public Motion(Control owner, int ms, float value = 0, Action? changed = null, bool moves = false)
    {
        _owner = owner;
        _ms = ms;
        _moves = moves;
        _changed = changed ?? owner.Invalidate;
        Value = _target = value;
    }

    public void To(float target, int delay = 0)
    {
        if (target == _target) return;
        _target = target;
        if (!(_moves ? Full : Fades) || !_owner.IsHandleCreated)
        {
            Jump(target);
            return;
        }
        _from = Value;
        _start = Clock.Elapsed.TotalMilliseconds + delay;
        if (Running) return;
        Active.Add(this);
        Run();
    }

    public void Jump(float value)
    {
        Value = _target = value;
        Active.Remove(this);
        if (!_owner.IsDisposed) _changed();
    }

    private static void Run()
    {
        if (_timer is null)
        {
            _timer = new System.Windows.Forms.Timer { Interval = 10 };
            _timer.Tick += (_, _) => Tick();
        }
        if (_timer.Enabled) return;
        // Windows rounds timers to 15.6 ms otherwise: uneven frames.
        timeBeginPeriod(1);
        _timer.Start();
    }

    private static void Tick()
    {
        var now = Clock.Elapsed.TotalMilliseconds;
        foreach (var motion in Active.ToArray())
        {
            if (motion._owner.IsDisposed)
            {
                Active.Remove(motion);
                continue;
            }
            var t = (float)Math.Clamp((now - motion._start) / motion._ms, 0, 1);
            motion.Value = t >= 1 ? motion._target : motion._from + (motion._target - motion._from) * (1 - MathF.Pow(1 - t, 3));
            if (t >= 1) Active.Remove(motion);
            motion._changed();
        }
        if (Active.Count > 0) return;
        _timer!.Stop();
        timeEndPeriod(1);
    }

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);
}

/// <summary>
/// Covers part of the window with a picture of how it looked, and dissolves it into how it looks now: one
/// double-buffered surface instead of dozens of controls appearing one by one.
/// </summary>
internal sealed class Dissolve : Control
{
    private readonly Bitmap _before;
    private readonly int _rise;
    private Bitmap? _after;
    private Motion? _motion;

    private Dissolve(Control parent, Rectangle area, int rise)
    {
        _rise = rise;
        _before = Picture(parent, area);
        TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        SetStyle(ControlStyles.Selectable, false);
        Bounds = area;
        parent.Controls.Add(this);
        BringToFront();
        Update();
    }

    /// <param name="area">Part of <paramref name="parent"/> that changes.</param>
    /// <param name="change">Changes the controls below; nobody sees it halfway.</param>
    /// <param name="rise">Pixels the new content goes up while it appears.</param>
    public static void Play(Control parent, Rectangle area, int ms, int rise, Action change)
    {
        if (!Motion.Fades || !parent.Visible || !parent.IsHandleCreated || area.Width <= 0 || area.Height <= 0)
        {
            change();
            return;
        }
        foreach (var old in parent.Controls.OfType<Dissolve>().ToList()) old.Dispose();
        var cover = new Dissolve(parent, area, Motion.Full ? rise : 0);
        try
        {
            change();
        }
        catch
        {
            cover.Dispose();
            throw;
        }
        cover.Start(parent, ms);
    }

    private void Start(Control parent, int ms)
    {
        BringToFront();
        _after = Picture(parent, Bounds);
        _motion = new Motion(this, ms, 0, () =>
        {
            if (_motion is { Value: >= 1 }) Dispose();
            else Invalidate();
        });
        _motion.To(1);
    }

    /// <summary>Draws the controls of an area, without this cover.</summary>
    private static Bitmap Picture(Control parent, Rectangle area)
    {
        var picture = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(picture);
        g.Clear(parent.BackColor);
        foreach (var child in parent.Controls.Cast<Control>().Reverse())
        {
            if (child is Dissolve || !child.Visible || !child.Bounds.IntersectsWith(area) || child.Width <= 0 || child.Height <= 0) continue;
            using var part = new Bitmap(child.Width, child.Height, PixelFormat.Format32bppPArgb);
            child.DrawToBitmap(part, new Rectangle(Point.Empty, child.Size));
            g.DrawImageUnscaled(part, child.Left - area.Left, child.Top - area.Top);
        }
        return picture;
    }

    /// <summary>A click during the animation ends it.</summary>
    protected override void OnMouseDown(MouseEventArgs e) => Dispose();

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(_before, 0, 0);
        if (_after is null || _motion is null) return;
        var t = _motion.Value;
        // The old content is gone by the middle: two texts on top of each other can't be read.
        using (var back = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, t * 2)), Parent?.BackColor ?? BackColor)))
            g.FillRectangle(back, ClientRectangle);
        using var fade = new ImageAttributes();
        fade.SetColorMatrix(new ColorMatrix { Matrix33 = t });
        var y = (int)Math.Round(_rise * (1 - t));
        g.DrawImage(_after, new Rectangle(0, y, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, fade);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _before.Dispose();
        _after?.Dispose();
        _after = null;
    }
}
