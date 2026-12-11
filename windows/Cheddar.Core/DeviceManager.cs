using Cheddar.Core.Drivers;
using Cheddar.Core.Hid;

namespace Cheddar.Core;

/// <summary>Un dispositivo detectado (mouse, teclado…): el dispositivo físico (agrupado) y cómo leerlo.
/// Se llama <c>DetectedMouse</c> por historia; cubre cualquier <see cref="DeviceKind"/>.</summary>
public sealed class DetectedMouse
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Brand { get; init; }
    public required string DriverId { get; init; }
    public required DriverStatus Status { get; init; }
    /// <summary>"VID:PID" del dispositivo.</summary>
    public required string Identifier { get; init; }
    public HidDeviceInfo? Info { get; init; }
    public DeviceKind Kind { get; init; } = DeviceKind.Mouse;
    /// <summary>Dispositivo reconocido sin lectura de batería: enlace al issue donde ayudar.</summary>
    public string? HelpUrl { get; init; }
    public required Func<BatteryReading?> Reader { get; init; }

    public BatteryReading? Read() => Reader();

    /// <summary>Nombre a mostrar: el modelo identificado por el driver primero; si no, el del receptor.</summary>
    public string DisplayName(MouseState? state) => DisplayNameFor(state?.ModelName, Name);

    /// <summary>Estado efectivo: verificado si lo está el driver o el modelo leído.</summary>
    public DriverStatus EffectiveStatus(MouseState? state) => EffectiveStatusFor(Status, state?.Verified == true);

    public static string DisplayNameFor(string? model, string fallback) => string.IsNullOrEmpty(model) ? fallback : model;

    public static DriverStatus EffectiveStatusFor(DriverStatus driver, bool modelVerified) =>
        driver == DriverStatus.Verified || modelVerified ? DriverStatus.Verified : DriverStatus.Experimental;

    /// <summary>Línea de <c>--print</c> (siempre en inglés), igual que en macOS:
    /// <c>[Verified] Attack Shark X8 Plus (Attack Shark, 1D57:FA60): 100% · receiver: 2.4G Wireless Device</c>.</summary>
    /// <summary>Línea de <c>--print</c> para un dispositivo reconocido sin lectura de batería (ver <see cref="HelpUrl"/>).</summary>
    public string? CliUnsupportedLine =>
        HelpUrl is null ? null : $"[Needs data] {Name} ({Brand}, {Identifier}): battery not supported yet, help us at {HelpUrl}";

    public string CliLine(BatteryReading r)
    {
        var state = new MouseState { ModelName = r.DeviceName, Verified = r.Verified };
        var shown = DisplayName(state);
        var line = $"[{EffectiveStatus(state).Title()}] {shown} ({Brand}, {Identifier}): {r.Percent}%";
        if (Kind != DeviceKind.Mouse) line += $" · {Kind.CliTitle()}";
        if (r.Charging == true) line += " · charging";
        var product = Info?.Product;
        if (r.DeviceName is not null && !string.IsNullOrEmpty(product) && product != shown) line += $" · receiver: {product}";
        return line;
    }
}

/// <summary>
/// Detecta mouses compatibles, les asigna un driver y mantiene sus lecturas.
/// Thread-safe: <see cref="Detect"/> y <see cref="Refresh"/> se pueden llamar desde cualquier hilo.
/// </summary>
public sealed class DeviceManager
{
    private readonly object _lock = new();
    private IReadOnlyList<DetectedMouse> _mice = [];
    private readonly Dictionary<string, MouseState> _states = new();
    private int _refreshing;

    public bool IncludeExperimental { get; set; }

    /// <summary>Se invoca (en un hilo de fondo) después de cada lectura exitosa.</summary>
    public event Action<DetectedMouse, BatteryReading>? ReadingReceived;
    /// <summary>Se invoca (en un hilo de fondo) cuando cambian los mouses o sus estados.</summary>
    public event Action? Changed;

    public DeviceManager(bool includeExperimental) => IncludeExperimental = includeExperimental;

    public IReadOnlyList<DetectedMouse> Mice { get { lock (_lock) return _mice; } }

    public MouseState? State(string id) { lock (_lock) return _states.GetValueOrDefault(id); }

    /// <summary>Todas las colecciones HID conectadas (para <c>--list</c>).</summary>
    public static IReadOnlyList<HidDeviceInfo> AllDevices() => HidEnumerator.Enumerate();

    /// <summary>Detecta los dispositivos compatibles agrupando colecciones del mismo dispositivo físico.</summary>
    public IReadOnlyList<DetectedMouse> Detect() => Choose(AllDevices(), IncludeExperimental);

    private static string KeyOf(HidDeviceInfo info) => $"{info.VendorId:x4}:{info.ProductId:x4}:{info.ContainerKey}";

    /// <summary>
    /// Selección pura (testeable con colecciones simuladas), igual que en macOS: por dispositivo físico gana el driver
    /// de mayor prioridad del registro entre todas sus colecciones y, a igual driver, la primera colección.
    /// </summary>
    public static IReadOnlyList<DetectedMouse> Choose(IReadOnlyList<HidDeviceInfo> collections, bool includeExperimental)
    {
        var pairs = collections.GroupBy(KeyOf).ToDictionary(g => g.Key, g => g.Select(i => (i.UsagePage, i.Usage)).ToList());
        var best = new Dictionary<string, (int Rank, HidDeviceInfo Info, IBatteryDriver Driver)>();
        var order = new List<string>();
        foreach (var info in collections)
        {
            if (DriverRegistry.Match(info, includeExperimental) is not { } match) continue;
            var key = KeyOf(info);
            // La batería estándar solo cuenta en mouses y teclados (no en UPS ni otros "power devices").
            if (match.Driver is StandardHidBatteryDriver && DeviceKinds.Infer("", pairs[key]) is null) continue;
            if (best.TryGetValue(key, out var current) && current.Rank <= match.Rank) continue;
            if (!best.ContainsKey(key)) order.Add(key);
            best[key] = (match.Rank, info, match.Driver);
        }
        var result = order.Select(key =>
        {
            var (_, info, driver) = best[key];
            return new DetectedMouse
            {
                Id = $"{key}:{driver.Id}",
                Name = driver.ModelName(info) ?? (string.IsNullOrEmpty(info.Product) ? driver.DisplayName : info.Product),
                Brand = driver.BrandFor(info),
                DriverId = driver.Id,
                Status = driver.Status,
                Identifier = info.VidPid,
                Info = info,
                Kind = driver.Kind(info) ?? DeviceKinds.Infer(info.Product, pairs[key]) ?? DeviceKind.Mouse,
                HelpUrl = driver.HelpUrl,
                Reader = () => driver.Read(info),
            };
        });
        return result
            .OrderBy(m => m.Status == DriverStatus.Verified ? 0 : 1)
            .ThenBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Vuelve a detectar; si cambió la lista, lee la batería de todos.</summary>
    public void Rebuild()
    {
        var detected = Detect();
        bool changed;
        lock (_lock)
        {
            changed = !detected.Select(m => m.Id).ToHashSet().SetEquals(_mice.Select(m => m.Id));
            _mice = detected;
            foreach (var key in _states.Keys.Where(k => detected.All(m => m.Id != k)).ToList()) _states.Remove(key);
        }
        Changed?.Invoke();
        if (changed) Refresh();
    }

    /// <summary>Consulta la batería de todos los mouses (bloquea; llamar en segundo plano).</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref _refreshing, 1) == 1) return;
        try
        {
            foreach (var mouse in Mice)
            {
                BatteryReading? reading;
                try { reading = mouse.Read(); }
                catch { reading = null; }
                Apply(mouse, reading);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
            Changed?.Invoke();
        }
    }

    private void Apply(DetectedMouse mouse, BatteryReading? reading)
    {
        lock (_lock)
        {
            if (_mice.All(m => m.Id != mouse.Id)) return;
            var state = _states.GetValueOrDefault(mouse.Id) ?? new MouseState();
            if (reading is not null)
            {
                state.Percent = reading.Percent;
                state.Charging = reading.Charging;
                state.ModelName = reading.DeviceName ?? state.ModelName;
                state.Verified = reading.Verified;
                state.Updated = DateTime.Now;
                state.Stale = false;
            }
            else
            {
                state.Stale = state.Percent is not null;
            }
            _states[mouse.Id] = state;
        }
        if (reading is not null) ReadingReceived?.Invoke(mouse, reading);
    }

    /// <summary>El mouse principal: el elegido, o el de menor batería; si no hay lecturas, el primero verificado.</summary>
    public DetectedMouse? PrimaryMouse(string? preferredId)
    {
        lock (_lock)
        {
            if (!string.IsNullOrEmpty(preferredId) && _mice.FirstOrDefault(m => m.Id == preferredId) is { } chosen) return chosen;
            var lowest = _mice
                .Where(m => _states.GetValueOrDefault(m.Id)?.Percent is not null)
                .MinBy(m => _states[m.Id].Percent);
            return lowest ?? _mice.FirstOrDefault(m => m.Status == DriverStatus.Verified) ?? _mice.FirstOrDefault();
        }
    }
}
