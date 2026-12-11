namespace Cheddar.Core.Hid;

/// <summary>
/// Convierte entre el formato de reports que usan los drivers (el mismo que en macOS) y el de Windows.
/// </summary>
/// <remarks>
/// <para>Convención de los drivers (heredada de IOKit en macOS):</para>
/// <list type="bullet">
/// <item>Report <b>sin ID</b> (<c>reportId = 0</c>): los datos <b>no</b> llevan el byte de ID.</item>
/// <item>Report <b>con ID</b>: los datos <b>empiezan</b> por el ID.</item>
/// </list>
/// <para>En Windows (<c>HidD_SetFeature</c>, <c>HidD_GetFeature</c>, <c>WriteFile</c>, <c>ReadFile</c>) el buffer
/// <b>siempre</b> empieza por el report ID (0x00 si el dispositivo no usa IDs) y mide exactamente la longitud de
/// <c>HidP_GetCaps</c>.</para>
/// <para>Ejemplo, AJAZZ <c>3151:402D</c>: la respuesta de batería por GET_FEATURE en Windows es
/// <c>00 00 00 64 …</c> (el % está en <c>buffer[3]</c>); quitando el ID queda <c>00 00 64 …</c> y el parser
/// común lo lee en <c>frame[2]</c>, igual que en macOS.</para>
/// </remarks>
public static class ReportCodec
{
    /// <summary>Buffer de Windows para enviar (feature u output) a partir de los datos de un driver.</summary>
    public static byte[] ToWindows(byte reportId, ReadOnlySpan<byte> data, int windowsLength)
    {
        var length = Math.Max(windowsLength, 1);
        var buffer = new byte[length];
        if (reportId == 0)
        {
            buffer[0] = 0;
            data[..Math.Min(data.Length, length - 1)].CopyTo(buffer.AsSpan(1));
        }
        else
        {
            data[..Math.Min(data.Length, length)].CopyTo(buffer);
            buffer[0] = reportId;
        }
        return buffer;
    }

    /// <summary>Respuesta de <c>HidD_GetFeature</c> en el formato de los drivers.</summary>
    public static byte[] FeatureFromWindows(byte reportId, ReadOnlySpan<byte> buffer) =>
        reportId == 0 && buffer.Length > 0 ? buffer[1..].ToArray() : buffer.ToArray();

    /// <summary>Input report leído con <c>ReadFile</c> en el formato de los drivers.</summary>
    public static byte[] InputFromWindows(ReadOnlySpan<byte> buffer, bool usesReportIds) =>
        !usesReportIds && buffer.Length > 0 ? buffer[1..].ToArray() : buffer.ToArray();
}
