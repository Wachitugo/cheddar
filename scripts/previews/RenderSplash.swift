// Renderiza la animación de inicio a docs/images/splash.gif (frames reales de SplashView).
// Uso: scripts/render-splash.sh  (también lo llama scripts/render-previews.sh)
import AppKit
import ImageIO
import SwiftUI
import UniformTypeIdentifiers

@main
enum RenderSplash {
    @MainActor
    static func main() {
        let args = CommandLine.arguments.dropFirst()
        let out = URL(fileURLWithPath: args.first ?? "docs/images/splash.gif")
        let framesDir = args.dropFirst().first.map { URL(fileURLWithPath: $0) }
        if let framesDir { try? FileManager.default.createDirectory(at: framesDir, withIntermediateDirectories: true) }

        let readingAt = 0.85
        let exitAt = 1.6
        // (tiempo, duración del frame en el GIF)
        var timeline: [(t: Double, delay: Double)] = stride(from: 0.0, to: exitAt, by: 0.05).map { ($0, 0.05) }
        timeline[timeline.count - 1].delay = 1.4                  // pausa en el estado final
        timeline += stride(from: exitAt, through: exitAt + 0.25, by: 0.05).map { ($0, 0.05) }
        timeline.append((exitAt + 0.5, 0.6))                      // fondo vacío antes de repetir

        let images: [(CGImage, Double)] = timeline.enumerated().map { index, frame in
            let status: SplashStatus = frame.t >= readingAt ? .reading(name: "AJ159 Pro", percent: 100) : .searching
            let view = Stage {
                SplashView(t: frame.t, mode: .full, status: status, readingTime: readingAt,
                           exitStart: frame.t >= exitAt ? exitAt : nil, liveMaterial: false, fadeContent: true)
            }
            let image = render(view)
            if let framesDir {
                let rep = NSBitmapImageRep(cgImage: image)
                try? rep.representation(using: .png, properties: [:])?
                    .write(to: framesDir.appendingPathComponent(String(format: "frame-%02d.png", index)))
            }
            return (image, frame.delay)
        }

        guard let dest = CGImageDestinationCreateWithURL(out as CFURL, UTType.gif.identifier as CFString, images.count, nil) else {
            fatalError("Could not create \(out.path)")
        }
        CGImageDestinationSetProperties(dest, [kCGImagePropertyGIFDictionary: [kCGImagePropertyGIFLoopCount: 0]] as CFDictionary)
        for (image, delay) in images {
            CGImageDestinationAddImage(dest, image, [kCGImagePropertyGIFDictionary: [
                kCGImagePropertyGIFDelayTime: delay, kCGImagePropertyGIFUnclampedDelayTime: delay,
            ]] as CFDictionary)
        }
        guard CGImageDestinationFinalize(dest) else { fatalError("Could not write \(out.path)") }
        print("✓ \(out.path) (\(images.count) frames)")
    }

    @MainActor
    static func render<V: View>(_ view: V) -> CGImage {
        let renderer = ImageRenderer(content: view)
        renderer.scale = 2
        guard let image = renderer.cgImage else { fatalError("Could not render the splash") }
        return image
    }
}

/// Fondo tipo escritorio para que se vea el panel flotante y su sombra.
private struct Stage<Content: View>: View {
    @ViewBuilder var content: Content

    var body: some View {
        content
            .shadow(color: .black.opacity(0.45), radius: 18, y: 10)
            .frame(width: 440, height: 330)
            .background(
                LinearGradient(colors: [Color(red: 0.23, green: 0.25, blue: 0.36), Color(red: 0.12, green: 0.11, blue: 0.18)],
                               startPoint: .topLeading, endPoint: .bottomTrailing))
    }
}
