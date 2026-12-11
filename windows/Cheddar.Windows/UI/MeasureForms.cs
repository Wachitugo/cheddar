using Cheddar.Core.Measurement;

namespace Cheddar.Windows.UI;

/// <summary>Medir DPI: el usuario desliza el mouse una distancia conocida junto a una regla.</summary>
internal sealed class MeasureDpiForm : Form
{
    private const int W = 440;
    private readonly RawMouseMonitor _monitor = new();
    private readonly ComboBox _mouse = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly ComboBox _distance = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    private bool _hasCounts;
    private readonly Label _live = new() { AutoSize = true, Font = new Font("Segoe UI", 11f), Margin = new Padding(0, 8, 0, 4) };
    private readonly Label _result = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 22f), Margin = new Padding(0, 4, 0, 0) };
    private readonly Label _detail = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(W, 0) };
    private readonly Button _start;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 100 };
    private readonly List<double> _measurements = [];
    private IReadOnlyList<RawMouse> _mice = [];

    private static readonly (double Value, DistanceUnit Unit, string Text)[] Distances =
    [
        (5, DistanceUnit.Centimeters, "5 cm"), (10, DistanceUnit.Centimeters, "10 cm"), (15, DistanceUnit.Centimeters, "15 cm"),
        (2, DistanceUnit.Inches, "2 in"), (4, DistanceUnit.Inches, "4 in"), (6, DistanceUnit.Inches, "6 in"),
    ];

    public MeasureDpiForm()
    {
        FormKit.Setup(this, L.T("Measure DPI — Cheddar"), W + 40);
        KeyPreview = true;
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title(L.T("Measure DPI")));
        column.Controls.Add(FormKit.Text(
            L.T("1. Place a ruler next to the mouse.  2. Press Start.  3. Slide the mouse in a straight line for the chosen distance.  4. Press Finish (or Enter). Take 3 measurements for a reliable average."), W));

        _mice = RawMouseMonitor.AvailableMice();
        _mouse.Items.Add(L.T("Whichever mouse moves"));
        foreach (var m in _mice) _mouse.Items.Add($"{(m.VendorId == 0 ? L.T("Mouse") : m.VidPid)}  ·  {Shorten(m.Name)}");
        _mouse.SelectedIndex = 0;
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Mouse:")), _mouse));

        foreach (var d in Distances) _distance.Items.Add(d.Text);
        _distance.SelectedIndex = 1;
        column.Controls.Add(FormKit.Row(FormKit.Inline(L.T("Distance:")), _distance));

        _start = FormKit.Button(L.T("Start"), (_, _) => Toggle());
        column.Controls.Add(FormKit.Row(_start, FormKit.Button(L.T("Clear measurements"), (_, _) => { _measurements.Clear(); ShowResult(null); })));
        column.Controls.Add(_live);
        column.Controls.Add(_result);
        column.Controls.Add(_detail);
        column.Controls.Add(FormKit.Text(
            L.T("Only measures: it doesn't change the mouse's DPI. Keep the mouse straight; angle snapping or motion sync can vary the result by ±3 %."), W, muted: true));
        Controls.Add(column);

        _tick.Tick += (_, _) => UpdateLive();
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.Enter or Keys.Space) { Toggle(); e.Handled = true; e.SuppressKeyPress = true; }
        };
        FormClosed += (_, _) => { _tick.Dispose(); _monitor.Dispose(); };
        ShowResult(null);
    }

    private static string Shorten(string name) => name.Length > 38 ? "…" + name[^37..] : name;

    private IntPtr? SelectedDevice => _mouse.SelectedIndex > 0 ? _mice[_mouse.SelectedIndex - 1].Handle : null;

    private void Toggle()
    {
        if (!_monitor.IsRunning)
        {
            _monitor.Start();
            _tick.Start();
            _start.Text = L.T("Finish");
            _mouse.Enabled = _distance.Enabled = false;
            _live.Text = L.T("Measuring… slide the mouse and press Finish.");
            return;
        }
        _tick.Stop();
        var (x, y) = _monitor.Sums(SelectedDevice);
        _monitor.Stop();
        _start.Text = L.T("Start");
        _mouse.Enabled = _distance.Enabled = true;
        var d = Distances[_distance.SelectedIndex];
        var dpi = DpiMath.Dpi(DpiMath.DominantCounts(x, y), d.Value, d.Unit);
        _live.Text = L.T("Counts: X = {0}, Y = {1}", x, y);
        _hasCounts = true;
        if (dpi is { } value) _measurements.Add(value);
        ShowResult(dpi);
    }

    private void UpdateLive()
    {
        var (x, y) = _monitor.Sums(SelectedDevice);
        _live.Text = L.T("Measuring…  X = {0}   Y = {1}", x, y);
    }

    private void ShowResult(double? last)
    {
        if (_measurements.Count == 0)
        {
            _result.Text = last is null && _hasCounts ? L.T("No movement") : "— DPI";
            _detail.Text = "";
            return;
        }
        var avg = DpiMath.Average(_measurements) ?? 0;
        _result.Text = $"≈ {DpiMath.Rounded(avg)} DPI";
        var detail = L.T("Last: {0} DPI · Measurements: {1} · Exact average: {2}", (last ?? _measurements[^1]).ToString("0"), _measurements.Count, avg.ToString("0"));
        if (DpiMath.Spread(_measurements) is > 0.05) detail += "\n" + L.T("⚠ Measurements differ by more than 5 %: repeat with a straighter movement.");
        _detail.Text = detail;
    }
}

/// <summary>Medir polling rate: el usuario mueve el mouse en círculos durante 3 s.</summary>
internal sealed class MeasurePollingForm : Form
{
    private const int W = 420;
    private const int Seconds = 3;
    private readonly RawMouseMonitor _monitor = new();
    private readonly Label _status = new() { AutoSize = true, Font = new Font("Segoe UI", 11f), Margin = new Padding(0, 8, 0, 4) };
    private readonly Label _result = new() { AutoSize = true, Font = new Font("Segoe UI Semibold", 22f) };
    private readonly Label _detail = new() { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(W, 0) };
    private readonly Button _start;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    private int _remaining;

    public MeasurePollingForm()
    {
        FormKit.Setup(this, L.T("Measure polling rate — Cheddar"), W + 40);
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title(L.T("Measure polling rate")));
        column.Controls.Add(FormKit.Text(L.T("How many times per second the mouse reports its position to the PC. Press Start and move the mouse in fast circles for 3 seconds."), W));
        _start = FormKit.Button(L.T("Start"), (_, _) => Begin());
        column.Controls.Add(_start);
        column.Controls.Add(_status);
        column.Controls.Add(_result);
        column.Controls.Add(_detail);
        column.Controls.Add(FormKit.Text(
            L.T("It's an estimate: Windows delivers reports with some delay. Many wireless mice are limited to 1000 Hz. Only measures; it changes nothing."), W, muted: true));
        Controls.Add(column);
        _tick.Tick += (_, _) => Tick();
        FormClosed += (_, _) => { _tick.Dispose(); _monitor.Dispose(); };
        _result.Text = "— Hz";
    }

    private void Begin()
    {
        _monitor.Start();
        _remaining = Seconds;
        _start.Enabled = false;
        _status.Text = L.T("Move the mouse in circles…  {0}", _remaining);
        _tick.Start();
    }

    private void Tick()
    {
        _remaining--;
        if (_remaining > 0)
        {
            _status.Text = L.T("Move the mouse in circles…  {0}", _remaining);
            return;
        }
        _tick.Stop();
        var times = _monitor.Timestamps();
        _monitor.Stop();
        _start.Enabled = true;
        _start.Text = L.T("Repeat");
        var result = PollingMath.Analyze(times);
        if (result is null)
        {
            _status.Text = L.T("Not enough movement was received. Repeat while moving the mouse continuously.");
            _result.Text = "— Hz";
            _detail.Text = "";
            return;
        }
        _status.Text = L.T("Done.");
        _result.Text = $"≈ {result.Nearest} Hz";
        _detail.Text = L.T("Average {0} Hz · peak {1} Hz · {2} reports", result.Average.ToString("0"), result.Peak.ToString("0"), result.Samples);
    }
}
