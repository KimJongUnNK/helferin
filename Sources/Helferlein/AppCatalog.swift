import AppKit
import Foundation

/// Alle Programme auf diesem Mac – nicht nur die ArtCraft-Familie.
/// Liest Programme, Dienstprogramme und System-Apps ein (inkl. deutscher Namen wie „Rechner“)
/// und findet zu „Spotify“, „Rechner“ oder „Photoshop“ die richtige App.
final class AppCatalog: @unchecked Sendable {
    struct Entry: Sendable, Hashable {
        let url: URL
        /// Anzeigename (lokalisiert, z. B. „Rechner“).
        let name: String
        /// Alle Namen, unter denen die App gefunden wird.
        let names: [String]
        let bundleID: String?
    }

    static let shared = AppCatalog()

    private let lock = NSLock()
    private var entries: [Entry] = []
    private var loadedAt = Date.distantPast

    /// Ordner, in denen Programme liegen (bis 3 Ebenen tief, z. B. /Applications/Adobe Photoshop 2025/…).
    static var searchDirs: [URL] {
        let home = FileManager.default.homeDirectoryForCurrentUser
        return [
            "/Applications", "/Applications/Utilities", "/System/Applications", "/System/Applications/Utilities",
            "/System/Library/CoreServices/Applications", "/Library/Application Support/Steam/steamapps/common",
        ].map { URL(fileURLWithPath: $0) } + [
            home.appendingPathComponent("Applications"),
            home.appendingPathComponent("Library/Application Support/Steam/steamapps/common"),
        ]
    }

    /// Ein paar Apps, die außerhalb der Programme-Ordner liegen.
    static let extraApps = ["/System/Library/CoreServices/Finder.app"]

    /// Wie man Programme nennt ↔ wie sie auf dem Mac heißen (für englische Systeme und Umgangssprache).
    static let aliases: [String: [String]] = [
        "taschenrechner": ["Calculator", "Rechner"], "rechner": ["Calculator", "Rechner"],
        "einstellungen": ["System Settings", "Systemeinstellungen", "System Preferences"],
        "systemeinstellungen": ["System Settings", "Systemeinstellungen", "System Preferences"],
        "kalender": ["Calendar", "Kalender"], "notizen": ["Notes", "Notizen"],
        "erinnerungen": ["Reminders", "Erinnerungen"], "fotos": ["Photos", "Fotos"],
        "musik": ["Music", "Musik"], "karten": ["Maps", "Karten"], "kontakte": ["Contacts", "Kontakte"],
        "nachrichten": ["Messages", "Nachrichten"], "sms": ["Messages", "Nachrichten"],
        "vorschau": ["Preview", "Vorschau"], "uhr": ["Clock", "Uhr"], "wecker": ["Clock", "Uhr"],
        "wetter": ["Weather", "Wetter"], "bucher": ["Books", "Bücher"], "aktien": ["Stocks", "Aktien"],
        "taskmanager": ["Activity Monitor", "Aktivitätsanzeige"], "aktivitatsanzeige": ["Activity Monitor", "Aktivitätsanzeige"],
        "festplattendienstprogramm": ["Disk Utility", "Festplattendienstprogramm"],
        "bildschirmfoto": ["Screenshot", "Bildschirmfoto"], "screenshot": ["Screenshot", "Bildschirmfoto"],
        "schlusselbund": ["Keychain Access", "Schlüsselbundverwaltung"], "passworter": ["Passwords", "Passwörter"],
        "kamera": ["Photo Booth"], "sprachmemos": ["Voice Memos", "Sprachmemos"],
        "texteditor": ["TextEdit"], "editor": ["TextEdit"], "dateien": ["Finder"], "explorer": ["Finder"],
        "dateimanager": ["Finder"], "konsole": ["Terminal"], "kommandozeile": ["Terminal"], "cmd": ["Terminal"],
        "appstore": ["App Store"], "vscode": ["Visual Studio Code"], "code": ["Visual Studio Code"],
        "chrome": ["Google Chrome"], "zoom": ["zoom.us"], "word": ["Microsoft Word"], "excel": ["Microsoft Excel"],
        "powerpoint": ["Microsoft PowerPoint"], "outlook": ["Microsoft Outlook"], "teams": ["Microsoft Teams"],
        "acrobat": ["Adobe Acrobat", "Adobe Acrobat Reader"], "pdfacrobat": ["Adobe Acrobat", "Adobe Acrobat Reader"],
    ]

    /// Alle Einträge; liest neu ein, wenn älter als `maxAge` Sekunden.
    func all(maxAge: TimeInterval = 300) -> [Entry] {
        lock.lock()
        let fresh = Date().timeIntervalSince(loadedAt) < maxAge
        let cached = entries
        lock.unlock()
        if fresh, !cached.isEmpty { return cached }
        return reload()
    }

    /// Programme neu einlesen (dauert meist unter 0,2 Sekunden).
    @discardableResult
    func reload() -> [Entry] {
        var seen = Set<String>()
        var result: [Entry] = []
        let fm = FileManager.default
        func add(_ url: URL) {
            let path = url.resolvingSymlinksInPath().path
            guard seen.insert(path).inserted else { return }
            let bundle = Bundle(url: url)
            let info = bundle?.localizedInfoDictionary ?? [:]
            let base = bundle?.infoDictionary ?? [:]
            // Hintergrund-Helfer (LSUIElement/LSBackgroundOnly) sind keine Programme zum Öffnen
            if (base["LSBackgroundOnly"] as? Bool) == true { return }
            let file = url.deletingPathExtension().lastPathComponent
            let display = fm.displayName(atPath: url.path).replacingOccurrences(of: ".app", with: "")
            var names = [display, file]
            for key in ["CFBundleDisplayName", "CFBundleName"] {
                if let v = info[key] as? String { names.append(v) }
                if let v = base[key] as? String { names.append(v) }
            }
            var unique: [String] = []
            for n in names where !n.isEmpty && !unique.contains(n) { unique.append(n) }
            result.append(Entry(url: url, name: display.isEmpty ? file : display, names: unique,
                                bundleID: bundle?.bundleIdentifier))
        }
        func scan(_ dir: URL, depth: Int) {
            guard depth <= 3, let items = try? fm.contentsOfDirectory(
                at: dir, includingPropertiesForKeys: [.isDirectoryKey], options: [.skipsHiddenFiles]) else { return }
            for item in items {
                if item.pathExtension == "app" {
                    add(item)
                } else if (try? item.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true {
                    scan(item, depth: depth + 1)
                }
            }
        }
        for dir in Self.searchDirs { scan(dir, depth: 1) }
        for path in Self.extraApps where fm.fileExists(atPath: path) { add(URL(fileURLWithPath: path)) }

        lock.lock()
        entries = result
        loadedAt = Date()
        lock.unlock()
        return result
    }

    /// Beste App zu einem gesprochenen Namen. `excluding` = Pfade, die nicht geöffnet werden dürfen.
    func find(_ spoken: String, excluding: Set<String> = [], minScore: Int = AppMatcher.minScore) -> Entry? {
        let apps = all().filter { !excluding.contains($0.url.path) }
        if let hit = Self.match(spoken, in: apps, minScore: minScore) { return hit }
        // Nichts gefunden – vielleicht wurde gerade etwas installiert: einmal frisch einlesen
        let fresh = reload().filter { !excluding.contains($0.url.path) }
        return Self.match(spoken, in: fresh, minScore: minScore)
    }

    static func match(_ spoken: String, in apps: [Entry], minScore: Int) -> Entry? {
        let key = AppMatcher.normalize(spoken)
        // 1. Bekannter Spitzname → exakter App-Name
        if let targets = aliases[key] {
            for t in targets {
                if let hit = apps.first(where: { $0.names.contains { AppMatcher.normalize($0) == AppMatcher.normalize(t) } }) {
                    return hit
                }
            }
        }
        // 2. Unscharf über alle Namen jeder App
        var flat: [(entry: Int, name: String)] = []
        for (i, e) in apps.enumerated() { for n in e.names { flat.append((i, n)) } }
        guard let best = AppMatcher.bestIndex(query: spoken, names: flat.map(\.name), minScore: minScore) else { return nil }
        return apps[flat[best.index].entry]
    }
}
