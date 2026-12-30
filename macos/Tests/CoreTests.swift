import Foundation

@main
struct CoreTests {
    static func require(_ value: Bool,_ message:String) {
        if !value { fatalError(message) }
    }
    static func main() throws {
        var settings=StudioSettings()
        require(!settings.visual.reactive && settings.visual.effects.first?.kind == .original,"Original defaults")
        require(settings.transition.effects.isEmpty,"No custom transition by default")
        settings.visual=AnimationTemplate.presets(transition:false).first{$0.name=="Pulse"}!
        settings.visual.effects[0].count=99
        settings.visual.effects[0].opacity=Double.nan
        settings.visual.effects.append(Effect(kind:.slide))
        settings.visualTemplates.append(settings.visual.distinctCopy())
        settings.transition=AnimationTemplate.presets(transition:true).first{$0.name=="Ripple"}!
        settings.lowPower=true
        settings.normalize()
        require(settings.visual.effects.count==2 && settings.visual.effects[0].count==24,"Bound and filter effect kinds")
        require(settings.visual.effects[0].opacity==0.65,"Reject invalid numeric input")
        let folder=FileManager.default.temporaryDirectory.appendingPathComponent("RippleTests-"+UUID().uuidString)
        let url=folder.appendingPathComponent("studio.xml")
        defer{try? FileManager.default.removeItem(at:folder)}
        try SettingsStorage.save(settings,to:url)
        let restored=SettingsStorage.load(from:url)
        require(restored.visual.name=="Pulse" && restored.visual.reactive && restored.lowPower,"Settings round trip")
        require(restored.transition.name=="Ripple" && restored.visualTemplates.count==1,"Template round trip")
        require(restored.visual.effects.map(\.kind)==settings.visual.effects.map(\.kind),"Layer ordering")
        let windowsXML="""
        <?xml version="1.0" encoding="UTF-8"?>
        <StudioSettings xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
          <Visual><Name>Windows test</Name><Reactive>true</Reactive><Duration>0.8</Duration><Easing>Ease in out</Easing>
          <Effects><Effect><Kind>Wave lines</Kind><Enabled>true</Enabled><Count>8</Count><Strength>0.9</Strength><Speed>1</Speed><Opacity>0.65</Opacity><Thickness>2</Thickness></Effect></Effects></Visual>
          <LowPower>true</LowPower>
        </StudioSettings>
        """
        let compatible=try SettingsStorage.decode(Data(windowsXML.utf8))
        require(compatible.visual.name=="Windows test" && compatible.visual.effects.first?.count==8 && compatible.lowPower,"Read Windows XML schema")
        do {
            _=try SettingsStorage.decode(Data("<!DOCTYPE StudioSettings SYSTEM 'file:///etc/passwd'><StudioSettings/>".utf8))
            fatalError("External entities accepted")
        }catch{}
        var flash=0.0
        for _ in 0..<24{flash=StudioSettings.combineFlash(flash,0.2)}
        require(flash==0.10,"Aggregate flash cap")
        require(Easing.easeInOut.apply(0)==0 && Easing.easeOut.apply(1)==1,"Easing endpoints")

        for rate in [44100.0,48000.0,96000.0] {
            for frequency in [100.0,1000.0,6000.0] {
                let analyzer=AudioAnalyzer()
                for i in 0..<2048{analyzer.add(0.45*sin(2*Double.pi*frequency*Double(i)/rate))}
                let frame=analyzer.analyze(sampleRate:rate)
                let index=frame.bands.firstIndex(of:frame.bands.max()!)!
                let expected=min(11,Int(12*log(frequency/35)/log(16000/35.0)))
                require(abs(index-expected)<=1,"FFT band location")
                require(frame.bands.allSatisfy{(0...1).contains($0)},"Bounded bands")
            }
        }
        for amplitude in [0.008,0.55] {
            let analyzer=AudioAnalyzer()
            func frame(_ value:Double)->AudioFrame{
                for i in 0..<2048{analyzer.add(value*sin(2*Double.pi*94*Double(i)/48000))}
                return analyzer.analyze(sampleRate:48000)
            }
            for _ in 0..<6{_=frame(0)}
            let hit=frame(amplitude).beat
            for _ in 0..<40{_=frame(amplitude)}
            let steady=frame(amplitude).beat
            require(hit>0.8 && steady<hit*0.45,"Beat onset and adaptive baseline")
            for _ in 0..<10{_=frame(0)}
            require(frame(0).beat<0.05 && frame(amplitude).beat>0.7,"Beat decay and repeat")
            print("Beat \(amplitude): onset \(hit), steady \(steady)")
        }
        let silence=AudioAnalyzer()
        for _ in 0..<2048{silence.add(0)}
        let empty=silence.analyze(sampleRate:48000)
        require(empty.beat==0 && empty.level==0 && empty.bands.allSatisfy{$0==0},"Silence")
        print("PASS: Mac settings, Windows XML compatibility, effect bounds, flash cap, FFT, quiet/loud beat response.")
    }
}
