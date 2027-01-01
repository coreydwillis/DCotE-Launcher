import LauncherCore
import SwiftUI

enum PadLayoutStyle: Hashable { case xbox, playStation, nintendo }

/// Clean-room contoured vector controller button mapping preview for Xbox, PlayStation, and Nintendo layouts.
struct ControllerDiagramView: View {
    @Binding var style: PadLayoutStyle
    private var playStation: Bool { style == .playStation }
    private var nintendo: Bool { style == .nintendo }
    @Environment(\.colorScheme) private var scheme
    @Environment(LauncherModel.self) private var model

    var body: some View {
        // read here, so that the drawing follows the settings
        let bound = Setting.binds.map { model.settings[$0] }
        let touchpad = PadAction.touchpadHint(mode: model.settings[.controllerTouchpad], left: model.settings[.controllerTouchpadLeft], right: model.settings[.controllerTouchpadRight])
        let dpadIsDefault = Array(bound[8...]) == Array(PadAction.defaults[8...])
        VStack(spacing: 10) {
            HStack {
                Text(t("pad_layout"))
                    .font(.headline)
                Spacer()
                Picker("", selection: $style) {
                    Text("Xbox").tag(PadLayoutStyle.xbox)
                    Text("PlayStation").tag(PadLayoutStyle.playStation)
                    Text("Nintendo").tag(PadLayoutStyle.nintendo)
                }
                .pickerStyle(.segmented)
                .labelsHidden()
                .frame(width: 190)
            }

            Canvas { ctx, size in
                let dark = scheme == .dark
                let w = size.width
                let h = size.height
                let cx = w * 0.5
                let cy = h * 0.45
                let s = max(0.55, min(w / 620.0, h / 215.0))

                func p(_ x: CGFloat, _ y: CGFloat) -> CGPoint {
                    CGPoint(x: cx + x * s, y: cy + y * s)
                }

                let bodyTop = dark ? Color(red: 0.24, green: 0.24, blue: 0.29) : Color(red: 0.96, green: 0.97, blue: 0.98)
                let bodyBot = dark ? Color(red: 0.14, green: 0.14, blue: 0.17) : Color(red: 0.85, green: 0.87, blue: 0.91)
                let bodyStroke = dark ? Color(red: 0.42, green: 0.42, blue: 0.49) : Color(red: 0.61, green: 0.64, blue: 0.70)
                let wellFill = dark ? Color(red: 0.09, green: 0.09, blue: 0.12) : Color(red: 0.79, green: 0.81, blue: 0.86)
                let capTop = dark ? Color(red: 0.33, green: 0.33, blue: 0.38) : Color(red: 0.98, green: 0.98, blue: 0.99)
                let capBot = dark ? Color(red: 0.20, green: 0.20, blue: 0.24) : Color(red: 0.87, green: 0.89, blue: 0.93)
                let capStroke = dark ? Color(red: 0.52, green: 0.52, blue: 0.60) : Color(red: 0.56, green: 0.58, blue: 0.64)
                let lineCol = dark ? Color(red: 0.45, green: 0.45, blue: 0.53) : Color(red: 0.59, green: 0.61, blue: 0.67)
                let textPrimary = dark ? Color.white : Color.primary
                let textSecondary = dark ? Color.white.opacity(0.68) : Color.secondary

                func shoulder(_ x0: CGFloat, _ x1: CGFloat, _ y0: CGFloat, _ y1: CGFloat) -> Path {
                    var path = Path()
                    path.move(to: p(x0, y1))
                    path.addCurve(to: p(x1, y1), control1: p(x0 + 2, y0), control2: p(x1 - 2, y0))
                    path.closeSubpath()
                    return path
                }

                // Triggers and bumpers
                for trig in [shoulder(-78, -44, -66, -54), shoulder(44, 78, -66, -54)] {
                    ctx.fill(trig, with: .color(wellFill))
                    ctx.stroke(trig, with: .color(bodyStroke), lineWidth: 1.2 * s)
                }
                let bumpColor = dark ? Color(red: 0.20, green: 0.20, blue: 0.24) : Color(red: 0.83, green: 0.85, blue: 0.89)
                for bump in [shoulder(-86, -38, -58, -44), shoulder(38, 86, -58, -44)] {
                    ctx.fill(bump, with: .color(bumpColor))
                    ctx.stroke(bump, with: .color(bodyStroke), lineWidth: 1.2 * s)
                }

                // Contoured Bezier body
                var body = Path()
                if playStation {
                    body.move(to: p(-44, -54))
                    body.addCurve(to: p(44, -54), control1: p(-18, -54), control2: p(18, -54))
                    body.addCurve(to: p(102, -18), control1: p(72, -52), control2: p(96, -44))
                    body.addCurve(to: p(108, 74), control1: p(116, 20), control2: p(124, 56))
                    body.addCurve(to: p(66, 52), control1: p(96, 82), control2: p(78, 76))
                    body.addCurve(to: p(28, 32), control1: p(58, 36), control2: p(44, 32))
                    body.addCurve(to: p(-28, 32), control1: p(10, 32), control2: p(-10, 32))
                    body.addCurve(to: p(-66, 52), control1: p(-44, 32), control2: p(-58, 36))
                    body.addCurve(to: p(-108, 74), control1: p(-78, 76), control2: p(-96, 82))
                    body.addCurve(to: p(-102, -18), control1: p(-124, 56), control2: p(-116, 20))
                    body.addCurve(to: p(-44, -54), control1: p(-96, -44), control2: p(-72, -52))
                } else {
                    body.move(to: p(-42, -54))
                    body.addCurve(to: p(42, -54), control1: p(-16, -58), control2: p(16, -58))
                    body.addCurve(to: p(98, -20), control1: p(68, -52), control2: p(90, -44))
                    body.addCurve(to: p(108, 72), control1: p(112, 16), control2: p(122, 54))
                    body.addCurve(to: p(68, 62), control1: p(98, 82), control2: p(80, 78))
                    body.addCurve(to: p(38, 41), control1: p(59, 50), control2: p(50, 43))
                    body.addCurve(to: p(-38, 41), control1: p(16, 39), control2: p(-16, 39))
                    body.addCurve(to: p(-68, 62), control1: p(-50, 43), control2: p(-59, 50))
                    body.addCurve(to: p(-108, 72), control1: p(-80, 78), control2: p(-98, 82))
                    body.addCurve(to: p(-98, -20), control1: p(-122, 54), control2: p(-112, 16))
                    body.addCurve(to: p(-42, -54), control1: p(-90, -44), control2: p(-68, -52))
                }
                body.closeSubpath()

                let shadowTransform = CGAffineTransform(translationX: 0, y: 3.5 * s)
                let shadowPath = body.applying(shadowTransform)
                ctx.fill(shadowPath, with: .color(Color.black.opacity(dark ? 0.35 : 0.14)))

                let grad = Gradient(colors: [bodyTop, bodyBot])
                ctx.fill(body, with: .linearGradient(grad, startPoint: p(0, -56), endPoint: p(0, 78)))

                if playStation {
                    var trim = Path()
                    trim.move(to: p(-44, -10))
                    trim.addCurve(to: p(44, -10), control1: p(-24, -6), control2: p(24, -6))
                    trim.addCurve(to: p(64, 38), control1: p(62, -4), control2: p(72, 20))
                    trim.addCurve(to: p(0, 32), control1: p(48, 32), control2: p(24, 32))
                    trim.addCurve(to: p(-64, 38), control1: p(-24, 32), control2: p(-48, 32))
                    trim.addCurve(to: p(-44, -10), control1: p(-72, 20), control2: p(-62, -4))
                    trim.closeSubpath()
                    ctx.fill(trim, with: .color(dark ? Color.black.opacity(0.42) : Color(red: 0.18, green: 0.19, blue: 0.23).opacity(0.82)))
                }
                ctx.stroke(body, with: .color(bodyStroke), lineWidth: 1.6 * s)

                let ltPt = p(-60, -60)
                let lbPt = p(-62, -50)
                let rtPt = p(60, -60)
                let rbPt = p(62, -50)
                let viewPt = playStation ? p(-43, -34) : p(-18, -18)
                let menuPt = playStation ? p(43, -34) : p(18, -18)
                let lsPt = playStation ? p(-36, 12) : p(-54, -14)
                let dpadPt = playStation ? p(-66, -16) : p(-30, 18)
                let facePt = playStation ? p(66, -16) : p(54, -14)
                let rsPt = playStation ? p(36, 12) : p(30, 18)

                if playStation {
                    var tp = Path()
                    tp.addLines([p(-34, -52), p(34, -52), p(29, -18), p(-29, -18)])
                    tp.closeSubpath()
                    ctx.fill(tp, with: .color(wellFill))
                    ctx.stroke(tp, with: .color(.accentColor), lineWidth: 1.5 * s)

                    // Angled Create / Options pills
                    for (pt, deg) in [(viewPt, -14.0), (menuPt, 14.0)] {
                        var pillCtx = ctx
                        pillCtx.translateBy(x: pt.x, y: pt.y)
                        pillCtx.rotate(by: .degrees(deg))
                        let r = Path(roundedRect: CGRect(x: -2.5 * s, y: -5 * s, width: 5 * s, height: 10 * s), cornerRadius: 2.5 * s)
                        pillCtx.fill(r, with: .color(capTop))
                        pillCtx.stroke(r, with: .color(capStroke), lineWidth: 1.0 * s)
                    }
                    // PS home button
                    let psb = p(0, 12)
                    let psr = 6 * s
                    let psCircle = Path(ellipseIn: CGRect(x: psb.x - psr, y: psb.y - psr, width: psr * 2, height: psr * 2))
                    ctx.fill(psCircle, with: .color(capTop))
                    ctx.stroke(psCircle, with: .color(capStroke), lineWidth: 1.0 * s)
                    // Speaker dots
                    for row in 0..<2 {
                        for col in -2...2 {
                            let dp = p(CGFloat(col) * 3.8, -6 + CGFloat(row) * 3.5)
                            ctx.fill(Path(ellipseIn: CGRect(x: dp.x - 0.9 * s, y: dp.y - 0.9 * s, width: 1.8 * s, height: 1.8 * s)), with: .color(bodyStroke))
                        }
                    }
                } else {
                    let gPt = p(0, -38)
                    let gr = 10 * s
                    let guide = Path(ellipseIn: CGRect(x: gPt.x - gr, y: gPt.y - gr, width: gr * 2, height: gr * 2))
                    ctx.fill(guide, with: .color(dark ? Color(red: 0.16, green: 0.16, blue: 0.19) : Color.white))
                    ctx.stroke(guide, with: .color(.accentColor), lineWidth: 1.8 * s)
                    for pt in [viewPt, menuPt] {
                        let sr = 5.2 * s
                        let c = Path(ellipseIn: CGRect(x: pt.x - sr, y: pt.y - sr, width: sr * 2, height: sr * 2))
                        ctx.fill(c, with: .color(capTop))
                        ctx.stroke(c, with: .color(capStroke), lineWidth: 1.0 * s)
                    }
                    let sh = p(0, -6)
                    let share = Path(roundedRect: CGRect(x: sh.x - 4.5 * s, y: sh.y - 2.2 * s, width: 9 * s, height: 4.4 * s), cornerRadius: 2.2 * s)
                    ctx.fill(share, with: .color(capTop))
                    ctx.stroke(share, with: .color(capStroke), lineWidth: 1.0 * s)
                }

                // Sculpted thumbsticks
                let stickGrad = Gradient(colors: [capTop, capBot])
                for pt in [lsPt, rsPt] {
                    let ro = 16.5 * s, ri = 11.2 * s, rr = 7.4 * s
                    let outer = Path(ellipseIn: CGRect(x: pt.x - ro, y: pt.y - ro, width: ro * 2, height: ro * 2))
                    let cap = Path(ellipseIn: CGRect(x: pt.x - ri, y: pt.y - ri, width: ri * 2, height: ri * 2))
                    let rim = Path(ellipseIn: CGRect(x: pt.x - rr, y: pt.y - rr, width: rr * 2, height: rr * 2))
                    ctx.fill(outer, with: .color(wellFill))
                    ctx.stroke(outer, with: .color(capStroke.opacity(0.35)), lineWidth: 1.0 * s)
                    ctx.fill(cap, with: .linearGradient(stickGrad, startPoint: CGPoint(x: pt.x, y: pt.y - ri), endPoint: CGPoint(x: pt.x, y: pt.y + ri)))
                    ctx.stroke(cap, with: .color(capStroke), lineWidth: 1.2 * s)
                    ctx.stroke(rim, with: .color(capStroke.opacity(0.45)), lineWidth: 1.0 * s)
                }

                // D-pad
                if playStation {
                    let parts: [[CGPoint]] = [
                        [CGPoint(x: dpadPt.x - 4.5 * s, y: dpadPt.y - 14 * s), CGPoint(x: dpadPt.x + 4.5 * s, y: dpadPt.y - 14 * s), CGPoint(x: dpadPt.x + 4.5 * s, y: dpadPt.y - 6.5 * s), CGPoint(x: dpadPt.x, y: dpadPt.y - 2.5 * s), CGPoint(x: dpadPt.x - 4.5 * s, y: dpadPt.y - 6.5 * s)],
                        [CGPoint(x: dpadPt.x - 4.5 * s, y: dpadPt.y + 14 * s), CGPoint(x: dpadPt.x + 4.5 * s, y: dpadPt.y + 14 * s), CGPoint(x: dpadPt.x + 4.5 * s, y: dpadPt.y + 6.5 * s), CGPoint(x: dpadPt.x, y: dpadPt.y + 2.5 * s), CGPoint(x: dpadPt.x - 4.5 * s, y: dpadPt.y + 6.5 * s)],
                        [CGPoint(x: dpadPt.x - 14 * s, y: dpadPt.y - 4.5 * s), CGPoint(x: dpadPt.x - 14 * s, y: dpadPt.y + 4.5 * s), CGPoint(x: dpadPt.x - 6.5 * s, y: dpadPt.y + 4.5 * s), CGPoint(x: dpadPt.x - 2.5 * s, y: dpadPt.y), CGPoint(x: dpadPt.x - 6.5 * s, y: dpadPt.y - 4.5 * s)],
                        [CGPoint(x: dpadPt.x + 14 * s, y: dpadPt.y - 4.5 * s), CGPoint(x: dpadPt.x + 14 * s, y: dpadPt.y + 4.5 * s), CGPoint(x: dpadPt.x + 6.5 * s, y: dpadPt.y + 4.5 * s), CGPoint(x: dpadPt.x + 2.5 * s, y: dpadPt.y), CGPoint(x: dpadPt.x + 6.5 * s, y: dpadPt.y - 4.5 * s)],
                    ]
                    for pts in parts {
                        var dp = Path()
                        dp.addLines(pts)
                        dp.closeSubpath()
                        ctx.fill(dp, with: .color(capTop))
                        ctx.stroke(dp, with: .color(capStroke), lineWidth: 1.0 * s)
                    }
                } else {
                    let dr = 15.5 * s
                    let dish = Path(ellipseIn: CGRect(x: dpadPt.x - dr, y: dpadPt.y - dr, width: dr * 2, height: dr * 2))
                    ctx.fill(dish, with: .color(wellFill))
                    ctx.stroke(dish, with: .color(capStroke.opacity(0.45)), lineWidth: 1.0 * s)
                    let a = 4.6 * s, b = 12.2 * s
                    var dpad = Path()
                    dpad.addLines([
                        CGPoint(x: dpadPt.x - a, y: dpadPt.y - b), CGPoint(x: dpadPt.x + a, y: dpadPt.y - b),
                        CGPoint(x: dpadPt.x + a, y: dpadPt.y - a), CGPoint(x: dpadPt.x + b, y: dpadPt.y - a),
                        CGPoint(x: dpadPt.x + b, y: dpadPt.y + a), CGPoint(x: dpadPt.x + a, y: dpadPt.y + a),
                        CGPoint(x: dpadPt.x + a, y: dpadPt.y + b), CGPoint(x: dpadPt.x - a, y: dpadPt.y + b),
                        CGPoint(x: dpadPt.x - a, y: dpadPt.y + a), CGPoint(x: dpadPt.x - b, y: dpadPt.y + a),
                        CGPoint(x: dpadPt.x - b, y: dpadPt.y - a), CGPoint(x: dpadPt.x - a, y: dpadPt.y - a),
                    ])
                    dpad.closeSubpath()
                    ctx.fill(dpad, with: .color(capTop))
                    ctx.stroke(dpad, with: .color(capStroke), lineWidth: 1.0 * s)
                }

                // Tinted face buttons
                let fd = 13.5 * s
                let faces: [(CGFloat, CGFloat, String, Color)] = playStation ? [
                    (facePt.x, facePt.y - fd, "△", Color(red: 0.25, green: 0.84, blue: 0.70)),
                    (facePt.x - fd, facePt.y, "□", Color(red: 0.89, green: 0.50, blue: 0.82)),
                    (facePt.x + fd, facePt.y, "○", Color(red: 0.93, green: 0.42, blue: 0.46)),
                    (facePt.x, facePt.y + fd, "×", Color(red: 0.45, green: 0.66, blue: 0.96)),
                ] : nintendo ? [
                    (facePt.x, facePt.y - fd, "X", Color(red: 0.71, green: 0.75, blue: 0.80)),
                    (facePt.x - fd, facePt.y, "Y", Color(red: 0.71, green: 0.75, blue: 0.80)),
                    (facePt.x + fd, facePt.y, "A", Color(red: 0.92, green: 0.37, blue: 0.41)),
                    (facePt.x, facePt.y + fd, "B", Color(red: 0.94, green: 0.78, blue: 0.28)),
                ] : [
                    (facePt.x, facePt.y - fd, "Y", Color(red: 0.94, green: 0.78, blue: 0.28)),
                    (facePt.x - fd, facePt.y, "X", Color(red: 0.35, green: 0.65, blue: 0.96)),
                    (facePt.x + fd, facePt.y, "B", Color(red: 0.92, green: 0.37, blue: 0.41)),
                    (facePt.x, facePt.y + fd, "A", Color(red: 0.36, green: 0.80, blue: 0.46)),
                ]
                for (fx, fy, glyph, ring) in faces {
                    let r = 7.2 * s
                    let fc = Path(ellipseIn: CGRect(x: fx - r, y: fy - r, width: r * 2, height: r * 2))
                    ctx.fill(fc, with: .color(wellFill))
                    ctx.stroke(fc, with: .color(ring.opacity(0.8)), lineWidth: 1.3 * s)
                    ctx.draw(Text(glyph).font(.system(size: max(7.5, 8.8 * s), weight: .bold)).foregroundStyle(ring), at: CGPoint(x: fx, y: fy))
                }

                // Callouts
                func callout(_ anchor: CGPoint, edgeX: CGFloat, y: CGFloat, left: Bool, title: String, sub: String) {
                    let elbowX = left ? anchor.x - 10 * s : anchor.x + 10 * s
                    let endX = left ? edgeX + 6 * s : edgeX - 6 * s
                    var line = Path()
                    line.move(to: anchor)
                    line.addLine(to: CGPoint(x: elbowX, y: y))
                    line.addLine(to: CGPoint(x: endX, y: y))
                    ctx.stroke(line, with: .color(lineCol), lineWidth: 1.0)
                    let dot = Path(ellipseIn: CGRect(x: anchor.x - 2.5 * s, y: anchor.y - 2.5 * s, width: 5 * s, height: 5 * s))
                    ctx.fill(dot, with: .color(.accentColor))
                    let anchorPt: UnitPoint = left ? .trailing : .leading
                    ctx.draw(Text(title).font(.system(size: max(8.5, 9.5 * s), weight: .semibold)).foregroundStyle(textPrimary),
                             at: CGPoint(x: edgeX, y: y - 5 * s), anchor: anchorPt)
                    ctx.draw(Text(sub).font(.system(size: max(7.5, 8.5 * s))).foregroundStyle(textSecondary),
                             at: CGPoint(x: edgeX, y: y + 6 * s), anchor: anchorPt)
                }

                let leftEdge = cx - 138 * s
                let rightEdge = cx + 138 * s
                callout(ltPt, edgeX: leftEdge, y: cy - 64 * s, left: true, title: playStation ? "L2" : (nintendo ? "ZL" : "LT"), sub: t("act_aim"))
                callout(lbPt, edgeX: leftEdge, y: cy - 32 * s, left: true, title: playStation ? "L1" : (nintendo ? "L" : "LB"), sub: PadAction.name(bound[4]))
                callout(viewPt, edgeX: leftEdge, y: cy + 2 * s, left: true, title: playStation ? "Share" : (nintendo ? "-" : "View"), sub: PadAction.name(bound[7]))
                callout(lsPt, edgeX: leftEdge, y: cy + 36 * s, left: true, title: t("pad_lstick"), sub: t("pad_move"))
                callout(dpadPt, edgeX: leftEdge, y: cy + 70 * s, left: true, title: "D-Pad", sub: dpadIsDefault ? "\(t("act_leanl")) / \(t("act_leanr"))" : t("pad_bind_custom"))

                callout(rtPt, edgeX: rightEdge, y: cy - 64 * s, left: false, title: playStation ? "R2" : (nintendo ? "ZR" : "RT"), sub: t("act_fire"))
                callout(rbPt, edgeX: rightEdge, y: cy - 32 * s, left: false, title: playStation ? "R1" : (nintendo ? "R" : "RB"), sub: PadAction.name(bound[5]))
                callout(menuPt, edgeX: rightEdge, y: cy + 2 * s, left: false, title: playStation ? "Options" : (nintendo ? "+" : "Menu"), sub: t("pad_menu"))
                callout(facePt, edgeX: rightEdge, y: cy + 36 * s, left: false, title: playStation ? "△ □ × ○" : (nintendo ? "X Y B A" : "Y X A B"), sub: "\(PadAction.name(bound[3])) · \(PadAction.name(bound[2])) · \(PadAction.name(bound[0])) · \(PadAction.name(bound[1]))")
                callout(rsPt, edgeX: rightEdge, y: cy + 70 * s, left: false, title: t("pad_rstick"), sub: "\(t("pad_lookaround")) · R3: \(PadAction.name(bound[6]))")
            }
            .frame(height: 220)

            if !dpadIsDefault {
                Text("D-Pad: " + zip(["↑", "↓", "←", "→"], bound[8...]).map { "\($0) \(PadAction.name($1))" }.joined(separator: ", "))
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            if playStation {
                Text(touchpad)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            Text(t("pad_layout_hint") + " " + t("pad_menus"))
                .font(.caption)
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)
        }
        .padding(.vertical, 6)
    }
}
