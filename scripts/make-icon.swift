// Dibuja el ícono de Cheddar: squircle oscuro con degradado + mouse con nivel "queso".
// Uso: swift scripts/make-icon.swift <directorio-salida.iconset>
import AppKit

let out = CommandLine.arguments.dropFirst().first ?? "build/AppIcon.iconset"
try? FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)

func render(_ px: Int) -> Data {
    let s = CGFloat(px)
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8,
                               samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                               colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    let u = s / 1024

    // Fondo: squircle con margen estándar de macOS (824/1024).
    let bg = NSRect(x: 100 * u, y: 100 * u, width: 824 * u, height: 824 * u)
    let squircle = NSBezierPath(roundedRect: bg, xRadius: 185 * u, yRadius: 185 * u)
    NSGraphicsContext.current?.saveGraphicsState()
    let shadow = NSShadow()
    shadow.shadowColor = NSColor.black.withAlphaComponent(0.35)
    shadow.shadowOffset = NSSize(width: 0, height: -10 * u)
    shadow.shadowBlurRadius = 24 * u
    shadow.set()
    NSColor.black.setFill(); squircle.fill()
    NSGraphicsContext.current?.restoreGraphicsState()
    NSGradient(colors: [NSColor(calibratedRed: 0.20, green: 0.22, blue: 0.27, alpha: 1),
                        NSColor(calibratedRed: 0.06, green: 0.07, blue: 0.09, alpha: 1)])!
        .draw(in: squircle, angle: -90)
    // Brillo sutil arriba.
    NSGradient(colors: [NSColor.white.withAlphaComponent(0.10), NSColor.white.withAlphaComponent(0)])!
        .draw(in: NSBezierPath(roundedRect: NSRect(x: bg.minX, y: bg.midY, width: bg.width, height: bg.height / 2),
                               xRadius: 185 * u, yRadius: 185 * u), angle: -90)

    // Mouse.
    let mw = 330 * u, mh = 520 * u
    let mouse = NSRect(x: (s - mw) / 2, y: (s - mh) / 2 - 10 * u, width: mw, height: mh)
    let body = NSBezierPath(roundedRect: mouse, xRadius: mw / 2, yRadius: mw / 2)
    NSColor(calibratedWhite: 0.92, alpha: 1).setStroke()
    body.lineWidth = 34 * u
    body.stroke()

    // Rueda.
    NSColor(calibratedWhite: 0.92, alpha: 1).setFill()
    NSBezierPath(roundedRect: NSRect(x: s / 2 - 17 * u, y: mouse.maxY - 175 * u, width: 34 * u, height: 90 * u),
                 xRadius: 17 * u, yRadius: 17 * u).fill()

    // Nivel de batería "queso cheddar": amarillo con degradado y algunos agujeros.
    let inner = mouse.insetBy(dx: 62 * u, dy: 62 * u)
    let level = NSRect(x: inner.minX, y: inner.minY, width: inner.width, height: inner.height * 0.55)
    NSGraphicsContext.current?.saveGraphicsState()
    NSBezierPath(roundedRect: inner, xRadius: inner.width / 2, yRadius: inner.width / 2).addClip()
    NSGradient(colors: [NSColor(calibratedRed: 1.00, green: 0.86, blue: 0.35, alpha: 1),
                        NSColor(calibratedRed: 0.98, green: 0.64, blue: 0.13, alpha: 1)])!
        .draw(in: level, angle: -90)
    let holes: [(x: CGFloat, y: CGFloat, r: CGFloat)] = [(0.30, 0.62, 0.11), (0.66, 0.36, 0.14), (0.40, 0.20, 0.07), (0.78, 0.74, 0.06)]
    NSColor(calibratedRed: 0.85, green: 0.50, blue: 0.08, alpha: 0.55).setFill()
    for h in holes {
        let r = h.r * inner.width
        NSBezierPath(ovalIn: NSRect(x: level.minX + h.x * level.width - r, y: level.minY + h.y * level.height - r,
                                    width: r * 2, height: r * 2)).fill()
    }
    NSGraphicsContext.current?.restoreGraphicsState()

    NSGraphicsContext.restoreGraphicsState()
    return rep.representation(using: .png, properties: [:])!
}

for size in [16, 32, 128, 256, 512] {
    try! render(size).write(to: URL(fileURLWithPath: "\(out)/icon_\(size)x\(size).png"))
    try! render(size * 2).write(to: URL(fileURLWithPath: "\(out)/icon_\(size)x\(size)@2x.png"))
}
print("✓ \(out)")
