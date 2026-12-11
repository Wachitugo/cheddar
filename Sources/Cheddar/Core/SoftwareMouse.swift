import CoreGraphics
import Foundation

// Lógica pura de los "Ajustes de Cheddar" por software (botones, scroll, puntero, polling).
// No toca el sistema: los controladores (`EventTapController`, `PointerController`) la usan.

/// Acción por software para un botón extra del mouse.
enum SoftwareButtonAction: String, CaseIterable, Codable, Identifiable {
    case systemDefault, back, forward, missionControl, showDesktop, launchpad, appSwitcher, customShortcut, disabled
    var id: String { rawValue }

    var title: String {
        switch self {
        case .systemDefault: return L("Default")
        case .back: return L("Back (⌘[)")
        case .forward: return L("Forward (⌘])")
        case .missionControl: return L("Mission Control")
        case .showDesktop: return L("Show Desktop")
        case .launchpad: return L("Launchpad / Apps")
        case .appSwitcher: return L("Switch app (⌘⇥)")
        case .customShortcut: return L("Keyboard shortcut…")
        case .disabled: return L("Disabled")
        }
    }
}

/// Atajo de teclado grabado por el usuario.
struct KeyShortcut: Codable, Equatable {
    var keyCode: UInt16
    /// `CGEventFlags.rawValue` (solo ⌘ ⌥ ⌃ ⇧).
    var modifiers: UInt64
    var display: String

    static let modifierMask: UInt64 = CGEventFlags.maskCommand.rawValue | CGEventFlags.maskAlternate.rawValue
        | CGEventFlags.maskControl.rawValue | CGEventFlags.maskShift.rawValue
}

/// Lo que hace un botón: acción + atajo si es `customShortcut`.
struct ButtonBinding: Codable, Equatable {
    var action: SoftwareButtonAction
    var shortcut: KeyShortcut?

    /// Tecla que se simula, si la acción es un atajo de teclado.
    var keyStroke: (keyCode: UInt16, flags: CGEventFlags)? {
        switch action {
        case .back: return (33, .maskCommand)        // kVK_ANSI_LeftBracket
        case .forward: return (30, .maskCommand)     // kVK_ANSI_RightBracket
        case .appSwitcher: return (48, .maskCommand) // kVK_Tab
        case .customShortcut:
            guard let shortcut else { return nil }
            return (shortcut.keyCode, CGEventFlags(rawValue: shortcut.modifiers & KeyShortcut.modifierMask))
        default: return nil
        }
    }

    /// `true` si el click original debe llegar a las apps sin cambios.
    var passesThrough: Bool { action == .systemDefault || (action == .customShortcut && shortcut == nil) }
}

/// Botones configurables, con su número en `CGEvent` (`mouseEventButtonNumber`, base 0).
enum ExtraButton: Int, CaseIterable, Identifiable {
    case middle = 2, back = 3, forward = 4
    var id: Int { rawValue }
    var title: String {
        switch self {
        case .middle: return L("Button 3 (wheel)")
        case .back: return L("Button 4 (rear side)")
        case .forward: return L("Button 5 (front side)")
        }
    }
    var defaultBinding: ButtonBinding {
        switch self {
        case .middle: return ButtonBinding(action: .systemDefault)
        case .back: return ButtonBinding(action: .back)
        case .forward: return ButtonBinding(action: .forward)
        }
    }

    static var defaults: [Int: ButtonBinding] {
        Dictionary(uniqueKeysWithValues: allCases.map { ($0.rawValue, $0.defaultBinding) })
    }
}

enum ButtonMapper {
    /// Binding que aplica a un botón, o `nil` si el evento debe pasar sin cambios.
    static func binding(forButton number: Int64, in bindings: [Int: ButtonBinding]) -> ButtonBinding? {
        guard let binding = bindings[Int(number)], !binding.passesThrough else { return nil }
        return binding
    }
}

/// Opciones de scroll para la rueda del mouse (eventos no continuos; el trackpad no se toca).
struct ScrollOptions: Equatable {
    var invert = false
    /// Multiplicador de velocidad (1 = sin cambio).
    var speed: Double = 1
    /// Scroll lineal: cada "clic" de la rueda mueve exactamente `lines` líneas.
    var linear = false
    var lines = 3

    var isIdentity: Bool { !invert && speed == 1 && !linear }
}

/// Un eje de un evento de scroll: líneas enteras, líneas en punto fijo y píxeles.
struct ScrollDelta: Equatable {
    var lines: Int64
    var fixed: Double
    var point: Int64
}

enum ScrollTransform {
    static func apply(_ d: ScrollDelta, options o: ScrollOptions) -> ScrollDelta {
        guard d.lines != 0 || d.fixed != 0 || d.point != 0 else { return d }
        let sign: Double = (d.lines != 0 ? Double(d.lines.signum()) : (d.fixed != 0 ? (d.fixed < 0 ? -1 : 1) : Double(d.point.signum())))
            * (o.invert ? -1 : 1)
        var out = d
        if o.linear {
            let lines = Double(max(1, o.lines))
            // Píxeles por línea según el propio evento (macOS ≈ 10); si no se puede, 10.
            let pxPerLine = d.lines != 0 ? abs(Double(d.point) / Double(d.lines)) : 10
            out.lines = Int64(sign * lines)
            out.fixed = sign * lines
            out.point = Int64((sign * lines * (pxPerLine > 0 ? pxPerLine : 10)).rounded())
        } else {
            let m = max(0.1, o.speed)
            let flip: Double = o.invert ? -1 : 1
            out.fixed = d.fixed * m * flip
            out.point = Int64((Double(d.point) * m * flip).rounded())
            var lines = (Double(d.lines) * m * flip).rounded()
            if lines == 0 && d.lines != 0 { lines = sign }  // nunca "comerse" un clic de la rueda
            out.lines = Int64(lines)
        }
        return out
    }
}

/// Valores del puntero en el formato de IOKit (punto fijo 16.16).
enum PointerMath {
    static let fixedOne = 65536.0
    /// Valor de aceleración que macOS interpreta como "sin aceleración".
    static let disabledAcceleration = -65536
    /// Resolución por defecto de un mouse (400 cuentas por pulgada).
    static let defaultResolution = 400 * 65536

    static func fixed(_ value: Double) -> Int { Int((value * fixedOne).rounded()) }
    static func double(fromFixed value: Int) -> Double { Double(value) / fixedOne }

    /// Sensibilidad ×N = resolución 400/N (menos resolución → el puntero avanza más).
    static func resolution(forSensitivity s: Double) -> Int {
        Int((400 / max(0.1, s) * fixedOne).rounded())
    }
}

/// Análisis de la frecuencia de reports (polling rate) medida por software.
enum PollingMath {
    static let standardRates = [125, 250, 500, 1000, 2000, 4000, 8000]

    struct Result: Equatable {
        var average: Double
        var peak: Double
        var nearest: Int
        var samples: Int
    }

    /// `timestamps` en segundos, ordenados. `window` = ventana para el pico.
    static func analyze(_ timestamps: [TimeInterval], window: TimeInterval = 0.1) -> Result? {
        guard timestamps.count >= 10, let first = timestamps.first, let last = timestamps.last, last > first else { return nil }
        let average = Double(timestamps.count - 1) / (last - first)
        var best = 0
        var start = 0
        for end in timestamps.indices {
            while timestamps[end] - timestamps[start] >= window { start += 1 }
            best = max(best, end - start + 1)
        }
        let peak = max(average, Double(best) / window)
        return Result(average: average, peak: peak, nearest: nearestStandard(peak), samples: timestamps.count)
    }

    static func nearestStandard(_ rate: Double) -> Int {
        standardRates.min { abs(log(Double($0) / rate)) < abs(log(Double($1) / rate)) } ?? 1000
    }
}
