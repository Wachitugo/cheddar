import Foundation
import IOKit.hid

/// Canal HID independiente para una colección: abre su propia referencia al servicio IOKit
/// (sin interferir con el `IOHIDManager` de la app) y ofrece reports síncronos con timeout.
final class HIDChannel {
    let device: IOHIDDevice
    private let inputBuffer: UnsafeMutablePointer<UInt8>
    private let inputBufferSize = 1024
    private var received: [[UInt8]] = []
    private let runLoopMode = "io.github.wachitugo.cheddar.hid" as CFString

    init?(_ info: HIDDeviceInfo) {
        let service = info.service
        guard service != IO_OBJECT_NULL, let device = IOHIDDeviceCreate(kCFAllocatorDefault, service) else { return nil }
        let result = IOHIDDeviceOpen(device, IOOptionBits(kIOHIDOptionsTypeNone))
        Self.lastOpenResult = result
        guard result == kIOReturnSuccess else { return nil }
        self.device = device
        inputBuffer = .allocate(capacity: inputBufferSize)
    }

    /// Resultado del último `IOHIDDeviceOpen` (diagnóstico de `--print`). Abrir una interfaz que
    /// además contiene un teclado o un mouse puede exigir el permiso «Monitoreo de entrada»
    /// (`kIOReturnNotPermitted`).
    static var lastOpenResult: IOReturn = kIOReturnSuccess

    deinit {
        IOHIDDeviceClose(device, IOOptionBits(kIOHIDOptionsTypeNone))
        inputBuffer.deallocate()
    }

    @discardableResult
    func setFeature(reportID: UInt8, _ data: [UInt8]) -> Bool {
        IOHIDDeviceSetReport(device, kIOHIDReportTypeFeature, CFIndex(reportID), data, data.count) == kIOReturnSuccess
    }

    func getFeature(reportID: UInt8, length: Int) -> [UInt8]? {
        var buffer = [UInt8](repeating: 0, count: length)
        if reportID != 0 { buffer[0] = reportID }
        var size = CFIndex(length)
        guard IOHIDDeviceGetReport(device, kIOHIDReportTypeFeature, CFIndex(reportID), &buffer, &size) == kIOReturnSuccess
        else { return nil }
        return Array(buffer.prefix(Int(size)))
    }

    /// `GET_REPORT` de un input report (lectura; no todos los dispositivos lo admiten).
    func getInput(reportID: UInt8, length: Int) -> [UInt8]? {
        var buffer = [UInt8](repeating: 0, count: length)
        if reportID != 0 { buffer[0] = reportID }
        var size = CFIndex(length)
        guard IOHIDDeviceGetReport(device, kIOHIDReportTypeInput, CFIndex(reportID), &buffer, &size) == kIOReturnSuccess,
              size > 0 else { return nil }
        return Array(buffer.prefix(Int(size)))
    }

    @discardableResult
    func setOutput(reportID: UInt8, _ data: [UInt8]) -> Bool {
        IOHIDDeviceSetReport(device, kIOHIDReportTypeOutput, CFIndex(reportID), data, data.count) == kIOReturnSuccess
    }

    /// Escucha input reports hasta que `accept` devuelva un valor o venza el timeout.
    /// `send` se ejecuta después de registrar el callback, para no perder la respuesta.
    ///
    /// En una interfaz con varias colecciones llegan también los reports de las demás (movimiento,
    /// teclas…). IOKit entrega los reports numerados con el report ID en el byte 0; con `reportID`
    /// se descartan los que no lo llevan.
    func listen<T>(timeout: TimeInterval, reportID: UInt8? = nil, send: () -> Void = {}, accept: ([UInt8]) -> T?) -> T? {
        guard let runLoop = CFRunLoopGetCurrent() else { return nil }
        received.removeAll()
        let context = Unmanaged.passUnretained(self).toOpaque()
        IOHIDDeviceScheduleWithRunLoop(device, runLoop, runLoopMode)
        IOHIDDeviceRegisterInputReportCallback(device, inputBuffer, inputBufferSize, { context, _, _, _, _, report, length in
            guard let context else { return }
            let channel = Unmanaged<HIDChannel>.fromOpaque(context).takeUnretainedValue()
            channel.received.append(Array(UnsafeBufferPointer(start: report, count: length)))
        }, context)
        defer {
            IOHIDDeviceRegisterInputReportCallback(device, inputBuffer, inputBufferSize, nil, nil)
            IOHIDDeviceUnscheduleFromRunLoop(device, runLoop, runLoopMode)
        }

        send()
        let deadline = Date().addingTimeInterval(timeout)
        while true {
            while !received.isEmpty {
                let report = received.removeFirst()
                if let reportID, report.first != reportID { continue }
                if let value = accept(report) { return value }
            }
            let remaining = deadline.timeIntervalSinceNow
            if remaining <= 0 { return nil }
            CFRunLoopRunInMode(CFRunLoopMode(runLoopMode), min(remaining, 0.05), true)
        }
    }
}
