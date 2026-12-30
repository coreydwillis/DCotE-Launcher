import Foundation

/// A problem with a text for the player.
public struct LauncherError: LocalizedError, Sendable {
    public let errorDescription: String?

    public init(_ message: String) {
        errorDescription = message
    }
}

/// Runs a program that comes with the launcher and passes on what it prints.
public enum Tool {
    public struct Result: Sendable {
        public let status: Int32
        /// The last part of the output
        public let tail: String
    }

    /// Cancelling the task stops the program and throws CancellationError.
    public static func run(_ program: URL, _ arguments: [String], output: @escaping @Sendable (String) -> Void) async throws -> Result {
        let running = Running()
        return try await withTaskCancellationHandler {
            try await Task.detached { try running.run(program, arguments, output) }.value
        } onCancel: {
            running.cancel()
        }
    }

    /// The last number in the text that follows `before` and comes ahead of `after`.
    public static func lastNumber(in text: String, before: String = "", after: String = "") -> Double? {
        let pattern = NSRegularExpression.escapedPattern(for: before) + "([0-9]+(?:\\.[0-9]+)?)" + NSRegularExpression.escapedPattern(for: after)
        guard let regex = try? NSRegularExpression(pattern: pattern),
              let match = regex.matches(in: text, range: NSRange(text.startIndex..., in: text)).last,
              let range = Range(match.range(at: 1), in: text) else { return nil }
        return Double(text[range])
    }
}

private final class Running: @unchecked Sendable {
    private let process = Process()
    private let lock = NSLock()
    private var cancelled = false

    func run(_ program: URL, _ arguments: [String], _ output: (String) -> Void) throws -> Tool.Result {
        let pipe = Pipe()
        process.executableURL = program
        process.arguments = arguments
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = pipe
        process.standardError = pipe
        try lock.withLock {
            if cancelled { throw CancellationError() }
            try process.run()
        }
        var tail = ""
        while true {
            let data = pipe.fileHandleForReading.availableData
            if data.isEmpty { break }
            let text = String(decoding: data, as: UTF8.self)
            tail = String((tail + text).suffix(4000))
            output(text)
        }
        process.waitUntilExit()
        if lock.withLock({ cancelled }) { throw CancellationError() }
        return Tool.Result(status: process.terminationStatus, tail: tail)
    }

    func cancel() {
        lock.withLock {
            cancelled = true
            if process.isRunning { process.terminate() }
        }
    }
}
