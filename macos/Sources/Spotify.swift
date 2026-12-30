import AppKit
import Foundation

struct TrackInfo: Equatable {
    var title = "Waiting for Spotify"
    var artist = "Play a song in the desktop app"
    var album = ""
    var duration = 0.0
    var position = 0.0
    var playing = false
    var artworkURL = ""
    var id = ""

    var progress: Double { duration > 0 ? bounded(position / duration) : 0 }
    var key: String { id.isEmpty ? "\(title)|\(artist)|\(album)" : id }
}

enum PlaybackCommand {
    case toggle, previous, next, seek(Double)
}

enum SpotifyError: Error {
    case notRunning, automationDenied, unavailable(String)
    var message: String {
        switch self {
        case .notRunning: return "Open Spotify and play a song"
        case .automationDenied: return "Allow Ripple in System Settings → Privacy & Security → Automation"
        case .unavailable: return "Spotify unavailable • retrying"
        }
    }
}

// Use the installed Spotify application's AppleScript dictionary rather than a web API,
// and never launch a stopped application just by polling.
final class SpotifyController {
    private let queue = DispatchQueue(label: "Ripple.spotify.events", qos: .userInitiated)

    func poll(_ completion: @escaping (Result<TrackInfo, SpotifyError>) -> Void) {
        guard isSpotifyRunning else { completion(.failure(.notRunning)); return }
        queue.async {
            let source = """
            with timeout of 3 seconds
                tell application id "com.spotify.client"
                    if player state is stopped then return {"", "", "", 0, 0, "stopped", "", ""}
                    set currentSong to current track
                    set coverLink to ""
                    try
                        set coverLink to artwork url of currentSong
                    end try
                    set trackID to ""
                    try
                        set trackID to id of currentSong
                    end try
                    return {name of currentSong, artist of currentSong, album of currentSong, duration of currentSong, player position, (player state as text), coverLink, trackID}
                end tell
            end timeout
            """
            do {
                let value = try self.execute(source)
                var track = TrackInfo()
                if value.numberOfItems >= 8,
                   let name = value.atIndex(1)?.stringValue, !name.isEmpty {
                    track.title = name
                    track.artist = value.atIndex(2)?.stringValue ?? ""
                    track.album = value.atIndex(3)?.stringValue ?? ""
                    track.duration = max(0, Double(value.atIndex(4)?.int32Value ?? 0) / 1000)
                    track.position = max(0, value.atIndex(5)?.doubleValue ?? 0)
                    track.playing = value.atIndex(6)?.stringValue?.lowercased() == "playing"
                    track.artworkURL = value.atIndex(7)?.stringValue ?? ""
                    track.id = value.atIndex(8)?.stringValue ?? ""
                }
                DispatchQueue.main.async { completion(.success(track)) }
            } catch {
                DispatchQueue.main.async { completion(.failure((error as? SpotifyError) ?? .unavailable(error.localizedDescription))) }
            }
        }
    }

    func command(_ action: PlaybackCommand, completion: @escaping (SpotifyError?) -> Void) {
        guard isSpotifyRunning else { completion(.notRunning); return }
        let expression: String
        switch action {
        case .toggle: expression = "playpause"
        case .previous: expression = "previous track"
        case .next: expression = "next track"
        case .seek(let seconds):
            guard seconds.isFinite, seconds >= 0 else { completion(.unavailable("Invalid seek")); return }
            expression = "set player position to " + String(format: "%.3f", locale: Locale(identifier: "en_US_POSIX"), seconds)
        }
        queue.async {
            do {
                _ = try self.execute("with timeout of 3 seconds\ntell application id \"com.spotify.client\"\n" + expression + "\nend tell\nend timeout")
                DispatchQueue.main.async { completion(nil) }
            } catch {
                DispatchQueue.main.async { completion((error as? SpotifyError) ?? .unavailable(error.localizedDescription)) }
            }
        }
    }

    private var isSpotifyRunning: Bool {
        !NSRunningApplication.runningApplications(withBundleIdentifier: "com.spotify.client").isEmpty
    }

    private func execute(_ source: String) throws -> NSAppleEventDescriptor {
        var info: NSDictionary?
        guard let script = NSAppleScript(source: source) else { throw SpotifyError.unavailable("AppleScript could not compile") }
        guard let result = script.executeAndReturnError(&info) as NSAppleEventDescriptor? else {
            if (info?["NSAppleScriptErrorNumber"] as? NSNumber)?.intValue == -1743 { throw SpotifyError.automationDenied }
            throw SpotifyError.unavailable(info?["NSAppleScriptErrorMessage"] as? String ?? "AppleScript failed")
        }
        return result
    }
}
