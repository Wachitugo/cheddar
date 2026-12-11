import SwiftUI

/// Ventana "Actualización disponible" con las novedades del release.
struct UpdateView: View {
    let release: ReleaseInfo
    let currentVersion: String
    var onDownload: () -> Void
    var onLater: () -> Void
    var onSkip: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack(spacing: 14) {
                Image(nsImage: NSApp.applicationIconImage)
                    .resizable().frame(width: 64, height: 64)
                VStack(alignment: .leading, spacing: 4) {
                    Text(L("A new version of Cheddar is available")).font(.title3.weight(.semibold))
                    Text(L("Cheddar %@ is available. You have %@.", release.version?.description ?? release.tagName, currentVersion))
                        .foregroundStyle(.secondary)
                    if let date = release.publishedAt {
                        Text(L("Released on %@", date.formatted(Date.FormatStyle(date: .long, time: .omitted).locale(AppLanguage.locale))))
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
            }

            Text(L("What's new")).font(.headline)
            ScrollView {
                ReleaseNotesView(markdown: release.body ?? "")
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(12)
            }
            .frame(height: 260)
            .background(RoundedRectangle(cornerRadius: 8).fill(Color(nsColor: .textBackgroundColor)))
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(Color(nsColor: .separatorColor)))

            HStack {
                Button(L("Skip this version"), action: onSkip)
                Spacer()
                Button(L("Later"), action: onLater).keyboardShortcut(.cancelAction)
                Button(L("Download"), action: onDownload).keyboardShortcut(.defaultAction)
            }
        }
        .padding(20)
        .frame(width: 520)
    }
}

/// Renderiza el Markdown de un release (títulos, listas y formato en línea) sin dependencias.
struct ReleaseNotesView: View {
    let markdown: String

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            if lines.isEmpty {
                Text(L("This release has no notes.")).foregroundStyle(.secondary)
            }
            ForEach(Array(lines.enumerated()), id: \.offset) { _, line in
                switch line {
                case .heading(let text):
                    Text(Self.inline(text)).font(.headline).padding(.top, 4)
                case .bullet(let text, let level):
                    HStack(alignment: .firstTextBaseline, spacing: 6) {
                        Text("•").foregroundStyle(.secondary)
                        Text(Self.inline(text)).fixedSize(horizontal: false, vertical: true)
                    }
                    .padding(.leading, CGFloat(level) * 14)
                case .paragraph(let text):
                    Text(Self.inline(text)).fixedSize(horizontal: false, vertical: true)
                }
            }
        }
        .textSelection(.enabled)
    }

    enum Line { case heading(String), bullet(String, level: Int), paragraph(String) }

    var lines: [Line] { Self.parse(markdown) }

    static func parse(_ markdown: String) -> [Line] {
        markdown.components(separatedBy: .newlines).compactMap { raw -> Line? in
            let trimmed = raw.trimmingCharacters(in: .whitespaces)
            guard !trimmed.isEmpty else { return nil }
            if trimmed.hasPrefix("#") {
                return .heading(String(trimmed.drop(while: { $0 == "#" })).trimmingCharacters(in: .whitespaces))
            }
            if trimmed.hasPrefix("- ") || trimmed.hasPrefix("* ") {
                let indent = raw.prefix(while: { $0 == " " }).count
                return .bullet(String(trimmed.dropFirst(2)), level: indent / 2)
            }
            return .paragraph(trimmed)
        }
    }

    static func inline(_ text: String) -> AttributedString {
        (try? AttributedString(markdown: text, options: .init(interpretedSyntax: .inlineOnlyPreservingWhitespace)))
            ?? AttributedString(text)
    }
}
