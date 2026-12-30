import LauncherCore
import SwiftUI

/// The text of a row: a title, and a line that explains it.
struct RowText: View {
    let title: String
    let detail: String?

    init(_ title: String, _ detail: String? = nil) {
        self.title = title
        self.detail = detail
    }

    var body: some View {
        Text(t(title))
        if let detail { Text(t(detail)) }
    }
}

/// A setting with a list of values.
struct Choice: View {
    @Environment(LauncherModel.self) private var model
    let setting: Setting
    let title: String
    let detail: String?
    let values: [(value: Int, name: String)]

    init(_ setting: Setting, _ title: String, _ detail: String? = nil, values: [(Int, String)]) {
        self.setting = setting
        self.title = title
        self.detail = detail
        self.values = values.map { (value: $0.0, name: $0.1) }
    }

    /// Off, Low, Medium, High
    static var levels: [(Int, String)] { ["gfx_off", "mac_low", "mac_medium", "mac_high"].enumerated().map { ($0.offset, t($0.element)) } }

    var body: some View {
        let current = model.settings[setting]
        Picker(selection: model.binding(setting)) {
            ForEach(values, id: \.value) { Text($0.name).tag($0.value) }
            // a value from the game's menu or the file that isn't in the list
            if !values.contains(where: { $0.value == current }) { Text(t("opt_custom", current)).tag(current) }
        } label: {
            RowText(title, detail)
        }
    }
}

struct Switch: View {
    @Environment(LauncherModel.self) private var model
    let setting: Setting
    let title: String
    let detail: String?
    let on: Int

    /// on: the value in the settings file that shows as switched on
    init(_ setting: Setting, _ title: String, _ detail: String? = nil, on: Int = 1) {
        self.setting = setting
        self.title = title
        self.detail = detail
        self.on = on
    }

    var body: some View {
        Toggle(isOn: model.toggle(setting, on: on)) { RowText(title, detail) }
    }
}

/// A setting on a slider, with its value next to it.
struct SliderRow: View {
    @Environment(LauncherModel.self) private var model
    let setting: Setting
    let title: String
    let detail: String?
    let step: Int
    let format: (Int) -> String

    init(_ setting: Setting, _ title: String, _ detail: String? = nil, step: Int = 1, format: @escaping (Int) -> String = { "\($0)%" }) {
        self.setting = setting
        self.title = title
        self.detail = detail
        self.step = step
        self.format = format
    }

    private var value: Binding<Double> {
        Binding {
            Double(model.settings[setting])
        } set: { new in
            let rounded = Int((new / Double(step)).rounded()) * step
            if rounded != model.settings[setting] { model.change([setting: rounded]) }
        }
    }

    var body: some View {
        LabeledContent {
            HStack(spacing: 10) {
                Slider(value: value, in: Double(setting.range.lowerBound)...Double(setting.range.upperBound)) { Text(t(title)) }
                    .labelsHidden()
                    .frame(minWidth: 120, idealWidth: 200, maxWidth: 220)
                    .accessibilityValue(format(model.settings[setting]))
                Text(format(model.settings[setting]))
                    .monospacedDigit()
                    .frame(width: 48, alignment: .trailing)
                    .accessibilityHidden(true)
            }
        } label: {
            RowText(title, detail)
        }
    }
}
