import Foundation
import XCTest
@testable import Helferlein

/// Liest die gemeinsamen Testfälle (Tests/Fixtures/*.json) – dieselben prüft die Windows-Version.
private func fixture(_ name: String) throws -> [String: Any] {
    let root = URL(fileURLWithPath: #filePath)
        .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
    let data = try Data(contentsOf: root.appendingPathComponent("Tests/Fixtures/\(name)"))
    return try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
}

final class AppMatchingTests: XCTestCase {
    func testSharedMatchingCases() throws {
        let f = try fixture("app-matching.json")
        let apps = try XCTUnwrap(f["apps"] as? [String])
        let cases = try XCTUnwrap(f["cases"] as? [[String: Any]])
        XCTAssertGreaterThan(cases.count, 20)
        for c in cases {
            let query = c["query"] as? String ?? ""
            let expect = c["expect"] as? String
            let hit = AppMatcher.bestIndex(query: query, names: apps).map { apps[$0.index] }
            XCTAssertEqual(hit, expect, "„\(query)“")
        }
    }

    func testSharedQuickIntentCases() throws {
        let f = try fixture("quick-intent.json")
        let cases = try XCTUnwrap(f["cases"] as? [[String: Any]])
        for c in cases {
            let text = try XCTUnwrap(c["text"] as? String)
            let expected: QuickIntent?
            switch c["kind"] as? String {
            case "app": expected = .app(try XCTUnwrap(c["target"] as? String))
            case "website": expected = .website(try XCTUnwrap(c["target"] as? String))
            default: expected = nil
            }
            XCTAssertEqual(QuickIntent.parse(text), expected, "„\(text)“")
        }
    }

    func testNormalize() {
        XCTAssertEqual(AppMatcher.normalize("Bücher & Straße 2"), "bucherstrasse2")
        XCTAssertEqual(AppMatcher.tokens("Adobe Photoshop 2025"), ["adobe", "photoshop", "2025"])
        XCTAssertEqual(AppMatcher.levenshtein("spotifei", "spotify"), 2)
    }

    func testAliasesFindEnglishSystemApps() {
        let apps = ["Calculator", "System Settings", "Visual Studio Code", "Finder"].map {
            AppCatalog.Entry(url: URL(fileURLWithPath: "/Applications/\($0).app"), name: $0, names: [$0], bundleID: nil)
        }
        XCTAssertEqual(AppCatalog.match("Taschenrechner", in: apps, minScore: 60)?.name, "Calculator")
        XCTAssertEqual(AppCatalog.match("Einstellungen", in: apps, minScore: 60)?.name, "System Settings")
        XCTAssertEqual(AppCatalog.match("VS Code", in: apps, minScore: 60)?.name, "Visual Studio Code")
        XCTAssertEqual(AppCatalog.match("Explorer", in: apps, minScore: 60)?.name, "Finder")
        XCTAssertNil(AppCatalog.match("Fortnite", in: apps, minScore: 60))
    }

    func testLegacyModelMigratesToLightestModel() throws {
        let old = try JSONDecoder().decode(Settings.self, from: Data(#"{"model":"qwen2.5:7b"}"#.utf8))
        XCTAssertEqual(old.model, OllamaClient.defaultModel)
        let chosen = try JSONDecoder().decode(Settings.self, from: Data(#"{"model":"qwen2.5:7b","settingsVersion":2}"#.utf8))
        XCTAssertEqual(chosen.model, "qwen2.5:7b")
        let other = try JSONDecoder().decode(Settings.self, from: Data(#"{"model":"gemma2:9b"}"#.utf8))
        XCTAssertEqual(other.model, "gemma2:9b")
    }
}
