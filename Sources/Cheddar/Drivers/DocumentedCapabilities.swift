import Foundation

// Ajustes de hardware con protocolo documentado públicamente pero sin verificar en Cheddar.
// Sirve para orientar a quien quiera contribuir; la app no los escribe.

extension RongyuanDriver {
    /// Opcodes descritos por ajazz-control-center para AJAZZ (sin respuesta en el 3151:402D).
    var documentedCapabilities: Set<MouseCapability> {
        [.dpiStages, .pollingRate, .liftOffDistance, .debounce, .angleSnapping, .sleepTimer, .buttonRemap, .profiles]
    }
}

extension SteelSeriesDriver {
    /// flozz/rivalcfg (sensitivity, polling_rate, sleep_timer, buttons, colores).
    var documentedCapabilities: Set<MouseCapability> { [.dpiStages, .pollingRate, .sleepTimer, .buttonRemap, .rgb] }
}

extension HyperXDriver {
    /// okms/haste-control (DPI, polling, LOD, botones, LED).
    var documentedCapabilities: Set<MouseCapability> { [.dpiStages, .pollingRate, .liftOffDistance, .buttonRemap, .rgb] }
}

extension LogitechHIDPPDriver {
    /// HID++ 2.0 (features 0x2201 DPI, 0x8060 report rate, 0x1B04 botones, 0x8070/0x8071 LED).
    var documentedCapabilities: Set<MouseCapability> { [.dpiStages, .pollingRate, .buttonRemap, .rgb] }
}

extension RazerDriver {
    /// openrazer (DPI, polling, LED).
    var documentedCapabilities: Set<MouseCapability> { [.dpiStages, .pollingRate, .rgb] }
}
