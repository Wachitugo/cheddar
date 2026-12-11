// Genera el fondo de la ventana del DMG (660×400 pt, @1x y @2x): flecha de la app a Aplicaciones.
// Uso: swift scripts/make-dmg-background.swift <carpeta-salida>
import AppKit

let out = URL(fileURLWithPath: CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : ".")
let size = NSSize(width: 660, height: 400)

func render(scale: CGFloat) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: Int(size.width * scale), pixelsHigh: Int(size.height * scale),
                               bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                               colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    rep.size = size
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    let rect = NSRect(origin: .zero, size: size)

    // Fondo claro color crema (Finder dibuja los nombres de los íconos en negro).
    NSGradient(starting: NSColor(calibratedRed: 1.0, green: 0.98, blue: 0.93, alpha: 1),
               ending: NSColor(calibratedRed: 0.97, green: 0.92, blue: 0.80, alpha: 1))!.draw(in: rect, angle: -90)

    // Flecha entre los dos íconos (centros en x = 165 y x = 495, y = 200 desde arriba).
    let y: CGFloat = size.height - 200
    let arrow = NSBezierPath()
    arrow.move(to: NSPoint(x: 255, y: y))
    arrow.line(to: NSPoint(x: 395, y: y))
    arrow.lineWidth = 6
    arrow.lineCapStyle = .round
    let cheese = NSColor(calibratedRed: 0.96, green: 0.66, blue: 0.10, alpha: 1)
    cheese.setStroke()
    arrow.stroke()
    let head = NSBezierPath()
    head.move(to: NSPoint(x: 410, y: y))
    head.line(to: NSPoint(x: 388, y: y + 16))
    head.line(to: NSPoint(x: 388, y: y - 16))
    head.close()
    cheese.setFill()
    head.fill()

    // Textos.
    let style = NSMutableParagraphStyle()
    style.alignment = .center
    func text(_ string: String, top: CGFloat, fontSize: CGFloat, weight: NSFont.Weight, alpha: CGFloat) {
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: fontSize, weight: weight),
            .foregroundColor: NSColor(calibratedWhite: 0.15, alpha: alpha),
            .paragraphStyle: style,
        ]
        let height = fontSize * 1.6
        NSAttributedString(string: string, attributes: attrs)
            .draw(in: NSRect(x: 0, y: size.height - top - height, width: size.width, height: height))
    }
    text("Arrastra Cheddar a Aplicaciones", top: 48, fontSize: 20, weight: .semibold, alpha: 0.95)
    text("La primera vez: clic derecho en la app → Abrir", top: 320, fontSize: 13, weight: .regular, alpha: 0.6)

    NSGraphicsContext.restoreGraphicsState()
    return rep.representation(using: .png, properties: [:])!
}

try! render(scale: 1).write(to: out.appendingPathComponent("background.png"))
try! render(scale: 2).write(to: out.appendingPathComponent("background@2x.png"))
print("✓ fondo del DMG en \(out.path)")
