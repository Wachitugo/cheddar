import Foundation

/// Unidad de la distancia recorrida al medir el DPI.
enum DistanceUnit: String, CaseIterable, Identifiable {
    case centimeters, inches
    var id: String { rawValue }
    var symbol: String { self == .centimeters ? "cm" : "in" }
    /// Distancias sugeridas en la ventana de medición.
    var presets: [Double] { self == .centimeters ? [5, 10, 15] : [2, 4, 6] }
    var defaultDistance: Double { self == .centimeters ? 10 : 4 }
}

/// Cálculos puros de la herramienta "Medir DPI" (testeables sin hardware).
enum DPIMath {
    static let centimetersPerInch = 2.54

    static func inches(_ distance: Double, unit: DistanceUnit) -> Double {
        unit == .inches ? distance : distance / centimetersPerInch
    }

    /// Cuentas del eje dominante: así una línea algo inclinada no infla el resultado.
    static func dominantCounts(x: Int, y: Int) -> Int { max(abs(x), abs(y)) }

    /// DPI = cuentas / pulgadas recorridas. `nil` si la distancia no es válida.
    static func dpi(counts: Int, distance: Double, unit: DistanceUnit) -> Double? {
        let inches = inches(distance, unit: unit)
        guard inches > 0, counts > 0 else { return nil }
        return Double(counts) / inches
    }

    /// Redondeo al paso más cercano (los mouses suelen usar pasos de 50 DPI).
    static func rounded(_ dpi: Double, step: Int = 50) -> Int {
        guard step > 0 else { return Int(dpi.rounded()) }
        return Int((dpi / Double(step)).rounded()) * step
    }

    static func average(_ values: [Double]) -> Double? {
        values.isEmpty ? nil : values.reduce(0, +) / Double(values.count)
    }

    /// Diferencia relativa máxima entre mediciones (para avisar si son inconsistentes).
    static func spread(_ values: [Double]) -> Double? {
        guard let avg = average(values), avg > 0, let lo = values.min(), let hi = values.max() else { return nil }
        return (hi - lo) / avg
    }
}
