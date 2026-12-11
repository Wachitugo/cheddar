using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Cheddar.Core.Hid;

/// <summary>Enumera las colecciones HID presentes con SetupAPI.</summary>
/// <remarks>
/// Cada colección se abre con acceso 0 (solo consulta): así funciona incluso con las colecciones de
/// mouse/teclado que Windows reserva para sí, y no hace falta ningún permiso.
/// </remarks>
public static partial class HidEnumerator
{
    public static IReadOnlyList<HidDeviceInfo> Enumerate()
    {
        var result = new List<HidDeviceInfo>();
        Native.HidD_GetHidGuid(out var hidGuid);
        var set = Native.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return result;
        try
        {
            for (var index = 0; ; index++)
            {
                var data = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVICE_INTERFACE_DATA>() };
                if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, index, ref data)) break;
                var (path, devInst) = DevicePath(set, ref data);
                if (path is null) continue;
                var info = Describe(path, devInst);
                if (info is not null) result.Add(info);
            }
        }
        finally
        {
            Native.SetupDiDestroyDeviceInfoList(set);
        }
        return result
            .OrderBy(i => i.VendorId).ThenBy(i => i.ProductId).ThenBy(i => i.UsagePage).ThenBy(i => i.Usage)
            .ToList();
    }

    private static (string? Path, int DevInst) DevicePath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA data)
    {
        var devInfo = new Native.SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVINFO_DATA>() };
        Native.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out var required, ref devInfo);
        if (required <= 0) return (null, 0);
        var buffer = Marshal.AllocHGlobal(required);
        try
        {
            // cbSize de SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 en 64 bits, 6 en 32 bits.
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, out _, ref devInfo)) return (null, 0);
            return (Marshal.PtrToStringUni(buffer + 4), devInfo.DevInst);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Lee atributos, capacidades y textos de una colección. <c>null</c> si no se puede abrir.</summary>
    public static HidDeviceInfo? Describe(string path, int devInst = 0)
    {
        using var handle = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero,
            Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid) return null;

        var attributes = new Native.HIDD_ATTRIBUTES { Size = Marshal.SizeOf<Native.HIDD_ATTRIBUTES>() };
        if (!Native.HidD_GetAttributes(handle, ref attributes)) return null;
        if (!Native.HidD_GetPreparsedData(handle, out var preparsed)) return null;
        try
        {
            if (Native.HidP_GetCaps(preparsed, out var caps) != Native.HIDP_STATUS_SUCCESS) return null;
            return new HidDeviceInfo
            {
                Path = path,
                VendorId = attributes.VendorID,
                ProductId = attributes.ProductID,
                UsagePage = caps.UsagePage,
                Usage = caps.Usage,
                Product = ReadString(handle, Native.HidD_GetProductString),
                Manufacturer = ReadString(handle, Native.HidD_GetManufacturerString),
                Transport = TransportOf(path),
                ContainerKey = ContainerKeyOf(path, devInst),
                DevInst = devInst,
                MaxInputReportSize = caps.InputReportByteLength,
                MaxOutputReportSize = caps.OutputReportByteLength,
                MaxFeatureReportSize = caps.FeatureReportByteLength,
                InputUsesReportIds = UsesReportIds(preparsed, Native.HIDP_REPORT_TYPE.Input, caps.NumberInputButtonCaps, caps.NumberInputValueCaps),
                OutputUsesReportIds = UsesReportIds(preparsed, Native.HIDP_REPORT_TYPE.Output, caps.NumberOutputButtonCaps, caps.NumberOutputValueCaps),
                FeatureUsesReportIds = UsesReportIds(preparsed, Native.HIDP_REPORT_TYPE.Feature, caps.NumberFeatureButtonCaps, caps.NumberFeatureValueCaps),
                StandardBattery = StandardBatteryCaps.Choose(
                    BatteryCaps(preparsed, Native.HIDP_REPORT_TYPE.Feature, caps.NumberFeatureValueCaps)
                        .Concat(BatteryCaps(preparsed, Native.HIDP_REPORT_TYPE.Input, caps.NumberInputValueCaps))),
            };
        }
        finally
        {
            Native.HidD_FreePreparsedData(preparsed);
        }
    }

    private delegate bool StringGetter(SafeFileHandle handle, byte[] buffer, int length);

    private static string ReadString(SafeFileHandle handle, StringGetter getter)
    {
        var buffer = new byte[512];
        if (!getter(handle, buffer, buffer.Length)) return "";
        var text = Encoding.Unicode.GetString(buffer);
        var end = text.IndexOf('\0');
        return (end >= 0 ? text[..end] : text).Trim();
    }

    /// <summary>
    /// <c>true</c> si algún item de ese tipo de report declara un report ID distinto de 0.
    /// Windows antepone siempre un byte de ID; si el dispositivo no usa IDs, ese byte es 0x00 y hay que quitarlo
    /// para que los parsers vean lo mismo que en macOS.
    /// </summary>
    private static bool UsesReportIds(IntPtr preparsed, Native.HIDP_REPORT_TYPE type, ushort buttonCount, ushort valueCount)
    {
        bool AnyNonZero(ushort count, bool buttons)
        {
            if (count == 0) return false;
            var buffer = Marshal.AllocHGlobal(count * Native.CapsEntrySize);
            try
            {
                var length = count;
                var status = buttons
                    ? Native.HidP_GetButtonCaps(type, buffer, ref length, preparsed)
                    : Native.HidP_GetValueCaps(type, buffer, ref length, preparsed);
                if (status != Native.HIDP_STATUS_SUCCESS) return false;
                for (var i = 0; i < length; i++)
                {
                    if (Marshal.ReadByte(buffer, i * Native.CapsEntrySize + 2) != 0) return true;
                }
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return AnyNonZero(buttonCount, buttons: true) || AnyNonZero(valueCount, buttons: false);
    }

    /// <summary>
    /// Campos de batería estándar en las value caps (<c>HIDP_VALUE_CAPS</c>, 72 bytes: UsagePage @0, ReportID @2,
    /// IsRange @12, BitSize @18, LogicalMin @40, LogicalMax @44, Usage/UsageMin @56, UsageMax @58).
    /// </summary>
    private static IEnumerable<StandardBatteryCaps> BatteryCaps(IntPtr preparsed, Native.HIDP_REPORT_TYPE type, ushort count)
    {
        if (count == 0) return [];
        var result = new List<StandardBatteryCaps>();
        var buffer = Marshal.AllocHGlobal(count * Native.CapsEntrySize);
        try
        {
            var length = count;
            if (Native.HidP_GetValueCaps(type, buffer, ref length, preparsed) != Native.HIDP_STATUS_SUCCESS) return [];
            for (var i = 0; i < length; i++)
            {
                var entry = buffer + i * Native.CapsEntrySize;
                int page = (ushort)Marshal.ReadInt16(entry, 0);
                var reportId = Marshal.ReadByte(entry, 2);
                var isRange = Marshal.ReadByte(entry, 12) != 0;
                int bitSize = (ushort)Marshal.ReadInt16(entry, 18);
                var min = Marshal.ReadInt32(entry, 40);
                var max = StandardBatteryCaps.FixLogicalMax(min, Marshal.ReadInt32(entry, 44), bitSize);
                int usageMin = (ushort)Marshal.ReadInt16(entry, 56);
                int usageMax = isRange ? (ushort)Marshal.ReadInt16(entry, 58) : usageMin;
                foreach (var (wantedPage, wantedUsage) in StandardBatteryCaps.LevelUsages)
                {
                    if (page == wantedPage && wantedUsage >= usageMin && wantedUsage <= usageMax)
                        result.Add(new StandardBatteryCaps(type == Native.HIDP_REPORT_TYPE.Feature, reportId, page, wantedUsage, min, max, bitSize));
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return result;
    }

    internal static string TransportOf(string path)
    {
        var p = path.ToLowerInvariant();
        if (p.Contains("{00001812-0000-1000-8000-00805f9b34fb}") || p.Contains("bthledevice")) return "Bluetooth LE";
        if (p.Contains("bth") || p.Contains("00001124-0000-1000-8000-00805f9b34fb")) return "Bluetooth";
        if (p.Contains("vid_")) return "USB";
        return "Other";
    }

    /// <summary>
    /// Identificador del dispositivo físico: se sube por el árbol de dispositivos hasta el nodo USB
    /// (sin <c>&amp;MI_xx</c>) o Bluetooth. Si no se puede, se usa la ruta sin <c>&amp;col</c>/<c>&amp;mi</c>.
    /// </summary>
    private static string ContainerKeyOf(string path, int devInst)
    {
        var current = devInst;
        for (var depth = 0; depth < 6 && current != 0; depth++)
        {
            var id = DeviceId(current);
            if (id is not null)
            {
                var upper = id.ToUpperInvariant();
                if ((upper.StartsWith(@"USB\VID_") && !upper.Contains("&MI_")) || upper.StartsWith(@"BTHENUM\") || upper.StartsWith(@"BTHLE\"))
                    return upper;
            }
            if (Native.CM_Get_Parent(out var parent, current, 0) != Native.CR_SUCCESS) break;
            current = parent;
        }
        return NormalizePath(path);
    }

    private static string? DeviceId(int devInst)
    {
        var buffer = new char[512];
        if (Native.CM_Get_Device_ID(devInst, buffer, buffer.Length, 0) != Native.CR_SUCCESS) return null;
        var end = Array.IndexOf(buffer, '\0');
        return new string(buffer, 0, end < 0 ? buffer.Length : end);
    }

    internal static string NormalizePath(string path) =>
        CollectionSuffix().Replace(path.ToLowerInvariant(), "");

    [GeneratedRegex(@"&(col|mi)_?[0-9a-f]{2}")]
    private static partial Regex CollectionSuffix();
}
