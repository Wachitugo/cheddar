using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Cheddar.Core.Measurement;

/// <summary>Un mouse visto por Raw Input.</summary>
public sealed record RawMouse(IntPtr Handle, string Name, int VendorId, int ProductId)
{
    public string VidPid => VendorId == 0 ? "—" : $"{VendorId:X4}:{ProductId:X4}";
}

/// <summary>
/// Cuenta el movimiento crudo del sensor (sin la aceleración de Windows) y los instantes de llegada de cada
/// report, por dispositivo, usando Raw Input (<c>RegisterRawInputDevices</c> + <c>WM_INPUT</c>, con
/// <c>RIDEV_INPUTSINK</c> para recibir datos aunque la ventana no tenga el foco).
/// </summary>
/// <remarks>Usa una ventana "message-only" en su propio hilo: sirve igual en la app de bandeja y en la consola. No pide permisos.</remarks>
public sealed partial class RawMouseMonitor : IDisposable
{
    private readonly object _lock = new();
    private readonly Dictionary<IntPtr, Counter> _counters = new();
    private Thread? _thread;
    private IntPtr _hwnd;
    private WndProc? _wndProc; // referencia viva para el GC
    private readonly ManualResetEventSlim _ready = new();
    private readonly Stopwatch _clock = new();

    private sealed class Counter
    {
        public long X, Y;
        public readonly List<double> Times = new(16384);
    }

    public bool IsRunning => _thread is not null;

    /// <summary>Mouses conectados según Raw Input (incluye touchpads de portátiles).</summary>
    public static IReadOnlyList<RawMouse> AvailableMice()
    {
        uint count = 0;
        var size = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        if (GetRawInputDeviceList(IntPtr.Zero, ref count, size) != 0 || count == 0) return [];
        var buffer = Marshal.AllocHGlobal((int)(count * size));
        try
        {
            var n = GetRawInputDeviceList(buffer, ref count, size);
            if (n == uint.MaxValue) return [];
            var result = new List<RawMouse>();
            for (var i = 0; i < n; i++)
            {
                var entry = Marshal.PtrToStructure<RAWINPUTDEVICELIST>(buffer + i * (int)size);
                if (entry.dwType != RIM_TYPEMOUSE) continue;
                var name = DeviceName(entry.hDevice);
                var (vid, pid) = ParseVidPid(name);
                result.Add(new RawMouse(entry.hDevice, name, vid, pid));
            }
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Extrae VID y PID de una ruta de dispositivo (<c>…VID_3151&amp;PID_402D…</c>).</summary>
    public static (int Vid, int Pid) ParseVidPid(string path)
    {
        var match = VidPidRegex().Match(path);
        if (!match.Success) return (0, 0);
        return (Convert.ToInt32(match.Groups[1].Value, 16), Convert.ToInt32(match.Groups[2].Value, 16));
    }

    [GeneratedRegex(@"VID_([0-9A-F]{4}).*?PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex VidPidRegex();

    public void Start()
    {
        if (_thread is not null) return;
        Reset();
        _ready.Reset();
        _clock.Restart();
        _thread = new Thread(MessageLoop) { IsBackground = true, Name = "Cheddar Raw Input" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(3));
    }

    public void Stop()
    {
        if (_thread is null) return;
        if (_hwnd != IntPtr.Zero) PostMessage(_hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        _hwnd = IntPtr.Zero;
    }

    public void Reset()
    {
        lock (_lock) _counters.Clear();
    }

    public void Dispose() => Stop();

    /// <summary>Suma de movimiento (X, Y). <paramref name="device"/> <c>null</c> = el dispositivo con más movimiento.</summary>
    public (long X, long Y) Sums(IntPtr? device = null)
    {
        lock (_lock)
        {
            if (device is { } d) return _counters.TryGetValue(d, out var c) ? (c.X, c.Y) : (0, 0);
            var best = _counters.Values.OrderByDescending(c => Math.Abs(c.X) + Math.Abs(c.Y)).FirstOrDefault();
            return best is null ? (0, 0) : (best.X, best.Y);
        }
    }

    /// <summary>Instantes (s) de cada report. <paramref name="device"/> <c>null</c> = el que más reports envió.</summary>
    public IReadOnlyList<double> Timestamps(IntPtr? device = null)
    {
        lock (_lock)
        {
            if (device is { } d) return _counters.TryGetValue(d, out var c) ? c.Times.ToList() : [];
            var best = _counters.Values.OrderByDescending(c => c.Times.Count).FirstOrDefault();
            return best?.Times.ToList() ?? [];
        }
    }

    private void MessageLoop()
    {
        _wndProc = WindowProc;
        var className = "CheddarRawInput" + Environment.CurrentManagedThreadId;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandle(null),
            lpszClassName = className,
        };
        RegisterClassEx(ref wc);
        _hwnd = CreateWindowEx(0, className, "", 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        var device = new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = RIDEV_INPUTSINK, hwndTarget = _hwnd };
        RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        _ready.Set();

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        var remove = new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = RIDEV_REMOVE, hwndTarget = IntPtr.Zero };
        RegisterRawInputDevices([remove], 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        UnregisterClass(className, wc.hInstance);
    }

    private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INPUT:
                HandleInput(lParam);
                break;
            case WM_CLOSE:
                DestroyWindow(hwnd);
                return IntPtr.Zero;
            case WM_DESTROY:
                PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private unsafe void HandleInput(IntPtr lParam)
    {
        var headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        uint size = 0;
        GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize);
        if (size == 0 || size > 1024) return;
        var buffer = stackalloc byte[(int)size];
        if (GetRawInputData(lParam, RID_INPUT, (IntPtr)buffer, ref size, headerSize) != size) return;
        var header = *(RAWINPUTHEADER*)buffer;
        if (header.dwType != RIM_TYPEMOUSE) return;
        var mouse = *(RAWMOUSE*)(buffer + headerSize);
        if ((mouse.usFlags & MOUSE_MOVE_ABSOLUTE) != 0) return; // tabletas, escritorio remoto
        var now = _clock.Elapsed.TotalSeconds;
        lock (_lock)
        {
            if (!_counters.TryGetValue(header.hDevice, out var counter)) _counters[header.hDevice] = counter = new Counter();
            counter.X += mouse.lLastX;
            counter.Y += mouse.lLastY;
            if (mouse.lLastX != 0 || mouse.lLastY != 0) counter.Times.Add(now);
        }
    }

    private static string DeviceName(IntPtr device)
    {
        uint size = 0;
        GetRawInputDeviceInfo(device, RIDI_DEVICENAME, IntPtr.Zero, ref size);
        if (size == 0) return "";
        var buffer = Marshal.AllocHGlobal((int)size * 2);
        try
        {
            GetRawInputDeviceInfo(device, RIDI_DEVICENAME, buffer, ref size);
            return Marshal.PtrToStringUni(buffer) ?? "";
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    // ---- Win32 ----
    private const uint WM_INPUT = 0x00FF, WM_CLOSE = 0x0010, WM_DESTROY = 0x0002;
    private const uint RID_INPUT = 0x10000003, RIDI_DEVICENAME = 0x20000007;
    private const uint RIM_TYPEMOUSE = 0, RIDEV_INPUTSINK = 0x00000100, RIDEV_REMOVE = 0x00000001;
    private const ushort MOUSE_MOVE_ABSOLUTE = 0x01;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize, style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam, lParam;
        public uint time;
        public int ptX, ptY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage, usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICELIST
    {
        public IntPtr hDevice;
        public uint dwType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType, dwSize;
        public IntPtr hDevice, wParam;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct RAWMOUSE
    {
        [FieldOffset(0)] public ushort usFlags;
        [FieldOffset(4)] public uint ulButtons;
        [FieldOffset(8)] public uint ulRawButtons;
        [FieldOffset(12)] public int lLastX;
        [FieldOffset(16)] public int lLastY;
        [FieldOffset(20)] public uint ulExtraInformation;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool UnregisterClass(string className, IntPtr instance);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int w, int h,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern int GetMessage(out MSG msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);
    [DllImport("user32.dll")] private static extern uint GetRawInputDeviceList(IntPtr list, ref uint count, uint size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
}
