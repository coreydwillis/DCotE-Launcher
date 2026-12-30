import AppKit
import Carbon.HIToolbox
import LauncherCore
import SwiftUI

/// The keys of the Mac as the game sees them: the same table as dik_of in DCoTE Recomp's cocoa32.m.
enum MacKeys {
    private static let codes: [UInt16: Int] = [
        0x35: 0x01, 0x12: 0x02, 0x13: 0x03, 0x14: 0x04, 0x15: 0x05, 0x17: 0x06, 0x16: 0x07, 0x1A: 0x08, 0x1C: 0x09, 0x19: 0x0A,
        0x1D: 0x0B, 0x1B: 0x0C, 0x18: 0x0D, 0x33: 0x0E, 0x30: 0x0F, 0x0C: 0x10, 0x0D: 0x11, 0x0E: 0x12, 0x0F: 0x13, 0x11: 0x14,
        0x10: 0x15, 0x20: 0x16, 0x22: 0x17, 0x1F: 0x18, 0x23: 0x19, 0x21: 0x1A, 0x1E: 0x1B, 0x24: 0x1C, 0x3B: 0x1D, 0x00: 0x1E,
        0x01: 0x1F, 0x02: 0x20, 0x03: 0x21, 0x05: 0x22, 0x04: 0x23, 0x26: 0x24, 0x28: 0x25, 0x25: 0x26, 0x29: 0x27, 0x27: 0x28,
        0x32: 0x29, 0x38: 0x2A, 0x2A: 0x2B, 0x06: 0x2C, 0x07: 0x2D, 0x08: 0x2E, 0x09: 0x2F, 0x0B: 0x30, 0x2D: 0x31, 0x2E: 0x32,
        0x2B: 0x33, 0x2F: 0x34, 0x2C: 0x35, 0x3C: 0x36, 0x43: 0x37, 0x3A: 0x38, 0x31: 0x39, 0x39: 0x3A, 0x7A: 0x3B, 0x78: 0x3C,
        0x63: 0x3D, 0x76: 0x3E, 0x60: 0x3F, 0x61: 0x40, 0x62: 0x41, 0x64: 0x42, 0x65: 0x43, 0x6D: 0x44, 0x67: 0x57, 0x6F: 0x58,
        0x3E: 0x9D, 0x3D: 0xB8, 0x73: 0xC7, 0x7E: 0xC8, 0x74: 0xC9, 0x7B: 0xCB, 0x7C: 0xCD, 0x77: 0xCF, 0x7D: 0xD0, 0x79: 0xD1,
        0x75: 0xD3, 0x52: 0x52, 0x53: 0x4F, 0x54: 0x50, 0x55: 0x51, 0x56: 0x4B, 0x57: 0x4C, 0x58: 0x4D, 0x59: 0x47, 0x5B: 0x48,
        0x5C: 0x49, 0x4C: 0x9C, 0x45: 0x4E, 0x4E: 0x4A,
    ]
    private static let keys = Dictionary(codes.map { ($1, $0) }, uniquingKeysWith: { a, _ in a })
    /// The keypad and the keys without a character have a name of their own.
    private static let typing: Set<Int> = Set(0x02...0x0D).union(0x10...0x1B).union(0x1E...0x29).union(0x2B...0x35)

    static func key(_ event: NSEvent) -> GameKey? {
        codes[event.keyCode].map { GameKey(keyboard: true, code: $0) }
    }

    /// The character of a key in the keyboard layout in use
    static func typed(_ code: Int) -> String? {
        guard typing.contains(code), let key = keys[code],
              let source = TISCopyCurrentASCIICapableKeyboardLayoutInputSource()?.takeRetainedValue(),
              let property = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else { return nil }
        let data = Unmanaged<CFData>.fromOpaque(property).takeUnretainedValue() as Data
        var dead: UInt32 = 0, length = 0
        var characters = [UniChar](repeating: 0, count: 4)
        let status = data.withUnsafeBytes { raw in
            UCKeyTranslate(raw.bindMemory(to: UCKeyboardLayout.self).baseAddress, key, UInt16(kUCKeyActionDisplay), 0,
                           UInt32(LMGetKbdType()), OptionBits(kUCKeyTranslateNoDeadKeysBit), &dead, characters.count, &length, &characters)
        }
        let text = String(utf16CodeUnits: characters, count: length).trimmingCharacters(in: .whitespacesAndNewlines)
        return status == noErr && !text.isEmpty ? text.uppercased() : nil
    }
}

extension GameKey {
    var title: String { name(typed: MacKeys.typed) }
}

/// Waits for a key, a mouse button or the wheel. Esc cancels, and holding Delete clears the binding.
struct KeyCapture: View {
    let action: GameAction
    let done: (GameKey?) -> Void
    @State private var monitor: Any?
    @State private var clearing: Task<Void, Never>?

    var body: some View {
        VStack(spacing: 10) {
            Text(action.name).font(.headline)
            Text(t("keys_press"))
            Text(t("mac_keys_esc")).foregroundStyle(.secondary).multilineTextAlignment(.center)
            Button(t("btn_cancel")) { finish(nil) }.padding(.top, 6)
        }
        .padding(24)
        .frame(width: 340)
        .onAppear {
            monitor = NSEvent.addLocalMonitorForEvents(
                matching: [.keyDown, .keyUp, .flagsChanged, .leftMouseDown, .rightMouseDown, .otherMouseDown, .scrollWheel], handler: handle)
        }
        .onDisappear(perform: stop)
    }

    private func handle(_ event: NSEvent) -> NSEvent? {
        switch event.type {
        case .keyDown, .keyUp:
            guard let key = MacKeys.key(event) else { return nil }
            if key.code == 0x01 {
                if event.type == .keyDown { finish(nil) }
            } else if key.code == 0x0E {
                // a press is the key, holding it clears
                if event.type == .keyUp, clearing != nil {
                    finish(key)
                } else if event.type == .keyDown, clearing == nil {
                    clearing = Task {
                        try? await Task.sleep(for: .seconds(1))
                        if !Task.isCancelled { finish(GameKey.none) }
                    }
                }
            } else if event.type == .keyDown {
                finish(key)
            }
            return nil
        case .flagsChanged:
            if let key = MacKeys.key(event), !event.modifierFlags.intersection([.shift, .control, .option]).isEmpty { finish(key) }
            return nil
        case .leftMouseDown:
            // the Cancel button still works
            if let view = event.window?.contentView?.hitTest(event.locationInWindow), view.accessibilityRole() == .button { return event }
            if event.window?.isSheet == true, event.locationInWindow.y < 70 { return event }
            finish(.mouseLeft)
        case .rightMouseDown: finish(.mouseRight)
        case .otherMouseDown:
            if event.buttonNumber == 2 { finish(.mouseMiddle) }
            if event.buttonNumber == 3 { finish(GameKey(keyboard: false, code: 9)) }
        case .scrollWheel:
            // not the rest of a scroll that began on the page behind
            if event.momentumPhase.isEmpty, abs(event.scrollingDeltaY) > 1 { finish(event.scrollingDeltaY > 0 ? .wheelUp : .wheelDown) }
        default: return event
        }
        return nil
    }

    private func finish(_ key: GameKey?) {
        guard monitor != nil else { return }
        stop()
        done(key)
    }

    private func stop() {
        clearing?.cancel()
        if let monitor { NSEvent.removeMonitor(monitor) }
        monitor = nil
    }
}
