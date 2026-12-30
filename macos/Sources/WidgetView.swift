import AppKit
import SwiftUI

struct WidgetSurface: View {
    let frame: WidgetFrame
    let settings: StudioSettings
    let command: ((PlaybackCommand) -> Void)?
    let menu: (() -> AnyView)?
    var draggable = false

    var body: some View {
        GeometryReader { geo in
            let scale = min(geo.size.width / 460, geo.size.height / 160)
            ZStack(alignment: .topLeading) {
                Canvas { context, _ in draw(context) }
                    .frame(width: 460, height: 160)
                VStack(alignment: .leading, spacing: 4) {
                    Text(frame.track.title).font(.system(size: 24, weight: .bold)).lineLimit(1)
                    Text(frame.track.artist).font(.system(size: 16)).opacity(0.9).lineLimit(1)
                }
                .foregroundStyle(frame.palette.text.color)
                .frame(width: 254, alignment: .leading)
                .offset(x: 165, y: 11)
                if let menu = menu { menu().frame(width: 32, height: 30).offset(x: 423, y: 2) }
                progressBar.offset(x: 167, y: 74)
                controls.offset(x: 185, y: 100)
                if draggable {
                    DragHandle().frame(width: 144, height: 145).offset(x: 5, y: 7)
                    DragHandle().frame(width: 254, height: 62).offset(x: 165, y: 6)
                }
            }
            .frame(width: 460, height: 160)
            .scaleEffect(scale, anchor: .topLeading)
            .frame(width: 460 * scale, height: 160 * scale)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
    }

    private var progressBar: some View {
        ZStack(alignment: .leading) {
            Capsule().fill(frame.palette.surface.mixed(frame.palette.text, 0.29).color).frame(height: 5)
            Capsule().fill(frame.palette.accent.color).frame(width: 270 * frame.track.progress, height: 5)
        }
        .frame(width: 270, height: 19)
        .contentShape(Rectangle())
        .gesture(DragGesture(minimumDistance: 0).onEnded { v in
            if frame.track.duration > 0 { command?(.seek(bounded(v.location.x / 270) * frame.track.duration)) }
        })
    }

    private var controls: some View {
        HStack(spacing: 0) {
            control("backward.end.fill", label: "Previous", width: 76) { command?(.previous) }
            Button { command?(.toggle) } label: {
                Image(systemName: frame.track.playing ? "pause.fill" : "play.fill")
                    .font(.system(size: 19, weight: .semibold))
                    .foregroundStyle(frame.palette.accent.brightness > 0.55 ? Color.black : Color.white)
                    .frame(width: 44, height: 44).background(frame.palette.accent.color, in: Circle())
            }.buttonStyle(.plain).accessibilityLabel(frame.track.playing ? "Pause" : "Play")
            control("forward.end.fill", label: "Next", width: 76) { command?(.next) }
        }
        .frame(width: 234, alignment: .center)
    }

    private func control(_ symbol: String, label: String, width: CGFloat, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Image(systemName: symbol).font(.system(size: 18, weight: .semibold))
                .foregroundStyle(frame.palette.text.color).frame(width: width, height: 44)
        }.buttonStyle(.plain).accessibilityLabel(label)
    }

    private func draw(_ input: GraphicsContext) {
        var ctx = input
        let bounds = CGRect(x: 1, y: 1, width: 458, height: 158)
        let rounded = Path(roundedRect: bounds, cornerRadius: 21)
        ctx.clip(to: rounded)
        let palette = frame.palette
        ctx.fill(rounded, with: .linearGradient(Gradient(colors: [palette.surface.color, palette.surface.mixed(palette.accent, 0.13).color]),
            startPoint: .zero, endPoint: CGPoint(x: 460, y: 160)))
        var flash = 0.0
        for e in settings.visual.effects where e.enabled { drawEffect(e, transition: false, context: &ctx, flash: &flash) }
        if frame.transitionProgress < 1 {
            for e in settings.transition.effects where e.enabled { drawEffect(e, transition: true, context: &ctx, flash: &flash) }
        }
        if flash > 0 {
            ctx.fill(Path(CGRect(x: 150,y: 0,width: 310,height: 160)), with: .color(palette.accent.color.opacity(flash)))
        }
        drawCover(ctx)
        ctx.stroke(rounded, with: .color(palette.surface.mixed(palette.text,0.25).color), lineWidth: 1)
    }

    private func drawEffect(_ e: Effect, transition: Bool, context ctx: inout GraphicsContext, flash: inout Double) {
        let t = settings.transition.easing.apply(frame.transitionProgress)
        let envelope = transition ? sin(Double.pi * t) : 1
        let phase = frame.phase * e.speed
        let strength = e.strength * envelope, opacity = e.opacity * envelope
        let count = settings.lowPower ? min(e.count, 8) : e.count
        let reactive = settings.visual.reactive && frame.track.playing
        let beat = reactive ? frame.audio.beat * min(1, e.strength / 0.55) : 0
        let bass = reactive ? frame.audio.bass * e.strength : 0
        let color = frame.palette.accent.color

        switch e.kind {
        case .original:
            let layers = max(1,min(settings.lowPower ? 6 : 24,e.count*2))
            let swell = 1 + 0.35*bass + 1.35*beat, spread = 1 + 0.55*beat
            for i in 0..<layers {
                let layer = Double(i)
                let offset = sin(phase + layer*0.19) * 29 * e.strength / 0.55 * swell
                var path = Path()
                path.move(to: CGPoint(x: 120,y: 98+layer*2*spread))
                path.addCurve(to: CGPoint(x: 480,y: 79+layer*3*spread),
                    control1: CGPoint(x: 250,y: 204+offset), control2: CGPoint(x: 339,y: 33-offset))
                ctx.stroke(path, with: .color(color.opacity(min(1,(0.055+layer*0.012)*e.opacity/0.65*(1+0.85*beat)))),
                           lineWidth: max(0.5,(12-layer)*e.thickness/2*(1+0.55*beat)))
            }
        case .wave:
            let swell = 1+0.35*bass+1.50*beat, spread = 1+0.60*beat
            for i in 0..<count {
                let line = Double(i)
                var path = Path()
                path.move(to: CGPoint(x: 140,y: 80+line*3*spread))
                for x in stride(from: 140, through: 480, by: settings.lowPower ? 16 : 8) {
                    let y = 80+(line-Double(count)/2)*4*spread+sin(Double(x)/45+phase+line*0.35)*(9+25*strength)*swell
                    path.addLine(to: CGPoint(x: Double(x), y: y))
                }
                ctx.stroke(path, with: .color(color.opacity(min(0.90,opacity*0.45*(1+1.3*beat)))),
                           lineWidth: e.thickness*(1+0.65*beat))
            }
        case .spectrum:
            for i in 0..<count {
                let band = i * frame.audio.bands.count / count
                let h = 4+66*frame.audio.bands[band]*strength, step = 305/Double(count)
                let rect = CGRect(x: 150+Double(i)*step,y: 153-h,width: min(step-0.5,max(1,step*e.thickness/3)),height: h)
                ctx.fill(Path(roundedRect: rect, cornerRadius: 3), with: .color(color.opacity(opacity*0.5)))
            }
        case .glow:
            let amount = min(0.5,opacity*strength*(0.45+0.15*sin(phase)))
            ctx.fill(Path(ellipseIn: CGRect(x:155,y:6,width:330,height:148)), with: .radialGradient(
                Gradient(colors:[color.opacity(amount),color.opacity(0)]),center:CGPoint(x:320,y:80),startRadius:0,endRadius:165))
        case .pulse:
            let hit = !frame.track.playing ? 0 : reactive ? frame.audio.beat : pow(0.5+0.5*sin(phase*3),4)
            let impact = hit*min(1,strength/0.55)
            if impact > 0.01 && opacity > 0 {
                let center = CGPoint(x:318,y:82), rx = 125+45*impact, ry = 52+20*impact
                ctx.fill(Path(ellipseIn:CGRect(x:center.x-rx,y:center.y-ry,width:rx*2,height:ry*2)),
                    with:.radialGradient(Gradient(colors:[color.opacity(min(0.42,opacity*impact*0.6)),color.opacity(0)]),center:center,startRadius:0,endRadius:rx))
                let radius = 72+70*impact
                let ring = frame.palette.accent.mixed(frame.palette.text,0.18).color
                for echo in [false,true] {
                    let r = radius+(echo ? 16 : 0), h = r*0.43
                    ctx.stroke(Path(ellipseIn:CGRect(x:center.x-r,y:center.y-h,width:2*r,height:2*h)),
                        with:.color(ring.opacity(min(0.75,opacity*impact)*(echo ? 0.28 : 1))),
                        lineWidth: 1+(echo ? 2 : 4)*impact)
                }
            }
        case .particles:
            for i in 0..<count {
                let n = Double(i)
                let x = 151+(n*97.31+phase*22).truncatingRemainder(dividingBy:304)
                let y = 15+((n*43.7+16*sin(phase+n)).truncatingRemainder(dividingBy:125)+125).truncatingRemainder(dividingBy:125)
                let r = 0.6+e.thickness*(0.2+strength*0.7)
                ctx.fill(Path(ellipseIn:CGRect(x:x-r,y:y-r,width:r*2,height:r*2)),with:.color(color.opacity(opacity*0.45)))
            }
        case .ripple:
            for i in 0..<count {
                let r=max(0,(t*1.4-Double(i)*0.06)*380)
                if r > 0 { ctx.stroke(Path(ellipseIn:CGRect(x:80-r,y:80-r,width:2*r,height:2*r)),with:.color(color.opacity(opacity*0.45)),lineWidth:e.thickness) }
            }
        case .flash:
            let wave = transition ? envelope : 0.5+0.5*sin(frame.phase*min(2,e.speed))
            flash = StudioSettings.combineFlash(flash,opacity*strength*wave*0.15)
        case .crossfade,.slide,.dissolve,.accent: break
        }
    }

    private func drawCover(_ input: GraphicsContext) {
        var ctx = input
        let rect = CGRect(x:13,y:13,width:134,height:134)
        ctx.clip(to: Path(roundedRect: rect,cornerRadius:13))
        guard let cover = frame.cover else {
            ctx.fill(Path(rect), with: .linearGradient(Gradient(colors:[frame.palette.surface.mixed(frame.palette.accent,0.4).color,frame.palette.surface.color]),startPoint:rect.origin,endPoint:CGPoint(x:147,y:147)))
            return
        }
        let layers = Set(settings.transition.effects.filter { $0.enabled }.map { $0.kind })
        let t = settings.transition.easing.apply(frame.transitionProgress)
        if let old = frame.previousCover, t < 1, !layers.isDisjoint(with:[.crossfade,.slide,.dissolve]) {
            ctx.draw(Image(nsImage:old), in:rect)
            if layers.contains(.slide) { ctx.translateBy(x:(1-t)*rect.width,y:0) }
            if layers.contains(.crossfade) { ctx.opacity=t }
            if layers.contains(.dissolve) {
                var tiles=Path()
                for y in 0..<8 { for x in 0..<8 where Double((x*19+y*37)%64)/64 < t {
                    tiles.addRect(CGRect(x:rect.minX+Double(x)*rect.width/8,y:rect.minY+Double(y)*rect.height/8,width:rect.width/8,height:rect.height/8))
                }}
                ctx.clip(to:tiles)
            }
        }
        ctx.draw(Image(nsImage:cover),in:rect)
    }
}

private struct DragHandle: NSViewRepresentable {
    func makeNSView(context: Context) -> NSView { DragView() }
    func updateNSView(_ nsView: NSView, context: Context) {}
    private final class DragView: NSView {
        override func mouseDown(with event: NSEvent) { window?.performDrag(with: event) }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    }
}
