// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "LimitTesting",
    platforms: [
        .macOS(.v14)
    ],
    targets: [
        .executableTarget(
            name: "LimitTesting",
            path: "Sources/LimitTesting"
        )
    ]
)
