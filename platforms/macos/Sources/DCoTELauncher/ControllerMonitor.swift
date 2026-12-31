// MIT License - Copyright (c) 2026 Corey Willis
import AppKit
import GameController
import Observation

/// Observes connected game controllers using Apple's built-in GameController framework.
@MainActor
@Observable
final class ControllerMonitor {
    private(set) var connectedName: String?
    private(set) var isPlayStation = false
    var buttonHint: String {
        let tabs = isPlayStation ? "L1/R1" : "LB/RB"
        let sel = isPlayStation ? "Cross" : "A"
        let play = isPlayStation ? "Options" : "Start"
        return "\(tabs) tabs · ↑/↓ move · ←/→ adjust · \(sel) select · \(play) play"
    }
    private weak var model: LauncherModel?
    nonisolated(unsafe) private var connectObserver: NSObjectProtocol?
    nonisolated(unsafe) private var disconnectObserver: NSObjectProtocol?
    private var stickDir = 0 // 0=none, 1=up, 2=down, 3=left, 4=right

    deinit {
        if let connectObserver { NotificationCenter.default.removeObserver(connectObserver) }
        if let disconnectObserver { NotificationCenter.default.removeObserver(disconnectObserver) }
    }

    func detach() {
        if let connectObserver { NotificationCenter.default.removeObserver(connectObserver) }
        if let disconnectObserver { NotificationCenter.default.removeObserver(disconnectObserver) }
        connectObserver = nil
        disconnectObserver = nil
    }

    func attach(model: LauncherModel) {
        self.model = model
        detach()
        connectObserver = NotificationCenter.default.addObserver(
            forName: .GCControllerDidConnect, object: nil, queue: .main
        ) { [weak self] _ in
            Task { @MainActor in
                self?.refresh()
            }
        }
        disconnectObserver = NotificationCenter.default.addObserver(
            forName: .GCControllerDidDisconnect, object: nil, queue: .main
        ) { [weak self] _ in
            Task { @MainActor in
                self?.refresh()
            }
        }
        refresh()
    }

    func refresh() {
        if let first = GCController.controllers().first {
            configure(first)
        } else {
            connectedName = nil
            isPlayStation = false
        }
    }

    private func sendKey(keyCode: UInt16, chars: String, modifiers: NSEvent.ModifierFlags = []) {
        guard NSApp.isActive,
              let win = NSApp.keyWindow,
              let ev = NSEvent.keyEvent(
                  with: .keyDown, location: .zero, modifierFlags: modifiers,
                  timestamp: ProcessInfo.processInfo.systemUptime,
                  windowNumber: win.windowNumber,
                  context: nil, characters: chars, charactersIgnoringModifiers: chars,
                  isARepeat: false, keyCode: keyCode) else { return }
        win.sendEvent(ev)
    }

    private func configure(_ controller: GCController?) {
        guard let controller else {
            connectedName = nil
            isPlayStation = false
            return
        }
        let name = controller.vendorName ?? "Game Controller"
        let low = name.lowercased()
        let cat = controller.productCategory.lowercased()
        connectedName = name
        let isXbox = cat.contains("xbox") || low.contains("xbox") || low.contains("microsoft")
        isPlayStation = !isXbox && (cat.contains("dualshock") || cat.contains("dualsense") ||
            low.contains("dualshock") || low.contains("dualsense") ||
            low.contains("playstation") || low.contains("sony") ||
            low.hasPrefix("wireless controller"))
        guard let gp = controller.extendedGamepad else { return }
        gp.leftShoulder.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                self?.stepPage(delta: -1)
            }
        }
        gp.rightShoulder.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                self?.stepPage(delta: 1)
            }
        }
        gp.buttonMenu.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                if let m = self?.model, m.canPlay { m.play() }
            }
        }
        // D-pad and left stick move focus within the active tab and adjust values; only L1/R1 (LB/RB) switch tabs.
        gp.dpad.up.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in self?.sendKey(keyCode: 48, chars: "\t", modifiers: [.shift]) }
        }
        gp.dpad.down.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in self?.sendKey(keyCode: 48, chars: "\t") }
        }
        gp.dpad.left.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in self?.sendKey(keyCode: 123, chars: String(UnicodeScalar(NSLeftArrowFunctionKey)!)) }
        }
        gp.dpad.right.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in self?.sendKey(keyCode: 124, chars: String(UnicodeScalar(NSRightArrowFunctionKey)!)) }
        }
        gp.leftThumbstick.valueChangedHandler = { [weak self] _, xValue, yValue in
            Task { @MainActor in
                guard let self, NSApp.isActive else { return }
                let ax = abs(xValue), ay = abs(yValue)
                let thresh: Float = 0.55
                let next: Int
                if ay >= ax && ay > thresh {
                    next = yValue > 0 ? 1 : 2
                } else if ax > ay && ax > thresh {
                    next = xValue < 0 ? 3 : 4
                } else {
                    next = 0
                }
                if next != self.stickDir {
                    self.stickDir = next
                    switch next {
                    case 1: self.sendKey(keyCode: 48, chars: "\t", modifiers: [.shift])
                    case 2: self.sendKey(keyCode: 48, chars: "\t")
                    case 3: self.sendKey(keyCode: 123, chars: String(UnicodeScalar(NSLeftArrowFunctionKey)!))
                    case 4: self.sendKey(keyCode: 124, chars: String(UnicodeScalar(NSRightArrowFunctionKey)!))
                    default: break
                    }
                }
            }
        }
        gp.buttonA.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in self?.sendKey(keyCode: 36, chars: "\r") }
        }
        gp.buttonB.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                let handled = NSApp.keyWindow?.firstResponder?.tryToPerform(#selector(NSResponder.cancelOperation(_:)), with: nil) ?? false
                if !handled, let model = self?.model, !model.showingHome {
                    model.showingHome = true
                }
            }
        }
    }

    private func stepPage(delta: Int) {
        guard let model, !model.showingHome, !model.pages.isEmpty else { return }
        let current = model.page ?? model.pages[0]
        let idx = model.pages.firstIndex(of: current) ?? 0
        let next = (idx + delta + model.pages.count) % model.pages.count
        model.page = model.pages[next]
    }
}
