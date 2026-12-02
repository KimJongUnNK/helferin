// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Helferlein",
    platforms: [.macOS(.v13)],
    targets: [
        .executableTarget(name: "Helferlein", path: "Sources/Helferlein"),
        // Programm-Suche + Schnellweg, gegen dieselben Testfälle wie die Windows-Version (Tests/Fixtures)
        .testTarget(name: "HelferleinTests", dependencies: ["Helferlein"], path: "Tests/HelferleinTests"),
    ]
)
