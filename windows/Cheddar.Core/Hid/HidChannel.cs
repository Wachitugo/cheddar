using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Cheddar.Core.Hid;

/// <summary>
/// Canal de lectura/escritura sobre una colección HID, con la misma API que <c>HIDChannel</c> de macOS.
/// Todas las operaciones son síncronas con timeout: llamar fuera del hilo de la interfaz.
/// </summary>
public sealed unsafe class HidChannel : IDisposable
{
    private readonly SafeFileHandle _handle;
    private readonly HidDeviceInfo _info;

    private HidChannel(SafeFileHandle handle, HidDeviceInfo info)
    {
        _handle = handle;
        _info = info;
    }

    /// <summary>
    /// Abre la colección para lectura/escritura. Si Windows no lo permite (colecciones de mouse/teclado,
    /// que el sistema abre en exclusiva), la abre sin acceso: así siguen funcionando los feature reports
    /// (<c>HidD_SetFeature</c>/<c>HidD_GetFeature</c>), pero no los input/output reports.
    /// </summary>
    public static HidChannel? Open(HidDeviceInfo info)
    {
        foreach (var access in new[] { Native.GENERIC_READ | Native.GENERIC_WRITE, 0u })
        {
            var handle = Native.CreateFile(info.Path, access, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (!handle.IsInvalid) return new HidChannel(handle, info);
            handle.Dispose();
        }
        return null;
    }

    public void Dispose() => _handle.Dispose();

    public bool SetFeature(byte reportId, ReadOnlySpan<byte> data)
    {
        if (_info.MaxFeatureReportSize <= 0) return false;
        var buffer = ReportCodec.ToWindows(reportId, data, _info.MaxFeatureReportSize);
        return Native.HidD_SetFeature(_handle, buffer, buffer.Length);
    }

    /// <summary>GET_FEATURE. El parámetro <paramref name="length"/> se ignora: Windows exige la longitud de las caps.</summary>
    public byte[]? GetFeature(byte reportId, int length = 0)
    {
        if (_info.MaxFeatureReportSize <= 0) return null;
        var buffer = new byte[_info.MaxFeatureReportSize];
        buffer[0] = reportId;
        if (!Native.HidD_GetFeature(_handle, buffer, buffer.Length)) return null;
        return ReportCodec.FeatureFromWindows(reportId, buffer);
    }

    /// <summary>
    /// Lee un valor de uso (p. ej. la batería estándar) pidiendo el report con <c>HidD_GetFeature</c> o
    /// <c>HidD_GetInputReport</c> (solo lectura) y extrayéndolo con <c>HidP_GetUsageValue</c>.
    /// </summary>
    public long? GetUsageValue(bool feature, byte reportId, int usagePage, int usage)
    {
        var length = feature ? _info.MaxFeatureReportSize : _info.MaxInputReportSize;
        if (length <= 0) return null;
        var buffer = new byte[length];
        buffer[0] = reportId;
        var ok = feature ? Native.HidD_GetFeature(_handle, buffer, length) : Native.HidD_GetInputReport(_handle, buffer, length);
        return ok ? UsageValue(feature ? Native.HIDP_REPORT_TYPE.Feature : Native.HIDP_REPORT_TYPE.Input, buffer, usagePage, usage) : null;
    }

    /// <summary>Espera un input report con ese ID y extrae el valor de uso (dispositivos que solo envían la batería solos).</summary>
    public long? ListenUsageValue(TimeSpan timeout, byte reportId, int usagePage, int usage)
    {
        if (_info.MaxInputReportSize <= 0) return null;
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var remaining = timeout - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) return null;
            var raw = Read((int)Math.Ceiling(remaining.TotalMilliseconds));
            if (raw is null || raw.Length == 0 || raw[0] != reportId) continue;
            if (UsageValue(Native.HIDP_REPORT_TYPE.Input, raw, usagePage, usage) is { } value) return value;
        }
    }

    private long? UsageValue(Native.HIDP_REPORT_TYPE type, byte[] report, int usagePage, int usage)
    {
        if (!Native.HidD_GetPreparsedData(_handle, out var preparsed)) return null;
        try
        {
            return Native.HidP_GetUsageValue(type, (ushort)usagePage, 0, (ushort)usage, out var value, preparsed, report, (uint)report.Length)
                   == Native.HIDP_STATUS_SUCCESS ? value : null;
        }
        finally
        {
            Native.HidD_FreePreparsedData(preparsed);
        }
    }

    /// <summary>Envía un output report por el endpoint de interrupción (WriteFile); si falla, por control (HidD_SetOutputReport).</summary>
    public bool SetOutput(byte reportId, ReadOnlySpan<byte> data)
    {
        if (_info.MaxOutputReportSize <= 0) return false;
        var buffer = ReportCodec.ToWindows(reportId, data, _info.MaxOutputReportSize);
        return Write(buffer, 1000) || Native.HidD_SetOutputReport(_handle, buffer, buffer.Length);
    }

    /// <summary>
    /// Escucha input reports hasta que <paramref name="accept"/> devuelva un valor o venza el timeout.
    /// <paramref name="send"/> se ejecuta después de vaciar la cola, para no leer respuestas viejas.
    /// </summary>
    public T? Listen<T>(TimeSpan timeout, Action? send, Func<byte[], T?> accept) where T : class
    {
        if (_info.MaxInputReportSize <= 0) return null;
        Native.HidD_FlushQueue(_handle);
        send?.Invoke();
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var remaining = timeout - clock.Elapsed;
            if (remaining <= TimeSpan.Zero) return null;
            var raw = Read((int)Math.Ceiling(remaining.TotalMilliseconds));
            if (raw is null) continue;
            var value = accept(ReportCodec.InputFromWindows(raw, _info.InputUsesReportIds));
            if (value is not null) return value;
        }
    }

    /// <summary>Lee un input report con timeout. <c>null</c> si no llegó nada a tiempo.</summary>
    private byte[]? Read(int timeoutMs)
    {
        var length = _info.MaxInputReportSize;
        var buffer = (byte*)NativeMemory.Alloc((nuint)length);
        var overlapped = (NativeOverlapped*)NativeMemory.AllocZeroed((nuint)sizeof(NativeOverlapped));
        var ev = Native.CreateEvent(IntPtr.Zero, true, false, null);
        try
        {
            overlapped->EventHandle = ev;
            if (!Native.ReadFile(_handle, buffer, length, IntPtr.Zero, overlapped))
            {
                if (Marshal.GetLastWin32Error() != Native.ERROR_IO_PENDING) { Thread.Sleep(Math.Min(timeoutMs, 20)); return null; }
                if (Native.WaitForSingleObject(ev, (uint)Math.Max(timeoutMs, 1)) != Native.WAIT_OBJECT_0)
                {
                    Native.CancelIoEx(_handle, overlapped);
                    Native.GetOverlappedResult(_handle, overlapped, out _, true);
                    return null;
                }
            }
            if (!Native.GetOverlappedResult(_handle, overlapped, out var read, false) || read <= 0) return null;
            return new ReadOnlySpan<byte>(buffer, read).ToArray();
        }
        finally
        {
            Native.CloseHandle(ev);
            NativeMemory.Free(overlapped);
            NativeMemory.Free(buffer);
        }
    }

    private bool Write(byte[] data, int timeoutMs)
    {
        var buffer = (byte*)NativeMemory.Alloc((nuint)data.Length);
        var overlapped = (NativeOverlapped*)NativeMemory.AllocZeroed((nuint)sizeof(NativeOverlapped));
        var ev = Native.CreateEvent(IntPtr.Zero, true, false, null);
        try
        {
            data.CopyTo(new Span<byte>(buffer, data.Length));
            overlapped->EventHandle = ev;
            if (!Native.WriteFile(_handle, buffer, data.Length, IntPtr.Zero, overlapped))
            {
                if (Marshal.GetLastWin32Error() != Native.ERROR_IO_PENDING) return false;
                if (Native.WaitForSingleObject(ev, (uint)timeoutMs) != Native.WAIT_OBJECT_0)
                {
                    Native.CancelIoEx(_handle, overlapped);
                    Native.GetOverlappedResult(_handle, overlapped, out _, true);
                    return false;
                }
            }
            return Native.GetOverlappedResult(_handle, overlapped, out var written, false) && written > 0;
        }
        finally
        {
            Native.CloseHandle(ev);
            NativeMemory.Free(overlapped);
            NativeMemory.Free(buffer);
        }
    }
}
