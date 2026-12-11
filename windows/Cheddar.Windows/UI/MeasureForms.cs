using Cheddar.Core.Measurement;

namespace Cheddar.Windows.UI;

/// <summary>Medir DPI: el usuario desliza el mouse una distancia conocida junto a una regla.</summary>
internal sealed class MeasureDpiForm : Form
{
    private const int W = 440;
    private readonly RawMouseMonitor _monitor = new();
    private readonly ComboBox _mouse = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly ComboBox _distance = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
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
        FormKit.Setup(this, "Medir DPI — Cheddar", W + 40);
        KeyPreview = true;
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title("Medir DPI"));
        column.Controls.Add(FormKit.Text(
            "1. Pon una regla junto al mouse.  2. Pulsa Empezar.  3. Desliza el mouse en línea recta la distancia elegida.  " +
            "4. Pulsa Terminar (o Enter). Haz 3 mediciones para un promedio fiable.", W));

        _mice = RawMouseMonitor.AvailableMice();
        _mouse.Items.Add("El mouse que se mueva");
        foreach (var m in _mice) _mouse.Items.Add($"{(m.VendorId == 0 ? "Mouse" : m.VidPid)}  ·  {Shorten(m.Name)}");
        _mouse.SelectedIndex = 0;
        column.Controls.Add(FormKit.Row(FormKit.Inline("Mouse:"), _mouse));

        foreach (var d in Distances) _distance.Items.Add(d.Text);
        _distance.SelectedIndex = 1;
        column.Controls.Add(FormKit.Row(FormKit.Inline("Distancia:"), _distance));

        _start = FormKit.Button("Empezar", (_, _) => Toggle());
        column.Controls.Add(FormKit.Row(_start, FormKit.Button("Borrar mediciones", (_, _) => { _measurements.Clear(); ShowResult(null); })));
        column.Controls.Add(_live);
        column.Controls.Add(_result);
        column.Controls.Add(_detail);
        column.Controls.Add(FormKit.Text(
            "Solo mide: no cambia el DPI del mouse. Mantén el mouse recto; el angle snapping o el motion sync pueden variar ±3 %.", W, muted: true));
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
            _start.Text = "Terminar";
            _mouse.Enabled = _distance.Enabled = false;
            _live.Text = "Midiendo… desliza el mouse y pulsa Terminar.";
            return;
        }
        _tick.Stop();
        var (x, y) = _monitor.Sums(SelectedDevice);
        _monitor.Stop();
        _start.Text = "Empezar";
        _mouse.Enabled = _distance.Enabled = true;
        var d = Distances[_distance.SelectedIndex];
        var dpi = DpiMath.Dpi(DpiMath.DominantCounts(x, y), d.Value, d.Unit);
        _live.Text = $"Cuentas: X = {x}, Y = {y}";
        if (dpi is { } value) _measurements.Add(value);
        ShowResult(dpi);
    }

    private void UpdateLive()
    {
        var (x, y) = _monitor.Sums(SelectedDevice);
        _live.Text = $"Midiendo…  X = {x}   Y = {y}";
    }

    private void ShowResult(double? last)
    {
        if (_measurements.Count == 0)
        {
            _result.Text = last is null && _live.Text.StartsWith("Cuentas") ? "Sin movimiento" : "— DPI";
            _detail.Text = "";
            return;
        }
        var avg = DpiMath.Average(_measurements) ?? 0;
        _result.Text = $"≈ {DpiMath.Rounded(avg)} DPI";
        var detail = $"Última: {last ?? _measurements[^1]:0} DPI · Mediciones: {_measurements.Count} · Promedio exacto: {avg:0}";
        if (DpiMath.Spread(_measurements) is > 0.05) detail += "\n⚠ Las mediciones difieren más de 5 %: repite con un movimiento más recto.";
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
        FormKit.Setup(this, "Medir polling rate — Cheddar", W + 40);
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title("Medir polling rate"));
        column.Controls.Add(FormKit.Text("Cuántas veces por segundo el mouse le informa su posición al PC. Pulsa Empezar y mueve el mouse en círculos rápidos durante 3 segundos.", W));
        _start = FormKit.Button("Empezar", (_, _) => Begin());
        column.Controls.Add(_start);
        column.Controls.Add(_status);
        column.Controls.Add(_result);
        column.Controls.Add(_detail);
        column.Controls.Add(FormKit.Text(
            "Es una estimación: Windows entrega los reports con algo de retraso. En inalámbrico muchos mouses se limitan a 1000 Hz. Solo mide, no cambia nada.", W, muted: true));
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
        _status.Text = $"Mueve el mouse en círculos…  {_remaining}";
        _tick.Start();
    }

    private void Tick()
    {
        _remaining--;
        if (_remaining > 0)
        {
            _status.Text = $"Mueve el mouse en círculos…  {_remaining}";
            return;
        }
        _tick.Stop();
        var times = _monitor.Timestamps();
        _monitor.Stop();
        _start.Enabled = true;
        _start.Text = "Repetir";
        var result = PollingMath.Analyze(times);
        if (result is null)
        {
            _status.Text = "No se recibió suficiente movimiento. Repite moviendo el mouse sin parar.";
            _result.Text = "— Hz";
            _detail.Text = "";
            return;
        }
        _status.Text = "Listo.";
        _result.Text = $"≈ {result.Nearest} Hz";
        _detail.Text = $"Promedio {result.Average:0} Hz · pico {result.Peak:0} Hz · {result.Samples} reports";
    }
}
