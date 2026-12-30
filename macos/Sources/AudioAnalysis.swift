import Foundation

struct AudioFrame {
    let bands: [Double]
    let bass, level, beat: Double
    static let silent = AudioFrame(bands: Array(repeating: 0, count: 12), bass: 0, level: 0, beat: 0)

    static func demo(_ phase: Double) -> Self {
        var bands: [Double] = []
        for i in 0..<12 {
            let index = Double(i)
            let wave = abs(sin(phase * 2 + index * 0.63))
            bands.append(0.15 + 0.7 * wave / (1 + index * 0.07))
        }
        let beat = pow(0.5 + 0.5 * sin(phase * 3), 4)
        return AudioFrame(bands: bands, bass: 0.25 + 0.65 * beat, level: 0.45, beat: beat)
    }
}

// Same bounded FFT, logarithmic bands and adaptive bass onset envelope as Windows.
final class BeatFollower {
    private var fast = 0.0, baseline = 0.0, peak = 0.0, pulse = 0.0
    func update(bassMagnitude: Double, rms: Double) -> Double {
        let energy = rms >= 0.0008 && bassMagnitude >= 0.0005 ? sqrt(min(1, bassMagnitude)) : 0
        let rise = max(0, energy - fast)
        fast += (energy - fast) * (energy > fast ? 0.85 : 0.40)
        peak = max(fast, peak * 0.975)
        let reference = max(0.025, max(peak * 0.30, baseline))
        let contrast = min(1, max(0, (fast - baseline) / reference))
        let onset = min(1, rise / max(0.035, peak * 0.45))
        baseline += (fast - baseline) * (fast > baseline ? 0.13 : 0.10)
        let relative = min(1, fast / max(0.035, peak))
        let target = energy > 0 ? 0.18 * relative + 0.82 * max(contrast, onset) : 0
        pulse = max(target, pulse * 0.68)
        if pulse < 0.012 { pulse = 0 }
        return pulse
    }
}

final class AudioAnalyzer {
    private let size = 2048
    private var real = Array(repeating: 0.0, count: 2048)
    private var imaginary = Array(repeating: 0.0, count: 2048)
    private var samples = Array(repeating: 0.0, count: 2048)
    private let window = (0..<2048).map { 0.5 - 0.5 * cos(2 * Double.pi * Double($0) / 2047) }
    private var smooth = Array(repeating: 0.0, count: 12)
    private var written = 0, cursor = 0
    private var bass = 0.0, level = 0.0
    private let follower = BeatFollower()

    func add(_ value: Double) {
        samples[cursor] = bounded(value, -1, 1)
        cursor = (cursor + 1) % size
        written = min(size, written + 1)
    }

    func analyze(sampleRate: Double) -> AudioFrame {
        guard written == size, sampleRate.isFinite, sampleRate >= 8000 else { return .silent }
        var sum = 0.0
        for i in 0..<size {
            let x = samples[(cursor + i) % size]
            sum += x * x
            real[i] = x * window[i]
            imaginary[i] = 0
        }
        var j = 0
        for i in 1..<size {
            var bit = size >> 1
            while j & bit != 0 { j ^= bit; bit >>= 1 }
            j ^= bit
            if i < j { real.swapAt(i, j) }
        }
        var length = 2
        while length <= size {
            let angle = -2 * Double.pi / Double(length), wr = cos(angle), wi = sin(angle)
            for start in stride(from: 0, to: size, by: length) {
                var ur = 1.0, ui = 0.0
                for i in 0..<(length / 2) {
                    let a = start + i, b = a + length / 2
                    let r = real[b] * ur - imaginary[b] * ui
                    let m = real[b] * ui + imaginary[b] * ur
                    real[b] = real[a] - r; imaginary[b] = imaginary[a] - m
                    real[a] += r; imaginary[a] += m
                    let next = ur * wr - ui * wi
                    ui = ur * wi + ui * wr; ur = next
                }
            }
            length <<= 1
        }
        var bands = Array(repeating: 0.0, count: 12)
        var bassPeak = 0.0
        for i in 1..<(size / 2) {
            let f = Double(i) * sampleRate / Double(size)
            if f < 35 || f >= 16000 { continue }
            let magnitude = 4 * sqrt(real[i] * real[i] + imaginary[i] * imaginary[i]) / Double(size)
            if f <= 180 { bassPeak = max(bassPeak, magnitude) }
            let band = min(11, Int(12 * log(f / 35) / log(16000 / 35.0)))
            bands[band] = max(bands[band], magnitude)
        }
        func damp(_ before: Double, _ after: Double) -> Double { before + (after - before) * (after > before ? 0.65 : 0.25) }
        for i in bands.indices {
            smooth[i] = damp(smooth[i], min(1, sqrt(bands[i]) * 1.65))
            bands[i] = smooth[i]
        }
        bass = damp(bass, min(1, sqrt(bassPeak) * 1.5))
        let rms = sqrt(sum / Double(size))
        level = damp(level, min(1, rms * 2))
        return AudioFrame(bands: bands, bass: bass, level: level, beat: follower.update(bassMagnitude: bassPeak, rms: rms))
    }
}
