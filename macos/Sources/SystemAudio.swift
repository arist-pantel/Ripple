import Foundation
import CoreAudio
import AudioToolbox

// Private, unmuted system-output tap. Captured samples exist only in the bounded analyzer.
// The callback and analyzer timer are serialized on a dedicated queue, never the UI queue.
final class SystemAudio {
    private let control = DispatchQueue(label: "Ripple.audio.control")
    private let callbackQueue = DispatchQueue(label: "Ripple.audio.samples", qos: .userInitiated)
    private let lock = NSLock()
    private var requested = false
    private var statusText = "Off"
    private var latestFrame: AudioFrame?
    private var publishedAt = Date.distantPast
    private var tap: AudioObjectID = kAudioObjectUnknown
    private var aggregate: AudioObjectID = kAudioObjectUnknown
    private var proc: AudioDeviceIOProcID?
    private var running = false
    private var timer: DispatchSourceTimer?
    private var lastPacket = Date.distantPast
    private var lastSignal = Date.distantPast
    private var analyzer = AudioAnalyzer()

    var status: String { lock.lock(); defer { lock.unlock() }; return statusText }
    var frame: AudioFrame? {
        lock.lock(); defer { lock.unlock() }
        return requested && Date().timeIntervalSince(publishedAt) < 0.5 ? latestFrame : nil
    }

    private func publish(_ frame: AudioFrame?, _ status: String) {
        lock.lock(); defer { lock.unlock() }
        guard requested else { return }
        latestFrame = frame; publishedAt = Date(); statusText = status
    }

    func setActive(_ active: Bool) {
        lock.lock()
        if requested == active { lock.unlock(); return }
        requested = active
        if !active { latestFrame = nil; statusText = "Off" }
        else { statusText = "Connecting to system audio" }
        lock.unlock()
        control.async { [weak self] in
            guard let self = self else { return }
            if active {
                self.lock.lock(); let stillRequested = self.requested; self.lock.unlock()
                if stillRequested && !self.running { self.start() }
            } else { self.stop() }
        }
    }

    func shutdown() {
        lock.lock(); requested = false; latestFrame = nil; statusText = "Off"; lock.unlock()
        control.sync { stop() }
    }

    private func checked(_ result: OSStatus, _ operation: String) throws {
        if result != noErr {
            throw NSError(domain: "Ripple.CoreAudio", code: Int(result),
                          userInfo: [NSLocalizedDescriptionKey: "\(operation) (\(result))"])
        }
    }

    private func start() {
        do {
            // Mono mixdown is enough for frequency analysis and avoids duplicating samples.
            let description = CATapDescription(monoGlobalTapButExcludeProcesses: [])
            description.name = "Ripple private audio analysis"
            description.isPrivate = true
            description.muteBehavior = .unmuted
            description.uuid = UUID()
            try checked(AudioHardwareCreateProcessTap(description, &tap), "Create audio tap")

            var address = AudioObjectPropertyAddress(mSelector: kAudioTapPropertyFormat,
                mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain)
            var format = AudioStreamBasicDescription()
            var bytes = UInt32(MemoryLayout<AudioStreamBasicDescription>.size)
            try checked(AudioObjectGetPropertyData(tap, &address, 0, nil, &bytes, &format), "Read tap format")
            guard format.mFormatID == kAudioFormatLinearPCM,
                  format.mFormatFlags & kAudioFormatFlagIsFloat != 0,
                  format.mBitsPerChannel == 32, format.mChannelsPerFrame == 1,
                  format.mSampleRate >= 8000, format.mSampleRate <= 384000 else {
                throw NSError(domain: "Ripple.CoreAudio", code: -1,
                    userInfo: [NSLocalizedDescriptionKey: "Unsupported mono tap format"])
            }
            let rate = format.mSampleRate
            let configuration: [String: Any] = [
                kAudioAggregateDeviceNameKey: "Ripple private analysis",
                kAudioAggregateDeviceUIDKey: UUID().uuidString,
                kAudioAggregateDeviceIsPrivateKey: true,
                kAudioAggregateDeviceTapAutoStartKey: true,
                kAudioAggregateDeviceTapListKey: [[kAudioSubTapUIDKey: description.uuid.uuidString,
                                                  kAudioSubTapDriftCompensationKey: true]]
            ]
            try checked(AudioHardwareCreateAggregateDevice(configuration as CFDictionary, &aggregate), "Create private aggregate device")
            callbackQueue.sync {
                analyzer = AudioAnalyzer()
                lastPacket = .distantPast
                lastSignal = .distantPast
            }
            try checked(AudioDeviceCreateIOProcIDWithBlock(&proc, aggregate, callbackQueue) { [weak self] _, input, _, _, _ in
                guard let self = self else { return }
                let list = UnsafeMutableAudioBufferListPointer(UnsafeMutablePointer(mutating: input))
                guard let buffer = list.first, buffer.mNumberChannels == 1, let data = buffer.mData else { return }
                let count = min(Int(buffer.mDataByteSize) / MemoryLayout<Float>.size, 32768)
                guard count > 0 else { return }
                let samples = data.assumingMemoryBound(to: Float.self)
                for i in 0..<count { self.analyzer.add(Double(samples[i])) }
                self.lastPacket = Date()
            }, "Register tap input")
            guard let proc = proc else { throw NSError(domain: "Ripple.CoreAudio", code: -2) }
            try checked(AudioDeviceStart(aggregate, proc), "Start system audio (permission required)")
            running = true
            publish(nil, "Waiting for audio input")
            let ticker = DispatchSource.makeTimerSource(queue: callbackQueue)
            ticker.schedule(deadline: .now(), repeating: .milliseconds(40), leeway: .milliseconds(5))
            ticker.setEventHandler { [weak self] in
                guard let self = self else { return }
                let fresh = Date().timeIntervalSince(self.lastPacket) < 0.2
                if !fresh { self.publish(nil, "No audio packets • procedural fallback"); return }
                let frame = self.analyzer.analyze(sampleRate: rate)
                if frame.level > 0.003 { self.lastSignal = Date() }
                let signal = Date().timeIntervalSince(self.lastSignal) < 2
                self.publish(frame, signal ? "Live system audio" : "Waiting for audible output")
            }
            timer = ticker; ticker.resume()
        } catch {
            stop()
            publish(nil, "Audio unavailable • procedural fallback")
            NSLog("Ripple audio tap: %@", error.localizedDescription)
        }
    }

    private func stop() {
        timer?.cancel(); timer = nil
        if let proc = proc {
            if running { AudioDeviceStop(aggregate, proc) }
            AudioDeviceDestroyIOProcID(aggregate, proc)
        }
        proc = nil; running = false
        if aggregate != kAudioObjectUnknown { AudioHardwareDestroyAggregateDevice(aggregate); aggregate = kAudioObjectUnknown }
        if tap != kAudioObjectUnknown { AudioHardwareDestroyProcessTap(tap); tap = kAudioObjectUnknown }
        callbackQueue.sync { analyzer = AudioAnalyzer(); lastPacket = .distantPast; lastSignal = .distantPast }
    }
}
