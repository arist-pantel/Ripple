import AppKit
import SwiftUI

struct WidgetFrame {
    var track = TrackInfo()
    var cover: NSImage?
    var previousCover: NSImage?
    var palette = Palette.fallback
    var phase = 0.0
    var transitionProgress = 1.0
    var audio = AudioFrame.silent
}

final class RippleStore: ObservableObject {
    @Published private(set) var frame = WidgetFrame()
    @Published private(set) var settings: StudioSettings
    @Published private(set) var audioStatus = "Off"
    @Published private(set) var notice = ""
    private let spotify = SpotifyController()
    private let systemAudio = SystemAudio()
    private var pollTimer: Timer?
    private var animationTimer: Timer?
    private var lastTick = Date()
    private var transitionStart: Date?
    private var target = Palette.fallback
    private var previousPalette = Palette.fallback
    private var polling = false, sending = false, automationBlocked = false
    private var preview = false, warm = true
    private var visible = true
    private var generation = 0
    private var artworkTask: URLSessionDataTask?
    private var requestedArtwork = ""
    private let demoOnly: Bool

    init(demoOnly: Bool = false) {
        self.demoOnly = demoOnly
        settings = demoOnly ? StudioSettings() : SettingsStorage.load()
    }

    func start() {
        if demoOnly { showPreview(warm: true) }
        else {
            pollTimer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in self?.poll() }
            poll()
        }
        scheduleAnimation()
    }

    private func scheduleAnimation() {
        animationTimer?.invalidate()
        lastTick = Date()
        animationTimer = Timer.scheduledTimer(withTimeInterval: settings.lowPower ? 0.08 : 0.04, repeats: true) { [weak self] _ in self?.animate() }
    }

    func setVisible(_ value: Bool) {
        visible = value
        refreshAudio()
    }

    func apply(_ value: StudioSettings) throws {
        var next = value
        next.normalize()
        if !demoOnly { try SettingsStorage.save(next) }
        settings = next
        scheduleAnimation()
        refreshAudio()
    }

    func stop() {
        pollTimer?.invalidate(); animationTimer?.invalidate()
        artworkTask?.cancel()
        systemAudio.shutdown()
    }

    private func refreshAudio() {
        systemAudio.setActive(!demoOnly && visible && frame.track.playing && !preview &&
            settings.visual.reactive && settings.visual.effects.contains(where: { $0.enabled }))
    }

    private func animate() {
        let now = Date(), step = min(0.25, max(0, now.timeIntervalSince(lastTick)))
        lastTick = now
        let status = systemAudio.status
        if status != audioStatus { audioStatus = status }
        if !visible { return }
        var state = frame
        if state.track.playing {
            state.phase += step * 0.8
            if state.track.duration > 0 {
                state.track.position = min(state.track.duration, state.track.position + step)
            }
        }
        if let began = transitionStart {
            state.transitionProgress = min(1, now.timeIntervalSince(began) / settings.transition.duration)
            if settings.transition.effects.contains(where: { $0.enabled && $0.kind == .accent }) {
                state.palette = previousPalette.mixed(target, settings.transition.easing.apply(state.transitionProgress))
            } else { state.palette = state.palette.mixed(target, 0.16) }
            if state.transitionProgress >= 1 { transitionStart = nil; state.previousCover = nil }
        } else {
            state.palette = state.palette.mixed(target, 0.16)
        }
        state.audio = state.track.playing
            ? (settings.visual.reactive && !preview ? systemAudio.frame ?? .demo(state.phase) : .demo(state.phase))
            : .silent
        frame = state
    }

    private func poll() {
        guard !demoOnly, !polling, !preview, !automationBlocked else { return }
        polling = true
        let token = generation
        spotify.poll { [weak self] result in
            guard let self = self else { return }
            self.polling = false
            guard token == self.generation, !self.preview else { return }
            switch result {
            case .success(let track):
                self.notice = ""
                let changed = self.frame.track.key != track.key
                self.frame.track = track
                if changed {
                    self.artworkTask?.cancel(); self.requestedArtwork = ""
                    self.transitionStart = nil; self.frame.previousCover = nil; self.frame.transitionProgress = 1
                    if track.artworkURL.isEmpty { self.setCover(nil) }
                }
                if !track.artworkURL.isEmpty && track.artworkURL != self.requestedArtwork {
                    self.loadCover(track.artworkURL, key: track.key, token: token)
                }
                self.refreshAudio()
            case .failure(let error):
                if case .automationDenied = error { self.automationBlocked = true }
                self.notice = error.message
                self.frame.track = TrackInfo()
                self.frame.cover = nil; self.target = .fallback
                self.artworkTask?.cancel(); self.requestedArtwork = ""
                self.refreshAudio()
            }
        }
    }

    private func loadCover(_ address: String, key: String, token: Int) {
        guard let url = URL(string: address), url.scheme?.lowercased() == "https",
              let host = url.host?.lowercased(), host == "i.scdn.co" || host.hasSuffix(".spotifycdn.com") else {
            setCover(nil); return
        }
        requestedArtwork = address
        artworkTask?.cancel()
        var request = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 8)
        request.httpMethod = "GET"
        artworkTask = URLSession.shared.dataTask(with: request) { [weak self] data, _, _ in
            DispatchQueue.main.async {
                guard let self = self, token == self.generation, key == self.frame.track.key,
                      address == self.requestedArtwork, !self.preview else { return }
                if let data = data, data.count < 8_000_000, let image = NSImage(data: data) {
                    self.setCover(image)
                } else { self.setCover(nil) }
            }
        }
        artworkTask?.resume()
    }

    private func setCover(_ image: NSImage?) {
        let old = frame.cover
        frame.cover = image
        target = Palette.from(image)
        if let old = old, image != nil, settings.transition.effects.contains(where: { $0.enabled }) {
            frame.previousCover = old
            previousPalette = frame.palette
            frame.transitionProgress = 0
            transitionStart = Date()
        } else {
            transitionStart = nil; frame.transitionProgress = 1; frame.previousCover = nil
        }
    }

    func connect() {
        guard !demoOnly else { return }
        generation += 1
        preview = false; automationBlocked = false
        artworkTask?.cancel(); requestedArtwork = ""
        frame = WidgetFrame(); target = .fallback; transitionStart = nil
        notice = ""
        poll()
    }

    func showPreview(warm: Bool) {
        generation += 1; preview = true; self.warm = warm; automationBlocked = false
        artworkTask?.cancel(); requestedArtwork = ""
        notice = ""
        frame.track = TrackInfo(title: warm ? "Afterglow" : "Undertow", artist: warm ? "June Vale" : "Finn Lane",
            album: "Ripple", duration: 230, position: 80, playing: true, artworkURL: "", id: warm ? "sample-warm" : "sample-cool")
        setCover(SampleCovers.make(warm: warm))
        refreshAudio()
    }

    func command(_ action: PlaybackCommand) {
        if preview {
            switch action {
            case .toggle: frame.track.playing.toggle()
            case .next, .previous: showPreview(warm: !warm)
            case .seek(let value): frame.track.position = bounded(value, 0, frame.track.duration)
            }
            return
        }
        guard !sending else { return }
        sending = true
        spotify.command(action) { [weak self] error in
            guard let self = self else { return }
            self.sending = false
            if let error = error { self.notice = error.message }
            else { self.poll() }
        }
    }
}
