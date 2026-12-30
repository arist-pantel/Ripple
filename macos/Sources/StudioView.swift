import AppKit
import SwiftUI

enum StudioInk {
    static let background = Color(red:0.063,green:0.09,blue:0.13)
    static let card = Color(red:0.102,green:0.145,blue:0.196)
    static let raised = Color(red:0.14,green:0.23,blue:0.30)
    static let border = Color(red:0.19,green:0.255,blue:0.325)
    static let accent = Color(red:0.467,green:0.863,blue:0.922)
    static let text = Color(red:0.945,green:0.965,blue:0.98)
    static let muted = Color(red:0.65,green:0.71,blue:0.77)
}

struct StudioButtonStyle: ButtonStyle {
    var primary = false
    var selected = false
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 12, weight: primary || selected ? .semibold : .medium))
            .foregroundStyle(primary ? StudioInk.background : StudioInk.text)
            .padding(.horizontal,12).padding(.vertical,8)
            .background(primary ? StudioInk.accent : selected ? StudioInk.raised : StudioInk.background,in:RoundedRectangle(cornerRadius:8))
            .overlay(RoundedRectangle(cornerRadius:8).stroke(selected || primary ? StudioInk.accent : StudioInk.border,lineWidth:1))
            .opacity(configuration.isPressed ? 0.7 : 1)
    }
}

struct StudioView: View {
    private let store: RippleStore
    @State private var draft: StudioSettings
    @State private var transitions = false
    @State private var selected: UUID?
    @State private var playing = true
    @State private var warm = true
    @State private var previewStart = Date()
    @State private var pausedPhase = 0.0
    @State private var transitionStart = Date.distantPast
    @State private var status = "Changes are previewed here until you apply."
    @State private var dirty = false
    @State private var addKind = EffectKind.original
    @State private var showSave = false
    @State private var saveName = ""
    @State private var showConsent = false
    @State private var showRemove = false
    @State private var removeID: UUID?
    @State private var saveError = ""

    private let warmCover: NSImage
    private let coolCover: NSImage
    private let warmPalette: Palette
    private let coolPalette: Palette

    init(store: RippleStore) {
        self.store = store
        _draft = State(initialValue:store.settings)
        let warm = SampleCovers.make(warm:true), cool = SampleCovers.make(warm:false)
        warmCover = warm; coolCover = cool; warmPalette = Palette.from(warm); coolPalette = Palette.from(cool)
    }

    private var current: AnimationTemplate { transitions ? draft.transition : draft.visual }
    private var saved: [AnimationTemplate] { transitions ? draft.transitionTemplates : draft.visualTemplates }
    private var kinds: [EffectKind] { transitions ? EffectKind.transition : EffectKind.visual }

    var body: some View {
        VStack(spacing:16) {
            header
            HStack(alignment:.top,spacing:10) {
                panel { library }.frame(width:215)
                panel { center }.frame(minWidth:280,maxWidth:.infinity)
                panel { rack }.frame(width:320)
            }
            .frame(maxHeight:.infinity)
            footer
        }
        .padding(20)
        .background(StudioInk.background)
        .foregroundStyle(StudioInk.text)
        .preferredColorScheme(.dark)
        .frame(minWidth:920,minHeight:625)
        .sheet(isPresented:$showSave) { saveSheet }
        .alert("Enable audio-reactive effects?",isPresented:$showConsent) {
            Button("Use procedural",role:.cancel) { draft.visual.reactive=false; apply() }
            Button("Enable") { apply() }
        } message: {
            Text("Ripple analyses outgoing system audio only while enabled, Spotify plays and the widget is visible. Other apps can influence the effects. No microphone, recordings or uploads. macOS will request permission separately.")
        }
        .alert("Remove saved template?",isPresented:$showRemove) {
            Button("Cancel",role:.cancel) {}
            Button("Remove",role:.destructive) {
                if transitions { draft.transitionTemplates.removeAll { $0.id == removeID } }
                else { draft.visualTemplates.removeAll { $0.id == removeID } }
                changed()
            }
        }
    }

    private var header: some View {
        HStack(spacing:12) {
            Image(systemName:"waveform.path").font(.system(size:22,weight:.semibold))
                .foregroundStyle(StudioInk.accent).frame(width:44,height:44)
                .background(StudioInk.raised,in:RoundedRectangle(cornerRadius:12))
            VStack(alignment:.leading,spacing:3) {
                Text("Ripple Studio").font(.system(size:25,weight:.semibold))
                Text("Make every beat yours").font(.system(size:12)).foregroundStyle(StudioInk.muted)
            }
            Spacer()
            Button("Visualiser") { switchTab(false) }.buttonStyle(StudioButtonStyle(selected:!transitions))
            Button("Track transitions") { switchTab(true) }.buttonStyle(StudioButtonStyle(selected:transitions))
        }
    }

    private var footer: some View {
        HStack(spacing:10) {
            Text(status).font(.system(size:12)).foregroundStyle(dirty ? StudioInk.accent : StudioInk.muted).lineLimit(2)
            Spacer()
            Button("Reset tab") { choose(AnimationTemplate.presets(transition:transitions)[0]) }.buttonStyle(StudioButtonStyle())
            Button("Save template") {
                saveName = String((current.name=="Original" ? "My template" : current.name+" custom").prefix(40))
                saveError=""; showSave=true
            }.buttonStyle(StudioButtonStyle())
            Button("Apply to Ripple") {
                if draft.visual.reactive && !store.settings.visual.reactive { showConsent=true } else { apply() }
            }.buttonStyle(StudioButtonStyle(primary:true))
        }
    }

    private func panel<Content:View>(@ViewBuilder content: () -> Content) -> some View {
        content().padding(13).frame(maxHeight:.infinity,alignment:.topLeading)
            .background(StudioInk.card,in:RoundedRectangle(cornerRadius:13))
            .overlay(RoundedRectangle(cornerRadius:13).stroke(StudioInk.border,lineWidth:1))
    }

    private func heading(_ title: String, _ detail: String) -> some View {
        VStack(alignment:.leading,spacing:5) {
            Text(title).font(.system(size:17,weight:.semibold))
            Text(detail).font(.system(size:11)).foregroundStyle(StudioInk.muted)
        }.padding(.bottom,5)
    }

    private var library: some View {
        VStack(alignment:.leading,spacing:9) {
            heading("Preset library","Choose a starting style.")
            ScrollView {
                VStack(spacing:9) {
                    ForEach(AnimationTemplate.presets(transition:transitions),id:\.name) { t in
                        presetCard(t,custom:false)
                    }
                    if !saved.isEmpty {
                        Text("MY TEMPLATES").font(.system(size:10,weight:.semibold)).foregroundStyle(StudioInk.muted)
                            .frame(maxWidth:.infinity,alignment:.leading).padding(.top,8)
                        ForEach(saved) { t in presetCard(t,custom:true) }
                    }
                }.padding(.trailing,2)
            }
        }
    }

    private func presetCard(_ t: AnimationTemplate, custom: Bool) -> some View {
        var previewSettings = StudioSettings()
        if transitions { previewSettings.transition=t } else { previewSettings.visual=t }
        var sample = WidgetFrame(track:TrackInfo(title:t.name,artist:"Ripple",duration:100,position:35,playing:true),
            cover:coolCover,previousCover:warmCover,palette:.fallback,phase:2,transitionProgress:transitions ? 0.5 : 1,audio:.demo(2))
        sample.palette = Palette.fallback
        return Button { choose(t) } label: {
            VStack(alignment:.leading,spacing:6) {
                WidgetSurface(frame:sample,settings:previewSettings,command:nil,menu:nil).frame(height:52).allowsHitTesting(false)
                HStack {
                    Text(t.name).font(.system(size:13,weight:.semibold)).lineLimit(1)
                    Spacer()
                    if custom { Color.clear.frame(width:24,height:14) }
                }
                Text("\(t.effects.count) layers"+(t.reactive ? " • Audio reactive":"")).font(.system(size:11)).foregroundStyle(StudioInk.muted)
            }.padding(9).frame(maxWidth:.infinity,alignment:.leading)
                .background(current.name==t.name ? StudioInk.raised : StudioInk.background,in:RoundedRectangle(cornerRadius:9))
                .overlay(RoundedRectangle(cornerRadius:9).stroke(current.name==t.name ? StudioInk.accent : StudioInk.border,lineWidth:1))
        }.buttonStyle(.plain)
            .overlay(alignment:.bottomTrailing) {
                if custom {
                    Button { removeID=t.id; showRemove=true } label: { Image(systemName:"trash").font(.system(size:11)).padding(9) }
                        .buttonStyle(.plain).help("Remove saved template")
                }
            }
    }

    private var center: some View {
        VStack(alignment:.leading,spacing:10) {
            heading("Live preview","Synthetic preview • no audio capture")
            TimelineView(.periodic(from:.now,by:draft.lowPower ? 0.08 : 0.04)) { time in
                let t = bounded(time.date.timeIntervalSince(transitionStart)/currentTransitionDuration)
                let phase = playing ? time.date.timeIntervalSince(previewStart)*0.8 : pausedPhase
                let cover = warm ? warmCover : coolCover
                let old = warm ? coolCover : warmCover
                let palette = (warm ? coolPalette : warmPalette).mixed(warm ? warmPalette : coolPalette,draft.transition.easing.apply(t))
                let previewFrame = WidgetFrame(track:TrackInfo(title:warm ? "Afterglow":"Undertow",artist:warm ? "June Vale":"Finn Lane",
                    duration:230,position:80,playing:playing),cover:cover,previousCover:old,palette:palette,
                    phase:phase,transitionProgress:t,audio:playing ? .demo(phase):.silent)
                VStack(spacing:8) {
                    WidgetSurface(frame:previewFrame,settings:draft,command:nil,menu:nil)
                        .padding(13).frame(maxHeight:.infinity)
                        .background(LinearGradient(colors:[StudioInk.background,StudioInk.raised],startPoint:.topLeading,endPoint:.bottomTrailing),
                                    in:RoundedRectangle(cornerRadius:14))
                    Text("Live widget audio: "+store.audioStatus).font(.system(size:11)).foregroundStyle(StudioInk.muted)
                }
            }.frame(maxHeight:.infinity)
            Button {
                if playing { pausedPhase=Date().timeIntervalSince(previewStart)*0.8 }
                else { previewStart=Date().addingTimeInterval(-pausedPhase/0.8) }
                playing.toggle()
            } label: { Text(playing ? "Pause preview":"Play preview").frame(maxWidth:.infinity) }
                .buttonStyle(StudioButtonStyle())
            Button {
                warm.toggle(); transitionStart=Date()
            } label: { Text("Preview track change").frame(maxWidth:.infinity) }
                .buttonStyle(StudioButtonStyle())
            Toggle("Low-performance mode",isOn:Binding(get:{draft.lowPower},set:{draft.lowPower=$0; changed()}))
                .toggleStyle(.switch).tint(StudioInk.accent).font(.system(size:12))
            if !transitions {
                Toggle("React to real system audio",isOn:Binding(get:{draft.visual.reactive},set:{draft.visual.reactive=$0;changed()}))
                    .toggleStyle(.switch).tint(StudioInk.accent).font(.system(size:12))
            }
            Text("Optional system-output analysis; no microphone, recordings or uploads. Preview always uses synthetic values.")
                .font(.system(size:10)).foregroundStyle(StudioInk.muted).fixedSize(horizontal:false,vertical:true)
        }
    }

    private var currentTransitionDuration: Double { draft.transition.duration }

    private var rack: some View {
        VStack(alignment:.leading,spacing:8) {
            heading("Effects rack","Toggle, reorder or remove layers.")
            ScrollView {
                VStack(alignment:.leading,spacing:8) {
                    ForEach(Array(current.effects.enumerated()),id:\.element.id) { index,e in
                        HStack(spacing:5) {
                            Toggle("",isOn:Binding(get:{effect(id:e.id)?.enabled ?? false},set:{value in updateEffect(e.id){$0.enabled=value}}))
                                .labelsHidden().toggleStyle(.switch).tint(StudioInk.accent).controlSize(.small)
                            Button {
                                selected=e.id
                            } label: {
                                Text(e.kind.rawValue).font(.system(size:12,weight:selected==e.id ? .semibold:.regular))
                                    .frame(maxWidth:.infinity,alignment:.leading).lineLimit(1)
                            }.buttonStyle(.plain)
                            icon("arrow.up", help:"Move up",disabled:index==0) { move(e.id,by:-1) }
                            icon("arrow.down",help:"Move down",disabled:index+1==current.effects.count) { move(e.id,by:1) }
                            icon("xmark",help:"Remove effect") { remove(e.id) }
                        }.padding(8)
                            .background(selected==e.id ? StudioInk.raised:StudioInk.background,in:RoundedRectangle(cornerRadius:9))
                            .overlay(RoundedRectangle(cornerRadius:9).stroke(selected==e.id ? StudioInk.accent:StudioInk.border,lineWidth:1))
                    }
                    HStack {
                        Picker("Effect",selection:$addKind) {
                            ForEach(kinds,id:\.self) { Text($0.rawValue).tag($0) }
                        }.labelsHidden().pickerStyle(.menu)
                        Button("+ Add") {
                            if current.effects.count>=12 { status="Maximum 12 layers.";return }
                            var next=current; let e=Effect(kind:addKind); next.effects.append(e); replaceCurrent(next); selected=e.id
                        }.buttonStyle(StudioButtonStyle()).disabled(current.effects.count>=12)
                    }.padding(.vertical,3)
                    if transitions {
                        Text("Transition timing").font(.system(size:15,weight:.semibold))
                        slider("Duration (seconds)",value:Binding(get:{draft.transition.duration},set:{draft.transition.duration=$0;changed()}),range:0.15...3,step:0.05)
                        Picker("Easing",selection:Binding(get:{draft.transition.easing},set:{draft.transition.easing=$0;changed()})) {
                            ForEach(Easing.allCases,id:\.self){Text($0.rawValue).tag($0)}
                        }.pickerStyle(.menu)
                    }
                    if let id=selected,let e=effect(id:id) {
                        Divider().overlay(StudioInk.border)
                        Text(e.kind.rawValue).font(.system(size:15,weight:.semibold))
                        if e.kind.artwork {
                            Text("Uses transition duration and easing above.").font(.system(size:11)).foregroundStyle(StudioInk.muted)
                        } else {
                            slider("Strength",value:parameter(id,\.strength),range:0...1,step:0.05)
                            slider("Opacity",value:parameter(id,\.opacity),range:0...1,step:0.05)
                            if e.kind.hasCount {
                                slider("Count",value:Binding(get:{Double(effect(id:id)?.count ?? 5)},set:{v in updateEffect(id){$0.count=Int(v.rounded())}}),range:1...24,step:1)
                                slider("Thickness",value:parameter(id,\.thickness),range:0.5...6,step:0.25)
                            }
                            if (!transitions && e.kind != .spectrum && !(e.kind == .pulse && draft.visual.reactive)) || e.kind == .particles {
                                slider("Speed",value:parameter(id,\.speed),range:0.25...2,step:0.05)
                            }
                            if e.kind == .flash { Text("Gentle accent pulse, bounded across both tabs.").font(.system(size:11)).foregroundStyle(StudioInk.muted) }
                        }
                    } else { Text("Select a layer to edit its settings.").font(.system(size:11)).foregroundStyle(StudioInk.muted) }
                }
            }
        }
    }

    private func slider(_ label:String,value:Binding<Double>,range:ClosedRange<Double>,step:Double) -> some View {
        VStack(alignment:.leading,spacing:2) {
            HStack { Text(label).foregroundStyle(StudioInk.muted); Spacer(); Text(value.wrappedValue.formatted(.number.precision(.fractionLength(0...2)))).foregroundStyle(StudioInk.accent) }
                .font(.system(size:11))
            Slider(value:value,in:range,step:step).tint(StudioInk.accent).accessibilityLabel(label)
        }.padding(.vertical,3)
    }
    private func icon(_ name:String,help:String,disabled:Bool=false,action:@escaping ()->Void)->some View {
        Button(action:action){Image(systemName:name).font(.system(size:10,weight:.semibold)).frame(width:23,height:25)}
            .buttonStyle(.plain).foregroundStyle(StudioInk.muted).disabled(disabled).help(help).accessibilityLabel(help)
    }
    private func switchTab(_ value:Bool) {
        transitions=value; selected=nil; addKind=value ? .crossfade:.original
        if value { warm.toggle(); transitionStart=Date() }
    }
    private func choose(_ template:AnimationTemplate) {
        replaceCurrent(template.distinctCopy());selected=nil
        if transitions {warm.toggle();transitionStart=Date()}
    }
    private func replaceCurrent(_ template:AnimationTemplate) {
        if transitions {draft.transition=template} else {draft.visual=template}; changed()
    }
    private func effect(id:UUID)->Effect? {current.effects.first{$0.id==id}}
    private func updateEffect(_ id:UUID, _ transform:(inout Effect)->Void){
        var next=current; guard let index=next.effects.firstIndex(where:{$0.id==id}) else{return}
        transform(&next.effects[index]);next.effects[index].normalize();replaceCurrent(next)
    }
    private func parameter(_ id:UUID,_ path:WritableKeyPath<Effect,Double>)->Binding<Double>{
        Binding(get:{effect(id:id)?[keyPath:path] ?? 0},set:{v in updateEffect(id){$0[keyPath:path]=v}})
    }
    private func move(_ id:UUID,by offset:Int){
        var next=current;guard let i=next.effects.firstIndex(where:{$0.id==id}), next.effects.indices.contains(i+offset) else{return}
        next.effects.swapAt(i,i+offset);replaceCurrent(next);selected=id
    }
    private func remove(_ id:UUID){
        var next=current;next.effects.removeAll{$0.id==id};replaceCurrent(next);if selected==id{selected=nil}
    }
    private func changed(){dirty=true;status="Unsaved changes • Apply to update the widget"}
    private func apply(){
        do{try store.apply(draft);dirty=false;status="Applied • Your settings are saved."}
        catch{status="Could not save settings: "+error.localizedDescription}
    }

    private var saveSheet: some View {
        VStack(alignment:.leading,spacing:13){
            Text("Name your template").font(.system(size:20,weight:.semibold))
            TextField("Template name",text:$saveName).textFieldStyle(.roundedBorder)
            if !saveError.isEmpty{Text(saveError).font(.system(size:11)).foregroundStyle(StudioInk.accent)}
            HStack{
                Spacer()
                Button("Cancel"){showSave=false}.buttonStyle(StudioButtonStyle())
                Button("Save"){
                    let name=String(saveName.trimmingCharacters(in:.whitespacesAndNewlines).prefix(40))
                    guard !name.isEmpty else{saveError="Enter a name.";return}
                    guard !AnimationTemplate.presets(transition:transitions).contains(where:{$0.name.caseInsensitiveCompare(name) == .orderedSame}) else{saveError="Choose a name distinct from built-in presets.";return}
                    guard !saved.contains(where:{$0.name.caseInsensitiveCompare(name) == .orderedSame}) else{saveError="A template with that name already exists.";return}
                    guard saved.count<40 else{saveError="Remove a saved template first.";return}
                    var next=current.distinctCopy();next.name=name
                    if transitions{draft.transitionTemplates.append(next);draft.transition.name=name}
                    else{draft.visualTemplates.append(next);draft.visual.name=name}
                    changed();status="Template saved in draft. Apply to keep it.";showSave=false
                }.buttonStyle(StudioButtonStyle(primary:true))
            }
        }.padding(22).frame(width:400).background(StudioInk.card)
    }
}
