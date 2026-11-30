import Foundation

/// Findet zu einem gesprochenen Programmnamen die passende installierte App.
/// Reine Textlogik ohne macOS-Abhängigkeit – die Windows-Version (AppMatcher.cs) rechnet exakt gleich,
/// beide werden gegen Tests/Fixtures/app-matching.json geprüft.
enum AppMatcher {
    /// Ab dieser Punktzahl gilt ein Treffer.
    static let minScore = 60

    /// Kleinbuchstaben, ohne Akzente, ß → ss, nur Buchstaben und Ziffern.
    static func normalize(_ s: String) -> String {
        fold(s).filter { $0.isASCII && ($0.isLetter || $0.isNumber) }
    }

    static func tokens(_ s: String) -> [String] {
        fold(s)
            .split { !($0.isASCII && ($0.isLetter || $0.isNumber)) }
            .map(String.init)
    }

    private static func fold(_ s: String) -> String {
        s.lowercased()
            .replacingOccurrences(of: "ß", with: "ss")
            .folding(options: [.diacriticInsensitive, .caseInsensitive], locale: Locale(identifier: "en_US_POSIX"))
    }

    /// 0 = passt nicht, 100 = exakt.
    static func score(query: String, name: String) -> Int {
        let q = normalize(query), n = normalize(name)
        guard q.count >= 2, !n.isEmpty else { return 0 }
        if q == n { return 100 }

        let qt = tokens(query), nt = tokens(name)
        // Versionsnummern weg: „Adobe Photoshop 2025“ → „adobephotoshop“
        let nCore = nt.filter { !$0.allSatisfy(\.isNumber) }.joined()
        if !nCore.isEmpty, q == nCore { return 98 }
        if qt.count == 1, nt.contains(q) { return 92 }
        if q.count >= 3, n.hasPrefix(q) { return 90 }
        let wordTokens = qt.filter { $0.count >= 2 }
        if !wordTokens.isEmpty, wordTokens.allSatisfy({ t in
            nt.contains { $0 == t || (t.count >= 3 && $0.hasPrefix(t)) }
        }) { return 85 }
        if q.count >= 4, n.contains(q) { return 75 }
        if n.count >= 4, qt.count <= 2, q.contains(n) { return 70 }

        var best = 0.0
        for candidate in [n, nCore] + nt.filter({ $0.count >= 4 }) where !candidate.isEmpty {
            best = max(best, similarity(q, candidate))
        }
        return best >= 0.74 ? Int(best * 85) : 0
    }

    /// Bester Treffer (Index in `names`) oder nil. Gleichstand: kürzerer Name gewinnt, dann der erste.
    static func bestIndex(query: String, names: [String], minScore: Int = minScore) -> (index: Int, score: Int)? {
        var best: (index: Int, score: Int, length: Int)?
        for (i, name) in names.enumerated() {
            let s = score(query: query, name: name)
            guard s >= minScore else { continue }
            let len = normalize(name).count
            if best == nil || s > best!.score || (s == best!.score && len < best!.length) {
                best = (i, s, len)
            }
        }
        return best.map { ($0.index, $0.score) }
    }

    static func similarity(_ a: String, _ b: String) -> Double {
        let longest = max(a.count, b.count)
        guard longest > 0 else { return 1 }
        return 1 - Double(levenshtein(a, b)) / Double(longest)
    }

    static func levenshtein(_ a: String, _ b: String) -> Int {
        let a = Array(a), b = Array(b)
        if a.isEmpty { return b.count }
        if b.isEmpty { return a.count }
        var prev = Array(0...b.count)
        var cur = [Int](repeating: 0, count: b.count + 1)
        for i in 1...a.count {
            cur[0] = i
            for j in 1...b.count {
                cur[j] = min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1))
            }
            swap(&prev, &cur)
        }
        return prev[b.count]
    }
}

/// Schnellweg ohne KI: „Öffne Spotify“, „Mach mal den Rechner auf“, „Kannst du Steam starten?“.
/// Erkennt nur eindeutige Öffnen-Befehle. Alles andere (Dateien, Dokumente erstellen, Fragen) geht an die KI.
/// Gleiche Regeln wie QuickIntent.cs, geprüft gegen Tests/Fixtures/quick-intent.json.
enum QuickIntent: Equatable {
    case app(String)
    case website(String)

    private static let leadingFillers =
        #"^(?:hey|hallo|hi|ok|okay|helferlein|bitte|und|jetzt|dann|also|so|kannst du|könntest du|würdest du|kannst|könntest|can you|could you|please)(?:[\s,]+|$)"#
    private static let patterns = [
        #"^(?:öffne|öffnest|oeffne|öffnen|starte|startest|starten|start|open|launch|run)\s+(.+)$"#,
        #"^(?:mach|mache|machst|ruf|rufe)\s+(.+?)\s+(?:auf|an)$"#,
        #"^(.+?)\s+(?:öffnen|oeffnen|starten|aufmachen|öffnest|startest)$"#,
    ]
    private static let targetLeading =
        #"^(?:mir|mal|bitte|doch|schnell|kurz|einmal|das|die|den|dem|der|the|programm|app|anwendung|application)\s+"#
    private static let targetTrailing =
        #"\s+(?:bitte|mal|für mich|for me|please|jetzt|schnell|auf|an|app|programm)$"#
    /// Klingt nach Datei oder neuem Dokument → nicht hier entscheiden.
    private static let fileWords =
        #"\b(?:mein|meine|meinen|meinem|meiner|my|letzte|letzten|letztes|eine|einen|ein|datei|dateien|dokument|ordner|brief|foto|fotos|bild|bilder|präsentation|tabelle|liste|pdf|file|folder)\b"#
    private static let website = #"^(?:https?://)?[a-z0-9-]+(?:\.[a-z0-9-]+)+(?:/\S*)?$"#

    static func parse(_ text: String) -> QuickIntent? {
        var t = text.lowercased()
            .replacingOccurrences(of: #"\s+"#, with: " ", options: .regularExpression)
            .trimmingCharacters(in: .whitespacesAndNewlines)
            .trimmingCharacters(in: CharacterSet(charactersIn: ".!?,;: "))
        t = stripRepeatedly(t, leadingFillers)

        var target: String?
        for p in patterns {
            if let m = firstGroup(p, in: t) { target = m; break }
        }
        guard var target else { return nil }
        target = stripRepeatedly(target, targetLeading)
        target = stripRepeatedly(target, targetTrailing)
        target = target.trimmingCharacters(in: .whitespaces)
        guard !target.isEmpty else { return nil }

        let site = target.replacingOccurrences(of: " punkt ", with: ".").replacingOccurrences(of: " dot ", with: ".")
        if site.range(of: website, options: .regularExpression) != nil { return .website(site) }

        if t.range(of: fileWords, options: .regularExpression) != nil { return nil }
        guard target.split(separator: " ").count <= 5 else { return nil }
        return .app(target)
    }

    private static func stripRepeatedly(_ s: String, _ pattern: String) -> String {
        var s = s
        while let r = s.range(of: pattern, options: .regularExpression) {
            s.removeSubrange(r)
            s = s.trimmingCharacters(in: .whitespaces)
        }
        return s
    }

    private static func firstGroup(_ pattern: String, in s: String) -> String? {
        guard let re = try? NSRegularExpression(pattern: pattern),
              let m = re.firstMatch(in: s, range: NSRange(s.startIndex..., in: s)),
              m.numberOfRanges > 1, let r = Range(m.range(at: 1), in: s) else { return nil }
        return String(s[r])
    }
}
