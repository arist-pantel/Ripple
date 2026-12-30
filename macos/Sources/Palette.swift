import AppKit
import SwiftUI

struct RGB: Equatable {
    var r, g, b: Double
    init(_ r: Double, _ g: Double, _ b: Double) { self.r = r; self.g = g; self.b = b }
    init(hex: UInt32) {
        self.init(Double((hex >> 16) & 255) / 255, Double((hex >> 8) & 255) / 255, Double(hex & 255) / 255)
    }
    var color: Color { Color(red: bounded(r), green: bounded(g), blue: bounded(b)) }
    var nsColor: NSColor { NSColor(red: bounded(r), green: bounded(g), blue: bounded(b), alpha: 1) }
    var brightness: Double { 0.299 * r + 0.587 * g + 0.114 * b }
    var saturation: Double { max(r, max(g,b)) - min(r, min(g,b)) }
    func mixed(_ other: RGB, _ amount: Double) -> RGB {
        let t = bounded(amount); return RGB(r + (other.r-r)*t, g + (other.g-g)*t, b + (other.b-b)*t)
    }
    func distance(_ other: RGB) -> Double { pow(r-other.r,2) + pow(g-other.g,2) + pow(b-other.b,2) }
}

struct Palette {
    var surface, text, accent: RGB
    static let fallback = Palette(surface: RGB(hex: 0x082633), text: RGB(hex: 0xE1FBFF), accent: RGB(hex: 0x35E5CE))
    func mixed(_ other: Palette, _ t: Double) -> Palette {
        Palette(surface: surface.mixed(other.surface,t), text: text.mixed(other.text,t), accent: accent.mixed(other.accent,t))
    }

    static func from(_ image: NSImage?) -> Palette {
        guard let image = image,
              let source = image.cgImage(forProposedRect: nil, context: nil, hints: nil) else { return fallback }
        var pixels = [UInt8](repeating: 0, count: 40*40*4)
        let samples: [RGB] = pixels.withUnsafeMutableBytes { (bytes: UnsafeMutableRawBufferPointer) -> [RGB] in
            guard let context = CGContext(data: bytes.baseAddress, width: 40, height: 40, bitsPerComponent: 8,
                bytesPerRow: 160, space: CGColorSpaceCreateDeviceRGB(),
                bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return [] }
            context.interpolationQuality = .medium
            context.draw(source, in: CGRect(x: 0, y: 0, width: 40, height: 40))
            var colors: [RGB] = []
            colors.reserveCapacity(bytes.count / 4)
            for i in stride(from: 0, to: bytes.count, by: 4) {
                let red: Double = Double(bytes[i]) / 255.0
                let green: Double = Double(bytes[i + 1]) / 255.0
                let blue: Double = Double(bytes[i + 2]) / 255.0
                colors.append(RGB(red, green, blue))
            }
            return colors
        }
        guard let first = samples.first else { return fallback }
        var centers = [first]
        for _ in 1..<5 {
            var farthest = first, best = -1.0
            for sample in samples {
                let d = centers.map { $0.distance(sample) }.min() ?? 0
                if d > best { best = d; farthest = sample }
            }
            centers.append(farthest)
        }
        var counts = Array(repeating: 0, count: 5)
        for _ in 0..<8 {
            counts = Array(repeating: 0, count: 5)
            var sums = Array(repeating: RGB(0,0,0), count: 5)
            for s in samples {
                var nearest = 0
                for i in 1..<5 where centers[i].distance(s) < centers[nearest].distance(s) { nearest = i }
                counts[nearest] += 1
                sums[nearest].r += s.r; sums[nearest].g += s.g; sums[nearest].b += s.b
            }
            for i in 0..<5 where counts[i] > 0 {
                let count = Double(counts[i])
                centers[i] = RGB(sums[i].r/count, sums[i].g/count, sums[i].b/count)
            }
        }
        let dominant = centers[counts.firstIndex(of: counts.max() ?? 0) ?? 0]
        let light = dominant.brightness > 165.0/255
        let text = centers.max { abs($0.brightness-dominant.brightness) < abs($1.brightness-dominant.brightness) } ?? first
        func score(_ c: RGB) -> Double { 0.35*sqrt(c.distance(dominant)) + 0.25*sqrt(c.distance(text)) + c.saturation }
        let accent = centers.max { score($0) < score($1) } ?? first
        let dark = RGB(0,0,0), white = RGB(1,1,1)
        let surface = dominant.mixed(light ? white : dark, light ? 0.52 : 0.64)
        let ink = text.mixed(light ? dark : white, 0.83)
        return Palette(surface: surface, text: ink, accent: abs(accent.brightness-surface.brightness) < 75.0/255 ? accent.mixed(ink,0.53) : accent)
    }
}

enum SampleCovers {
    static func make(warm: Bool) -> NSImage {
        let shadow = RGB(hex: warm ? 0x391128 : 0x022F40)
        let sky = RGB(hex: warm ? 0xFFBE98 : 0xD2FFF9)
        let sun = RGB(hex: warm ? 0xFF6821 : 0x00D5BD)
        return NSImage(size: NSSize(width: 160, height: 160), flipped: true) { rect in
            NSGradient(starting: sky.nsColor, ending: sun.nsColor)?.draw(in: rect, angle: 90)
            sun.nsColor.setFill()
            NSBezierPath(ovalIn: NSRect(x: 55, y: 26, width: 64, height: 64)).fill()
            for layer in 0..<5 {
                shadow.mixed(sun, 0.09 * Double(4-layer)).nsColor.setFill()
                let y = CGFloat(82 + layer * 12)
                let path = NSBezierPath()
                path.move(to: NSPoint(x: 0, y: y))
                path.curve(to: NSPoint(x: 90, y: y), controlPoint1: NSPoint(x: 30,y: y-33), controlPoint2: NSPoint(x: 65,y: y-33))
                path.curve(to: NSPoint(x: 180, y: y), controlPoint1: NSPoint(x: 120,y: y+33), controlPoint2: NSPoint(x: 150,y: y+33))
                path.line(to: NSPoint(x: 180,y: 180)); path.line(to: NSPoint(x: 0,y: 180)); path.close(); path.fill()
            }
            return true
        }
    }
}
