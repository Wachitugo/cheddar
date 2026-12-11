import AppKit
import Combine
import SwiftUI

/// Shows the launch animation in a borderless floating panel. It never blocks the app: the menu bar
/// item and the device manager keep working behind it. A click or Esc skips it.
final class SplashController {
    /// Live state read by the SwiftUI content.
    final class Model: ObservableObject {
        let start = Date()
        @Published var status: SplashStatus = .none
        @Published var readingTime: Double?
        @Published var exitStart: Double?
        var elapsed: Double { Date().timeIntervalSince(start) }
    }

    /// Only once per process: reopening the app (Finder, Spotlight) doesn't replay it.
    private static var hasShown = false

    private let mode: SplashMode
    private let model = Model()
    private var panel: SplashPanel?
    private var tick: Timer?
    private let status: () -> SplashStatus
    private let onFinished: () -> Void

    /// - Parameters:
    ///   - status: current status of the primary mouse, polled while the splash is visible.
    ///   - onFinished: called after the panel is gone (the app uses it to point at the menu bar icon).
    init(mode: SplashMode, status: @escaping () -> SplashStatus, onFinished: @escaping () -> Void) {
        self.mode = mode
        self.status = status
        self.onFinished = onFinished
    }

    func show() {
        guard mode != .none, !Self.hasShown else { return }
        Self.hasShown = true
        model.status = status()
        if case .reading = model.status { model.readingTime = 0 }

        let margin: CGFloat = 12  // room for the exit scale (1.03) without clipping
        let size = NSSize(width: SplashView.size.width + margin * 2, height: SplashView.size.height + margin * 2)
        let panel = SplashPanel(contentRect: NSRect(origin: .zero, size: size))
        panel.onCancel = { [weak self] in self?.dismiss() }
        let root = SplashContainer(model: model, mode: mode) { [weak self] in self?.dismiss() }
            .frame(width: size.width, height: size.height)
        let host = NSHostingView(rootView: root)
        host.frame = NSRect(origin: .zero, size: size)
        panel.contentView = host
        panel.setFrameOrigin(Self.origin(for: size))
        panel.alphaValue = 0
        panel.orderFrontRegardless()
        panel.makeKey()
        self.panel = panel

        NSAnimationContext.runAnimationGroup { context in
            context.duration = mode == .reduced ? 0.25 : 0.22
            context.timingFunction = CAMediaTimingFunction(name: .easeOut)
            panel.animator().alphaValue = 1
        }
        // The window shadow follows the rounded, translucent content once it has been drawn.
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.05) { [weak panel] in panel?.invalidateShadow() }

        tick = Timer.scheduledTimer(withTimeInterval: 0.05, repeats: true) { [weak self] _ in self?.update() }
        RunLoop.main.add(tick!, forMode: .common)
    }

    private func update() {
        guard model.exitStart == nil else { return }
        let current = status()
        if current != model.status {
            if case .reading = current, model.readingTime == nil { model.readingTime = model.elapsed }
            model.status = current
        }
        let hasReading: Bool
        if case .reading = current { hasReading = true } else { hasReading = false }
        if SplashPolicy.shouldDismiss(mode: mode, elapsed: model.elapsed, hasReading: hasReading,
                                      expectingReading: current != .none) {
            dismiss()
        }
    }

    /// Starts the exit animation (also used to skip it).
    func dismiss() {
        guard let panel, model.exitStart == nil else { return }
        model.exitStart = model.elapsed
        tick?.invalidate()
        tick = nil
        NSAnimationContext.runAnimationGroup({ context in
            context.duration = SplashPolicy.exitDuration(mode)
            context.timingFunction = CAMediaTimingFunction(name: .easeIn)
            panel.animator().alphaValue = 0
        }, completionHandler: { [weak self] in
            panel.orderOut(nil)
            panel.contentView = nil
            self?.panel = nil
            self?.onFinished()
        })
    }

    /// Centered on the screen with the mouse pointer (or the main screen), slightly above the middle.
    private static func origin(for size: NSSize) -> NSPoint {
        let mouse = NSEvent.mouseLocation
        let screen = NSScreen.screens.first { NSMouseInRect(mouse, $0.frame, false) } ?? NSScreen.main
        let frame = screen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
        return NSPoint(x: frame.midX - size.width / 2, y: frame.midY - size.height / 2 + frame.height * 0.06)
    }
}

/// Drives `SplashView` with the display's refresh rate.
private struct SplashContainer: View {
    @ObservedObject var model: SplashController.Model
    let mode: SplashMode
    let onSkip: () -> Void

    var body: some View {
        TimelineView(.animation) { context in
            SplashView(t: context.date.timeIntervalSince(model.start), mode: mode, status: model.status,
                       readingTime: model.readingTime, exitStart: model.exitStart)
        }
        .contentShape(Rectangle())
        .onTapGesture(perform: onSkip)
        .accessibilityAddTraits(.isButton)
        .accessibilityAction(.escape, onSkip)
    }
}

/// Borderless, transparent, non-activating panel: it can receive Esc without stealing focus from
/// the app the user was in.
final class SplashPanel: NSPanel {
    var onCancel: (() -> Void)?

    init(contentRect: NSRect) {
        super.init(contentRect: contentRect, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = true
        level = .floating
        isFloatingPanel = true
        hidesOnDeactivate = false
        isMovable = false
        isReleasedWhenClosed = false
        collectionBehavior = [.canJoinAllSpaces, .transient, .ignoresCycle, .fullScreenAuxiliary]
        title = "Cheddar"
    }

    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }

    override func cancelOperation(_ sender: Any?) { onCancel?() }

    override func keyDown(with event: NSEvent) {
        if event.keyCode == 53 { onCancel?() } else { super.keyDown(with: event) }  // 53 = Esc
    }
}
