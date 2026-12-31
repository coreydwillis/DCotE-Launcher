import LauncherCore
import SwiftUI

/// Clean-room vector controller button mapping preview for Xbox and PlayStation layouts.
struct ControllerDiagramView: View {
    @Binding var playStation: Bool
    @Environment(\.colorScheme) private var scheme

    var body: some View {
        VStack(spacing: 10) {
            HStack {
                Text(t("pad_layout"))
                    .font(.headline)
                Spacer()
                Picker("", selection: $playStation) {
                    Text("Xbox").tag(false)
                    Text("PlayStation").tag(true)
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
                let cy = h * 0.48
                let scale = max(0.55, min(w / 620.0, h / 215.0))

                let bw = 228.0 * scale
                let bh = 128.0 * scale
                let bx = cx - bw * 0.5
                let by = cy - bh * 0.5

                let bodyFill = dark ? Color(red: 0.18, green: 0.18, blue: 0.21) : Color(red: 0.92, green: 0.93, blue: 0.96)
                let bodyStroke = dark ? Color(red: 0.37, green: 0.37, blue: 0.43) : Color(red: 0.67, green: 0.68, blue: 0.73)
                let wellFill = dark ? Color(red: 0.12, green: 0.12, blue: 0.14) : Color(red: 0.84, green: 0.85, blue: 0.89)
                let capFill = dark ? Color(red: 0.28, green: 0.28, blue: 0.33) : Color(red: 0.97, green: 0.98, blue: 0.99)
                let capStroke = dark ? Color(red: 0.49, green: 0.49, blue: 0.56) : Color(red: 0.58, green: 0.60, blue: 0.64)
                let lineCol = dark ? Color(red: 0.45, green: 0.45, blue: 0.53) : Color(red: 0.61, green: 0.63, blue: 0.68)
                let textPrimary = dark ? Color.white : Color.primary
                let textSecondary = dark ? Color.white.opacity(0.68) : Color.secondary

                // Triggers and bumpers
                for rect in [
                    CGRect(x: bx + 28 * scale, y: by - 14 * scale, width: 48 * scale, height: 16 * scale),
                    CGRect(x: bx + bw - 76 * scale, y: by - 14 * scale, width: 48 * scale, height: 16 * scale),
                    CGRect(x: bx + 22 * scale, y: by - 4 * scale, width: 58 * scale, height: 12 * scale),
                    CGRect(x: bx + bw - 80 * scale, y: by - 4 * scale, width: 58 * scale, height: 12 * scale),
                ] {
                    let p = Path(roundedRect: rect, cornerRadius: 4 * scale)
                    ctx.fill(p, with: .color(wellFill))
                    ctx.stroke(p, with: .color(bodyStroke), lineWidth: 1.2 * scale)
                }

                // Grips + shell
                let leftGrip = Path(ellipseIn: CGRect(x: bx - 16 * scale, y: by + 26 * scale, width: 74 * scale, height: 108 * scale))
                let rightGrip = Path(ellipseIn: CGRect(x: bx + bw - 58 * scale, y: by + 26 * scale, width: 74 * scale, height: 108 * scale))
                let shell = Path(roundedRect: CGRect(x: bx + 10 * scale, y: by + 4 * scale, width: bw - 20 * scale, height: 88 * scale), cornerRadius: 26 * scale)
                ctx.fill(leftGrip, with: .color(bodyFill))
                ctx.stroke(leftGrip, with: .color(bodyStroke), lineWidth: 1.5 * scale)
                ctx.fill(rightGrip, with: .color(bodyFill))
                ctx.stroke(rightGrip, with: .color(bodyStroke), lineWidth: 1.5 * scale)
                ctx.fill(shell, with: .color(bodyFill))
                ctx.stroke(shell, with: .color(bodyStroke), lineWidth: 1.5 * scale)
                let inner = Path(roundedRect: CGRect(x: bx + 12 * scale, y: by + 6 * scale, width: bw - 24 * scale, height: 84 * scale), cornerRadius: 24 * scale)
                ctx.fill(inner, with: .color(bodyFill))

                let ltPt = CGPoint(x: bx + 52 * scale, y: by - 8 * scale)
                let lbPt = CGPoint(x: bx + 51 * scale, y: by + 2 * scale)
                let rtPt = CGPoint(x: bx + bw - 52 * scale, y: by - 8 * scale)
                let rbPt = CGPoint(x: bx + bw - 51 * scale, y: by + 2 * scale)
                let viewPt = CGPoint(x: cx - 24 * scale, y: by + (playStation ? 22 : 34) * scale)
                let menuPt = CGPoint(x: cx + 24 * scale, y: by + (playStation ? 22 : 34) * scale)
                let lsPt = playStation
                    ? CGPoint(x: cx - 38 * scale, y: by + 70 * scale)
                    : CGPoint(x: bx + 52 * scale, y: by + 38 * scale)
                let dpadPt = playStation
                    ? CGPoint(x: bx + 44 * scale, y: by + 38 * scale)
                    : CGPoint(x: cx - 38 * scale, y: by + 70 * scale)
                let facePt = CGPoint(x: bx + bw - 48 * scale, y: by + 38 * scale)
                let rsPt = CGPoint(x: cx + 38 * scale, y: by + 70 * scale)

                if playStation {
                    let tp = Path(roundedRect: CGRect(x: cx - 28 * scale, y: by + 12 * scale, width: 56 * scale, height: 24 * scale), cornerRadius: 5 * scale)
                    ctx.fill(tp, with: .color(wellFill))
                    ctx.stroke(tp, with: .color(.accentColor), lineWidth: 1.3 * scale)
                    for sx in [cx - 38 * scale, cx + 32 * scale] {
                        let b = Path(roundedRect: CGRect(x: sx, y: by + 18 * scale, width: 6 * scale, height: 10 * scale), cornerRadius: 3 * scale)
                        ctx.fill(b, with: .color(capFill))
                        ctx.stroke(b, with: .color(capStroke), lineWidth: 1.0 * scale)
                    }
                } else {
                    let guide = Path(ellipseIn: CGRect(x: cx - 9 * scale, y: by + 14 * scale, width: 18 * scale, height: 18 * scale))
                    ctx.fill(guide, with: .color(capFill))
                    ctx.stroke(guide, with: .color(.accentColor), lineWidth: 1.4 * scale)
                    for pt in [viewPt, menuPt] {
                        let b = Path(ellipseIn: CGRect(x: pt.x - 5 * scale, y: pt.y - 5 * scale, width: 10 * scale, height: 10 * scale))
                        ctx.fill(b, with: .color(capFill))
                        ctx.stroke(b, with: .color(capStroke), lineWidth: 1.0 * scale)
                    }
                }

                // Sticks
                for pt in [lsPt, rsPt] {
                    let outer = Path(ellipseIn: CGRect(x: pt.x - 16 * scale, y: pt.y - 16 * scale, width: 32 * scale, height: 32 * scale))
                    let cap = Path(ellipseIn: CGRect(x: pt.x - 11 * scale, y: pt.y - 11 * scale, width: 22 * scale, height: 22 * scale))
                    ctx.fill(outer, with: .color(wellFill))
                    ctx.fill(cap, with: .color(capFill))
                    ctx.stroke(cap, with: .color(capStroke), lineWidth: 1.2 * scale)
                }

                // D-pad
                let a = 5 * scale, b = 13 * scale
                var dpad = Path()
                let pts = [
                    CGPoint(x: dpadPt.x - a, y: dpadPt.y - b), CGPoint(x: dpadPt.x + a, y: dpadPt.y - b),
                    CGPoint(x: dpadPt.x + a, y: dpadPt.y - a), CGPoint(x: dpadPt.x + b, y: dpadPt.y - a),
                    CGPoint(x: dpadPt.x + b, y: dpadPt.y + a), CGPoint(x: dpadPt.x + a, y: dpadPt.y + a),
                    CGPoint(x: dpadPt.x + a, y: dpadPt.y + b), CGPoint(x: dpadPt.x - a, y: dpadPt.y + b),
                    CGPoint(x: dpadPt.x - a, y: dpadPt.y + a), CGPoint(x: dpadPt.x - b, y: dpadPt.y + a),
                    CGPoint(x: dpadPt.x - b, y: dpadPt.y - a), CGPoint(x: dpadPt.x - a, y: dpadPt.y - a),
                ]
                dpad.addLines(pts)
                dpad.closeSubpath()
                ctx.fill(dpad, with: .color(capFill))
                ctx.stroke(dpad, with: .color(capStroke), lineWidth: 1.1 * scale)

                // Face buttons
                let fd = 13 * scale
                let faces: [(CGFloat, CGFloat, String)] = [
                    (facePt.x, facePt.y - fd, playStation ? "△" : "Y"),
                    (facePt.x - fd, facePt.y, playStation ? "□" : "X"),
                    (facePt.x + fd, facePt.y, playStation ? "○" : "B"),
                    (facePt.x, facePt.y + fd, playStation ? "×" : "A"),
                ]
                for (fx, fy, glyph) in faces {
                    let r = 6.5 * scale
                    let fc = Path(ellipseIn: CGRect(x: fx - r, y: fy - r, width: r * 2, height: r * 2))
                    ctx.fill(fc, with: .color(capFill))
                    ctx.stroke(fc, with: .color(capStroke), lineWidth: 1.0 * scale)
                    ctx.draw(Text(glyph).font(.system(size: max(6.5, 7 * scale), weight: .bold)).foregroundStyle(textPrimary), at: CGPoint(x: fx, y: fy))
                }

                // Callouts
                func callout(_ anchor: CGPoint, edgeX: CGFloat, y: CGFloat, left: Bool, title: String, sub: String) {
                    let elbowX = left ? anchor.x - 10 : anchor.x + 10
                    let endX = left ? edgeX + 6 : edgeX - 6
                    var line = Path()
                    line.move(to: anchor)
                    line.addLine(to: CGPoint(x: elbowX, y: y))
                    line.addLine(to: CGPoint(x: endX, y: y))
                    ctx.stroke(line, with: .color(lineCol), lineWidth: 1.0)
                    let dot = Path(ellipseIn: CGRect(x: anchor.x - 2.5, y: anchor.y - 2.5, width: 5, height: 5))
                    ctx.fill(dot, with: .color(.accentColor))
                    let anchorPt: UnitPoint = left ? .trailing : .leading
                    ctx.draw(Text(title).font(.system(size: max(8.5, 9 * scale), weight: .semibold)).foregroundStyle(textPrimary),
                             at: CGPoint(x: edgeX, y: y - 5), anchor: anchorPt)
                    ctx.draw(Text(sub).font(.system(size: max(7.5, 8 * scale))).foregroundStyle(textSecondary),
                             at: CGPoint(x: edgeX, y: y + 6), anchor: anchorPt)
                }

                let leftEdge = bx - 24 * scale
                let rightEdge = bx + bw + 24 * scale
                callout(ltPt, edgeX: leftEdge, y: by - 4 * scale, left: true, title: playStation ? "L2" : "LT", sub: t("act_aim"))
                callout(lbPt, edgeX: leftEdge, y: by + 26 * scale, left: true, title: playStation ? "L1" : "LB", sub: t("act_heal"))
                callout(viewPt, edgeX: leftEdge, y: by + 56 * scale, left: true, title: playStation ? "Share" : "View", sub: t("act_inv"))
                callout(lsPt, edgeX: leftEdge, y: by + 88 * scale, left: true, title: t("pad_lstick"), sub: t("pad_move"))
                callout(dpadPt, edgeX: leftEdge, y: by + 122 * scale, left: true, title: "D-Pad", sub: "\(t("act_leanl")) / \(t("act_leanr"))")

                callout(rtPt, edgeX: rightEdge, y: by - 4 * scale, left: false, title: playStation ? "R2" : "RT", sub: t("act_fire"))
                callout(rbPt, edgeX: rightEdge, y: by + 26 * scale, left: false, title: playStation ? "R1" : "RB", sub: t("pad_nextweapon"))
                callout(menuPt, edgeX: rightEdge, y: by + 56 * scale, left: false, title: playStation ? "Options" : "Menu", sub: t("pad_menu"))
                callout(facePt, edgeX: rightEdge, y: by + 88 * scale, left: false, title: playStation ? "△ □ × ○" : "Y X A B", sub: "\(t("act_jump")) · \(t("act_reload")) · \(t("act_action")) · \(t("act_crouch"))")
                callout(rsPt, edgeX: rightEdge, y: by + 122 * scale, left: false, title: t("pad_rstick"), sub: t("pad_lookaround"))
            }
            .frame(height: 220)

            Text(t("pad_layout_hint") + " " + t("pad_menus"))
                .font(.caption)
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)
        }
        .padding(.vertical, 6)
    }
}
