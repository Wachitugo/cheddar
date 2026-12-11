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

    /// Agrega un puntito arriba a la derecha (hay una actualización disponible).
    /// Mantiene el modo *template* del ícono original para que siga el tema de la barra.
    static func withUpdateBadge(_ base: NSImage) -> NSImage {
        let dot: CGFloat = 4.5
        let size = NSSize(width: base.size.width + dot * 0.6, height: base.size.height)
        let image = NSImage(size: size, flipped: false) { _ in
            base.draw(in: NSRect(origin: .zero, size: base.size))
            let rect = NSRect(x: size.width - dot, y: size.height - dot, width: dot, height: dot)
            if base.isTemplate {
                // Recorta un anillo alrededor del punto para que se lea sobre el contorno.
                NSGraphicsContext.current?.compositingOperation = .clear
                NSBezierPath(ovalIn: rect.insetBy(dx: -1, dy: -1)).fill()
                NSGraphicsContext.current?.compositingOperation = .sourceOver
                NSColor.black.setFill()
            } else {
                NSColor.systemBlue.setFill()
            }
            NSBezierPath(ovalIn: rect).fill()
            return true
        }
        image.isTemplate = base.isTemplate
        image.accessibilityDescription = (base.accessibilityDescription ?? "Cheddar") + ", actualización disponible"
        return image
    }
}
