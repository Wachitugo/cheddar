import AppKit

/// Dibuja la silueta de un mouse cuyo interior se llena según el porcentaje.
/// Sin color se devuelve como *template* para que siga el tema de la barra de menú.
enum StatusIcon {
    static func mouse(percent: Int?, color: NSColor? = nil) -> NSImage {
        let image = NSImage(size: NSSize(width: 12, height: 18), flipped: false) { _ in
            let ink = color ?? .black
            let body = NSRect(x: 0.75, y: 0.75, width: 10.5, height: 16.5)
            let outline = NSBezierPath(roundedRect: body, xRadius: 5.25, yRadius: 5.25)
            outline.lineWidth = 1.5
            ink.setStroke()
            outline.stroke()

            ink.setFill()
            NSBezierPath(roundedRect: NSRect(x: 5.25, y: 11.5, width: 1.5, height: 3), xRadius: 0.75, yRadius: 0.75).fill()

            if let percent {
                let inner = body.insetBy(dx: 2.25, dy: 2.25)
                let height = max(1.5, inner.height * 0.62 * CGFloat(percent) / 100)
                NSGraphicsContext.current?.saveGraphicsState()
                NSBezierPath(roundedRect: inner, xRadius: 3, yRadius: 3).addClip()
                NSBezierPath(rect: NSRect(x: inner.minX, y: inner.minY, width: inner.width, height: height)).fill()
                NSGraphicsContext.current?.restoreGraphicsState()
            }
            return true
        }
        image.isTemplate = (color == nil)
        image.accessibilityDescription = "Batería del mouse"
        return image
    }

    static func symbol(color: NSColor? = nil) -> NSImage? {
        let image = NSImage(systemSymbolName: "computermouse.fill", accessibilityDescription: "Batería del mouse")
        guard let color else { return image }
        return image?.withSymbolConfiguration(.init(paletteColors: [color]))
    }

    static func image(style: IconStyle, percent: Int?, color: NSColor?) -> NSImage? {
        switch style {
        case .mouseLevel: return mouse(percent: percent, color: color)
        case .systemSymbol: return symbol(color: color)
        case .textOnly: return nil
        }
    }
}
