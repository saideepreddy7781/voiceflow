// swift-tools-version: 6.2
import PackageDescription

let package = Package(
    name: "Dictora",
    platforms: [.macOS(.v14)],
    products: [
        .executable(name: "Dictora", targets: ["Dictora"]),
    ],
    targets: [
        // Everything that can be tested without a UI: secrets, preferences, provider clients.
        .target(name: "DictoraCore"),
        // The menu-bar app. Bundled into Dictora.app by scripts/build-app.sh.
        .executableTarget(name: "Dictora", dependencies: ["DictoraCore"]),
        .testTarget(name: "DictoraCoreTests", dependencies: ["DictoraCore"]),
    ]
)
