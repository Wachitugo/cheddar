namespace Cheddar.Core.Measurement;

public enum DistanceUnit { Centimeters, Inches }

/// <summary>Cálculos puros de "Medir DPI" (iguales a los de macOS).</summary>
public static class DpiMath
{
    public const double CentimetersPerInch = 2.54;

    public static double Inches(double distance, DistanceUnit unit) =>
        unit == DistanceUnit.Inches ? distance : distance / CentimetersPerInch;

    /// <summary>Cuentas del eje dominante: una línea algo inclinada no infla el resultado.</summary>
    public static long DominantCounts(long x, long y) => Math.Max(Math.Abs(x), Math.Abs(y));

    /// <summary>DPI = cuentas / pulgadas recorridas. <c>null</c> si la distancia o las cuentas no son válidas.</summary>
    public static double? Dpi(long counts, double distance, DistanceUnit unit)
    {
        var inches = Inches(distance, unit);
        return inches > 0 && counts > 0 ? counts / inches : null;
    }

    /// <summary>Redondeo al paso más cercano (los mouses suelen usar pasos de 50 DPI).</summary>
    public static int Rounded(double dpi, int step = 50) =>
        step <= 0 ? (int)Math.Round(dpi, MidpointRounding.AwayFromZero) : (int)Math.Round(dpi / step, MidpointRounding.AwayFromZero) * step;

    public static double? Average(IReadOnlyCollection<double> values) => values.Count == 0 ? null : values.Average();

    /// <summary>Diferencia relativa máxima entre mediciones.</summary>
    public static double? Spread(IReadOnlyCollection<double> values)
    {
        if (Average(values) is not { } avg || avg <= 0) return null;
        return (values.Max() - values.Min()) / avg;
    }
}

/// <summary>Análisis de los instantes de llegada de reports para estimar el polling rate.</summary>
public static class PollingMath
{
    public static readonly int[] StandardRates = [125, 250, 500, 1000, 2000, 4000, 8000];

    public sealed record Result(double Average, double Peak, int Nearest, int Samples);

    /// <param name="timestamps">Segundos, ordenados.</param>
    /// <param name="window">Ventana para el pico.</param>
    public static Result? Analyze(IReadOnlyList<double> timestamps, double window = 0.1)
    {
        if (timestamps.Count < 10) return null;
        var first = timestamps[0];
        var last = timestamps[^1];
        if (last <= first) return null;
        var average = (timestamps.Count - 1) / (last - first);
        var best = 0;
        var start = 0;
        for (var end = 0; end < timestamps.Count; end++)
        {
            while (timestamps[end] - timestamps[start] >= window) start++;
            best = Math.Max(best, end - start + 1);
        }
        var peak = Math.Max(average, best / window);
        return new Result(average, peak, NearestStandard(peak), timestamps.Count);
    }

    public static int NearestStandard(double rate) =>
        StandardRates.MinBy(r => Math.Abs(Math.Log(r / rate)));
}
