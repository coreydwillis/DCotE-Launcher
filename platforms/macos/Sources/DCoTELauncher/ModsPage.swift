import AppKit
import LauncherCore
import SwiftUI
import UniformTypeIdentifiers

/// dcotemod, the command-line tool of DCoTE Mod Studio: it turns packs on and off and writes them into the game's mods
/// folder, as the Windows launcher does.
enum ModTool {
    static let program = Bundle.main.bundleURL.appending(path: "Contents/Resources/dcotemod/dcotemod")

    static var included: Bool { FileManager.default.isExecutableFile(atPath: program.path) }

    /// The lines that dcotemod reports as errors. Empty: everything worked.
    static func run(_ game: URL, _ arguments: [String], line: @escaping @Sendable (String) -> Void = { _ in }) async throws -> [String] {
        let result = try await Tool.run(program, ["mods"] + arguments + ["--game", game.path]) { text in
            if let last = text.split(whereSeparator: \.isNewline).last { line(last.trimmingCharacters(in: .whitespaces)) }
        }
        let lines = result.tail.split(whereSeparator: \.isNewline).map(String.init)
        let errors = lines.filter { $0.hasPrefix("ERROR: ") }.map { String($0.dropFirst(7)) }
        return result.status != 0 && errors.isEmpty ? [lines.suffix(3).joined(separator: "\n")] : errors
    }
}

struct ModsPage: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        Group {
            if model.packs.isEmpty {
                ContentUnavailableView {
                    Label(t("mac_mods_none"), systemImage: Page.mods.symbol)
                } description: {
                    Text(t("mac_mods_none_desc"))
                } actions: {
                    Button(t("mods_import") + "…") { model.importPack() }.disabled(!ModTool.included)
                    Link(t("mods_studio_get"), destination: Product.url("modStudio"))
                }
            } else {
                Form {
                    Section {
                        ForEach(model.packs) { PackRow(pack: $0) }
                    } footer: {
                        Text(t("mac_mods_note"))
                    }
                    Section {
                        LabeledContent {
                            Button(t("mods_import") + "…") { model.importPack() }
                            Button(t("mods_folder")) { model.showMods() }
                        } label: {
                            Text(t("mac_mods_add"))
                            Text(t("mac_mods_add_desc"))
                        }
                        LabeledContent {
                            Link(t("mods_studio_get"), destination: Product.url("modStudio"))
                        } label: {
                            RowText("mods_studio", "mods_studio_desc")
                        }
                    }
                }
                .formStyle(.grouped)
            }
        }
        .disabled(model.changingMods)
        .dropDestination(for: URL.self) { urls, _ in
            guard let zip = urls.first(where: { $0.pathExtension.lowercased() == "zip" }) else { return false }
            model.importPack(zip)
            return true
        }
        .alert(t("mods_import"), isPresented: Bindable(model).askingReplace, presenting: model.replacing) { pack in
            Button(t("mods_replace_yes"), role: .destructive) { model.addPack(pack.zip) }
            Button(t("btn_cancel"), role: .cancel) {}
        } message: { pack in
            Text(t("mods_replace", pack.name))
        }
    }
}

private struct PackRow: View {
    @Environment(LauncherModel.self) private var model
    let pack: ModPack

    var body: some View {
        let index = model.packs.firstIndex { $0.id == pack.id } ?? 0
        DisclosureGroup {
            Text(pack.details()).textSelection(.enabled)
                .frame(maxWidth: .infinity, alignment: .leading)
        } label: {
            LabeledContent {
                HStack(spacing: 6) {
                    Button(t("mods_up"), systemImage: "chevron.up") { model.move(pack, up: true) }
                        .disabled(index == 0)
                    Button(t("mods_down"), systemImage: "chevron.down") { model.move(pack, up: false) }
                        .disabled(index == model.packs.count - 1)
                    Toggle(pack.name, isOn: Binding { pack.enabled } set: { model.turn(pack, on: $0) })
                        .labelsHidden()
                        .toggleStyle(.switch)
                        .controlSize(.small)
                }
                .labelStyle(.iconOnly)
                .buttonStyle(.borderless)
                .disabled(!pack.broken.isEmpty || !ModTool.included)
            } label: {
                Text(pack.name)
                Text(pack.summary())
            }
        }
    }
}

/// What the Mods page does.
extension LauncherModel {
    private func mods(_ commands: [[String]], failed: String = "mac_mods_failed") {
        guard let game = gameFolder, !changingMods else { return }
        changingMods = true
        Task {
            var errors: [String] = []
            do {
                for command in commands where errors.isEmpty { errors = try await ModTool.run(game, command) }
            } catch {
                errors = [error.localizedDescription]
            }
            changingMods = false
            reloadPacks()
            if !errors.isEmpty { report(t(failed), errors.joined(separator: "\n")) }
        }
    }

    func turn(_ pack: ModPack, on: Bool) { mods([[on ? "enable" : "disable", pack.id]]) }

    func move(_ pack: ModPack, up: Bool) { mods([["move", pack.id, up ? "up" : "down"]]) }

    func showMods() {
        guard let game = gameFolder else { return }
        let folder = game.appending(path: "mods/ModPacks")
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        NSWorkspace.shared.open(folder)
    }

    func importPack() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.zip]
        panel.message = t("mac_mods_add_desc")
        if panel.runModal() == .OK, let zip = panel.url { importPack(zip) }
    }

    func importPack(_ zip: URL) {
        Task {
            let id = await Task.detached { ModPackReader.id(inZip: zip) }.value
            if let id, let pack = packs.first(where: { $0.id == id }) {
                replacing = Replacement(zip: zip, name: pack.name)
                askingReplace = true
            } else {
                addPack(zip)
            }
        }
    }

    func addPack(_ zip: URL) { mods([["import", zip.path]]) }
}
