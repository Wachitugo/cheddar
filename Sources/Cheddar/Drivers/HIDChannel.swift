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
        guard service != IO_OBJECT_NULL,
              let device = IOHIDDeviceCreate(kCFAllocatorDefault, service),
              IOHIDDeviceOpen(device, IOOptionBits(kIOHIDOptionsTypeNone)) == kIOReturnSuccess
        else { return nil }
        self.device = device
        inputBuffer = .allocate(capacity: inputBufferSize)
    }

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

    @discardableResult
    func setOutput(reportID: UInt8, _ data: [UInt8]) -> Bool {
        IOHIDDeviceSetReport(device, kIOHIDReportTypeOutput, CFIndex(reportID), data, data.count) == kIOReturnSuccess
    }

    /// Escucha input reports hasta que `accept` devuelva un valor o venza el timeout.
    /// `send` se ejecuta después de registrar el callback, para no perder la respuesta.
    func listen<T>(timeout: TimeInterval, send: () -> Void = {}, accept: ([UInt8]) -> T?) -> T? {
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
                if let value = accept(received.removeFirst()) { return value }
            }
            let remaining = deadline.timeIntervalSinceNow
            if remaining <= 0 { return nil }
            CFRunLoopRunInMode(CFRunLoopMode(runLoopMode), min(remaining, 0.05), true)
        }
    }
}
