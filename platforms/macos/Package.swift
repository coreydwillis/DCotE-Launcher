// swift-tools-version:5.9
// Dark Corners of the Earth Launcher for macOS (preview). Build the app with ./build.sh.
import PackageDescription

let package = Package(
    name: "DCoTELauncher",
    platforms: [.macOS(.v13)],
    products: [
        .executable(name: "DCoTELauncher", targets: ["DCoTELauncher"]),
    ],
    targets: [
        // finding the game, its version and its mod packs: no user interface, tested on its own
        .target(name: "LauncherCore", path: "Sources/LauncherCore"),
        .executableTarget(name: "DCoTELauncher", dependencies: ["LauncherCore"], path: "Sources/DCoTELauncher"),
        .testTarget(name: "LauncherCoreTests", dependencies: ["LauncherCore"], path: "Tests/LauncherCoreTests"),
    ]
)
