import Foundation

enum EffectKind: String, CaseIterable {
    case original = "Original ribbon"
    case wave = "Wave lines"
    case spectrum = "Spectrum"
    case glow = "Soft glow"
    case pulse = "Beat pulse"
    case particles = "Particles"
    case flash = "Soft flash"
    case crossfade = "Artwork crossfade"
    case slide = "Artwork slide"
    case dissolve = "Dissolve"
    case ripple = "Ripple sweep"
    case accent = "Accent morph"

    static let visual: [Self] = [.original, .wave, .spectrum, .glow, .pulse, .particles, .flash]
    static let transition: [Self] = [.crossfade, .slide, .dissolve, .ripple, .accent, .glow, .particles, .flash]
    var artwork: Bool { [.crossfade, .slide, .dissolve, .accent].contains(self) }
    var hasCount: Bool { [.original, .wave, .spectrum, .particles, .ripple].contains(self) }
}

func bounded(_ value: Double, _ minimum: Double = 0, _ maximum: Double = 1, fallback: Double = 0) -> Double {
    value.isFinite ? min(maximum, max(minimum, value)) : fallback
}

struct Effect: Identifiable {
    var id = UUID()
    var kind: EffectKind
    var enabled = true
    var count = 5
    var strength = 0.55
    var speed = 1.0
    var opacity = 0.65
    var thickness = 2.0

    mutating func normalize() {
        count = min(24, max(1, count))
        strength = bounded(strength, fallback: 0.55)
        speed = bounded(speed, 0.25, 2, fallback: 1)
        opacity = bounded(opacity, fallback: 0.65)
        thickness = bounded(thickness, 0.5, 6, fallback: 2)
    }
}

enum Easing: String, CaseIterable {
    case linear = "Linear"
    case easeInOut = "Ease in out"
    case easeOut = "Ease out"
    func apply(_ value: Double) -> Double {
        let t = bounded(value)
        switch self {
        case .linear: return t
        case .easeInOut: return t * t * (3 - 2 * t)
        case .easeOut: return 1 - (1 - t) * (1 - t)
        }
    }
}

struct AnimationTemplate: Identifiable {
    var id = UUID()
    var name: String
    var reactive = false
    var duration = 0.8
    var easing = Easing.easeInOut
    var effects: [Effect]

    init(name: String, reactive: Bool = false, effects: [EffectKind]) {
        self.name = name
        self.reactive = reactive
        self.effects = effects.map { Effect(kind: $0) }
    }

    mutating func normalize(transition: Bool) {
        name = String(name.trimmingCharacters(in: .whitespacesAndNewlines).prefix(40))
        if name.isEmpty { name = "Custom" }
        duration = bounded(duration, 0.15, 3, fallback: 0.8)
        let allowed = transition ? EffectKind.transition : EffectKind.visual
        effects = Array(effects.filter { allowed.contains($0.kind) }.prefix(12))
        for index in effects.indices { effects[index].normalize() }
        if transition { reactive = false }
    }

    func distinctCopy() -> Self {
        var next = self
        next.id = UUID()
        for index in next.effects.indices { next.effects[index].id = UUID() }
        return next
    }

    static func presets(transition: Bool) -> [Self] {
        if transition {
            return [
                .init(name: "Original", effects: []),
                .init(name: "Crossfade", effects: [.crossfade, .accent]),
                .init(name: "Slide", effects: [.slide, .accent]),
                .init(name: "Ripple", effects: [.crossfade, .ripple, .accent]),
                .init(name: "Dissolve", effects: [.dissolve, .accent])
            ]
        }
        return [
            .init(name: "Original", effects: [.original]),
            .init(name: "Wave", effects: [.wave, .glow]),
            .init(name: "Spectrum", reactive: true, effects: [.spectrum, .glow]),
            .init(name: "Pulse", reactive: true, effects: [.wave, .pulse]),
            .init(name: "Minimal", effects: []),
            .init(name: "Particles", effects: [.wave, .particles])
        ]
    }
}

struct StudioSettings {
    var visual = AnimationTemplate.presets(transition: false)[0]
    var transition = AnimationTemplate.presets(transition: true)[0]
    var visualTemplates: [AnimationTemplate] = []
    var transitionTemplates: [AnimationTemplate] = []
    var lowPower = false

    mutating func normalize() {
        visual.normalize(transition: false)
        transition.normalize(transition: true)
        visualTemplates = Array(visualTemplates.prefix(40))
        transitionTemplates = Array(transitionTemplates.prefix(40))
        for index in visualTemplates.indices { visualTemplates[index].normalize(transition: false) }
        for index in transitionTemplates.indices { transitionTemplates[index].normalize(transition: true) }
    }

    static func combineFlash(_ current: Double, _ next: Double) -> Double {
        max(bounded(current, 0, 0.10), bounded(next, 0, 0.10))
    }
}

// XML field names intentionally match Windows Studio's studio.xml. No audio or history is stored.
enum SettingsStorage {
    static var location: URL {
        FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Ripple", isDirectory: true).appendingPathComponent("studio.xml")
    }

    static func load(from url: URL = location) -> StudioSettings {
        guard let data = try? Data(contentsOf: url), data.count <= 262144,
              let settings = try? decode(data) else { return StudioSettings() }
        return settings
    }

    static func save(_ value: StudioSettings, to url: URL = location) throws {
        var safe = value
        safe.normalize()
        let root = XMLElement(name: "StudioSettings")
        root.addChild(templateNode(safe.visual, name: "Visual"))
        root.addChild(templateNode(safe.transition, name: "Transition"))
        let visuals = XMLElement(name: "VisualTemplates")
        safe.visualTemplates.forEach { visuals.addChild(templateNode($0, name: "AnimationTemplate")) }
        root.addChild(visuals)
        let transitions = XMLElement(name: "TransitionTemplates")
        safe.transitionTemplates.forEach { transitions.addChild(templateNode($0, name: "AnimationTemplate")) }
        root.addChild(transitions)
        root.addChild(XMLElement(name: "LowPower", stringValue: String(safe.lowPower)))
        let document = XMLDocument(rootElement: root)
        document.characterEncoding = "UTF-8"
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try document.xmlData(options: [.nodePrettyPrint]).write(to: url, options: [.atomic])
    }

    static func decode(_ data: Data) throws -> StudioSettings {
        guard data.count <= 262144,
              let text = String(data: data, encoding: .utf8),
              !text.uppercased().contains("<!DOCTYPE"), !text.uppercased().contains("<!ENTITY") else {
            throw CocoaError(.fileReadCorruptFile)
        }
        let doc = try XMLDocument(data: data, options: [.nodeLoadExternalEntitiesNever])
        guard let root = doc.rootElement(), root.name == "StudioSettings" else { throw CocoaError(.fileReadCorruptFile) }
        var result = StudioSettings()
        if let n = root.elements(forName: "Visual").first { result.visual = readTemplate(n) }
        if let n = root.elements(forName: "Transition").first { result.transition = readTemplate(n) }
        result.lowPower = string(root, "LowPower") == "true"
        result.visualTemplates = root.elements(forName: "VisualTemplates").first?.elements(forName: "AnimationTemplate").prefix(40).map(readTemplate) ?? []
        result.transitionTemplates = root.elements(forName: "TransitionTemplates").first?.elements(forName: "AnimationTemplate").prefix(40).map(readTemplate) ?? []
        result.normalize()
        return result
    }

    private static func string(_ parent: XMLElement, _ key: String) -> String? {
        parent.elements(forName: key).first?.stringValue
    }

    private static func readTemplate(_ node: XMLElement) -> AnimationTemplate {
        var result = AnimationTemplate(name: string(node, "Name") ?? "Custom", reactive: string(node, "Reactive") == "true", effects: [])
        result.duration = Double(string(node, "Duration") ?? "") ?? 0.8
        result.easing = Easing(rawValue: string(node, "Easing") ?? "") ?? .easeInOut
        result.effects = node.elements(forName: "Effects").first?.elements(forName: "Effect").prefix(12).compactMap { n in
            guard let kind = EffectKind(rawValue: string(n, "Kind") ?? "") else { return nil }
            var e = Effect(kind: kind)
            e.enabled = string(n, "Enabled") != "false"
            e.count = Int(string(n, "Count") ?? "") ?? 5
            e.strength = Double(string(n, "Strength") ?? "") ?? 0.55
            e.speed = Double(string(n, "Speed") ?? "") ?? 1
            e.opacity = Double(string(n, "Opacity") ?? "") ?? 0.65
            e.thickness = Double(string(n, "Thickness") ?? "") ?? 2
            e.normalize()
            return e
        } ?? []
        return result
    }

    private static func templateNode(_ value: AnimationTemplate, name: String) -> XMLElement {
        let n = XMLElement(name: name)
        func add(_ key: String, _ value: String) { n.addChild(XMLElement(name: key, stringValue: value)) }
        add("Name", value.name)
        add("Reactive", String(value.reactive))
        add("Duration", String(value.duration))
        add("Easing", value.easing.rawValue)
        let effects = XMLElement(name: "Effects")
        for effect in value.effects {
            let e = XMLElement(name: "Effect")
            let properties: [(String, String)] = [
                ("Kind", effect.kind.rawValue), ("Enabled", String(effect.enabled)), ("Count", String(effect.count)),
                ("Strength", String(effect.strength)), ("Speed", String(effect.speed)),
                ("Opacity", String(effect.opacity)), ("Thickness", String(effect.thickness))
            ]
            for (key, value) in properties { e.addChild(XMLElement(name: key, stringValue: value)) }
            effects.addChild(e)
        }
        n.addChild(effects)
        return n
    }
}
