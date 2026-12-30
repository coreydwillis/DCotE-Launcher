// MIT License - Copyright (c) 2026 Corey Willis
import AppKit
import GameController
import Observation

/// Observes connected game controllers using Apple's built-in GameController framework.
@MainActor
@Observable
final class ControllerMonitor {
    private(set) var connectedName: String?
    private weak var model: LauncherModel?
    private var connectObserver: NSObjectProtocol?
    private var disconnectObserver: NSObjectProtocol?
    private var stickDir = 0

    func attach(model: LauncherModel) {
        self.model = model
        connectObserver = NotificationCenter.default.addObserver(
            forName: .GCControllerDidConnect, object: nil, queue: .main
        ) { [weak self] note in
            let controller = note.object as? GCController
            Task { @MainActor in
                self?.configure(controller)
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
        }
    }

    private func configure(_ controller: GCController?) {
        guard let controller else {
            connectedName = nil
            return
        }
        connectedName = controller.vendorName ?? "Game Controller"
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
        gp.dpad.up.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                self?.stepPage(delta: -1)
            }
        }
        gp.dpad.down.pressedChangedHandler = { [weak self] _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                self?.stepPage(delta: 1)
            }
        }
        gp.leftThumbstick.yAxis.valueChangedHandler = { [weak self] _, value in
            Task { @MainActor in
                guard let self, NSApp.isActive else { return }
                let next = value > 0.45 ? -1 : (value < -0.45 ? 1 : 0)
                if next != self.stickDir, next != 0 {
                    self.stepPage(delta: next)
                }
                self.stickDir = next
            }
        }
        gp.buttonA.pressedChangedHandler = { _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive,
                      let win = NSApp.keyWindow,
                      let ev = NSEvent.keyEvent(
                          with: .keyDown, location: .zero, modifierFlags: [],
                          timestamp: ProcessInfo.processInfo.systemUptime,
                          windowNumber: win.windowNumber,
                          context: nil, characters: "\r", charactersIgnoringModifiers: "\r",
                          isARepeat: false, keyCode: 36) else { return }
                win.sendEvent(ev)
            }
        }
        gp.buttonB.pressedChangedHandler = { _, _, pressed in
            guard pressed else { return }
            Task { @MainActor in
                guard NSApp.isActive else { return }
                NSApp.keyWindow?.firstResponder?.tryToPerform(#selector(NSResponder.cancelOperation(_:)), with: nil)
            }
        }
    }

    private func stepPage(delta: Int) {
        guard let model, !model.pages.isEmpty else { return }
        let current = model.page ?? model.pages[0]
        let idx = model.pages.firstIndex(of: current) ?? 0
        let next = (idx + delta + model.pages.count) % model.pages.count
        model.page = model.pages[next]
    }
}
