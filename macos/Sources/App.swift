import AppKit
import SwiftUI
import ServiceManagement

final class FloatingPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
}

final class RippleAppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private let demoOnly: Bool
    private let smokeDirectory: URL?
    private let store: RippleStore
    private var panel: FloatingPanel?
    private var studio: NSWindow?
    private var statusItem: NSStatusItem?
    private var topmost = true
    private var scale = 1.0

    init(demoOnly: Bool, smokeDirectory: URL?) {
        self.demoOnly = demoOnly; self.smokeDirectory = smokeDirectory
        store = RippleStore(demoOnly: demoOnly)
        super.init()
        if !demoOnly {
            let prefs = UserDefaults.standard
            if prefs.object(forKey:"RippleTopmost") != nil { topmost = prefs.bool(forKey:"RippleTopmost") }
            let saved = prefs.double(forKey:"RippleScale")
            if [0.8,1,1.25,1.5].contains(saved) { scale=saved }
        }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        showWidget()
        buildStatusMenu()
        store.start()
        if let directory = smokeDirectory {
            showStudio(nil)
            DispatchQueue.main.asyncAfter(deadline:.now()+2) { [weak self] in self?.finishSmoke(directory) }
        }
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    func applicationWillTerminate(_ notification: Notification) { store.stop() }

    private func showWidget() {
        let size=NSSize(width:460*scale,height:160*scale)
        let window=FloatingPanel(contentRect:NSRect(origin:.zero,size:size),
            styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
        window.title="Ripple"
        window.isOpaque=false; window.backgroundColor = .clear; window.hasShadow=true
        window.isFloatingPanel=true; window.hidesOnDeactivate=false; window.becomesKeyOnlyIfNeeded=true
        window.level=topmost ? .floating:.normal
        window.collectionBehavior=[.canJoinAllSpaces,.fullScreenAuxiliary,.ignoresCycle]
        window.isReleasedWhenClosed=false
        window.contentView=NSHostingView(rootView:LiveWidget(store:store,delegate:self).preferredColorScheme(.dark))
        panel=window
        if !demoOnly {
            window.setFrameAutosaveName("RippleWidget")
            if !window.setFrameUsingName("RippleWidget") { window.center() }
            window.setContentSize(size)
        } else { window.center() }
        makeVisibleOnScreen(window)
        window.orderFrontRegardless()
        store.setVisible(true)
    }

    private func makeVisibleOnScreen(_ window:NSWindow) {
        let frame=window.frame
        let screen=NSScreen.screens.first { $0.visibleFrame.intersects(frame) } ?? NSScreen.main
        guard let area=screen?.visibleFrame else{return}
        let x=max(area.minX,min(area.maxX-frame.width,frame.minX))
        let y=max(area.minY,min(area.maxY-frame.height,frame.minY))
        window.setFrameOrigin(NSPoint(x:x,y:y))
    }

    private func buildStatusMenu() {
        if statusItem==nil { statusItem=NSStatusBar.system.statusItem(withLength:NSStatusItem.squareLength) }
        statusItem?.button?.image=NSImage(systemSymbolName:"waveform.path",accessibilityDescription:"Ripple")
        let menu=NSMenu()
        func add(_ title:String,_ action:Selector)->NSMenuItem{
            let item=NSMenuItem(title:title,action:action,keyEquivalent:"");item.target=self; menu.addItem(item);return item
        }
        _=add(panel?.isVisible==true ? "Hide Ripple":"Show Ripple",#selector(toggleWidget(_:)))
        _=add("Ripple Studio…",#selector(showStudio(_:)))
        menu.addItem(.separator())
        _=add("Connect to Spotify",#selector(connect(_:)))
        _=add("Preview warm palette",#selector(previewWarm(_:)))
        _=add("Preview cool palette",#selector(previewCool(_:)))
        menu.addItem(.separator())
        let pin=add("Always on top",#selector(toggleTop(_:)));pin.state=topmost ? .on:.off
        let sizeMenu=NSMenu()
        for value in [80,100,125,150]{
            let item=NSMenuItem(title:"\(value)%",action:#selector(setScale(_:)),keyEquivalent:"")
            item.target=self;item.tag=value;item.state=abs(Double(value)/100-scale)<0.001 ? .on:.off
            sizeMenu.addItem(item)
        }
        let sizeItem=NSMenuItem(title:"Widget size",action:nil,keyEquivalent:"");sizeItem.submenu=sizeMenu;menu.addItem(sizeItem)
        if !demoOnly {
            let login=add("Launch at login",#selector(toggleLogin(_:)));login.state=SMAppService.mainApp.status == .enabled ? .on:.off
        }
        menu.addItem(.separator())
        _=add("Quit Ripple",#selector(quit(_:)))
        statusItem?.menu=menu
    }

    @objc func toggleWidget(_ sender:Any?) {
        guard let panel=panel else{return}
        if panel.isVisible{panel.orderOut(nil);store.setVisible(false)}
        else{makeVisibleOnScreen(panel);panel.orderFrontRegardless();store.setVisible(true)}
        buildStatusMenu()
    }
    @objc func connect(_ sender:Any?){store.connect()}
    @objc func previewWarm(_ sender:Any?){store.showPreview(warm:true)}
    @objc func previewCool(_ sender:Any?){store.showPreview(warm:false)}
    @objc func toggleTop(_ sender:Any?){
        topmost.toggle();panel?.level=topmost ? .floating:.normal
        if !demoOnly{UserDefaults.standard.set(topmost,forKey:"RippleTopmost")};buildStatusMenu()
    }
    @objc func setScale(_ sender:NSMenuItem){
        scale=Double(sender.tag)/100
        panel?.setContentSize(NSSize(width:460*scale,height:160*scale))
        if let panel=panel{makeVisibleOnScreen(panel)}
        if !demoOnly{UserDefaults.standard.set(scale,forKey:"RippleScale")};buildStatusMenu()
    }

    @objc func showStudio(_ sender:Any?){
        NSApp.setActivationPolicy(.regular)
        if let studio=studio{
            studio.makeKeyAndOrderFront(nil);NSApp.activate(ignoringOtherApps:true);return
        }
        let window=NSWindow(contentRect:NSRect(x:0,y:0,width:1130,height:735),
            styleMask:[.titled,.closable,.miniaturizable,.resizable],backing:.buffered,defer:false)
        window.title="Ripple Studio";window.minSize=NSSize(width:960,height:680)
        window.backgroundColor=NSColor(calibratedRed:0.063,green:0.09,blue:0.13,alpha:1)
        window.appearance=NSAppearance(named:.darkAqua)
        window.isReleasedWhenClosed=false;window.delegate=self
        window.contentView=NSHostingView(rootView:StudioView(store:store))
        window.center();studio=window
        window.makeKeyAndOrderFront(nil);NSApp.activate(ignoringOtherApps:true)
    }

    func windowWillClose(_ notification: Notification) {
        if let closed=notification.object as? NSWindow, closed === studio {
            studio=nil
            NSApp.setActivationPolicy(.accessory)
        }
    }

    @objc func toggleLogin(_ sender:Any?){
        do {
            if SMAppService.mainApp.status == .enabled { try SMAppService.mainApp.unregister() }
            else { try SMAppService.mainApp.register() }
        } catch {
            let alert=NSAlert();alert.messageText="Could not change login item"
            alert.informativeText="Move Ripple.app to Applications and check System Settings → General → Login Items. "+error.localizedDescription
            alert.runModal()
        }
        buildStatusMenu()
    }
    @objc func quit(_ sender:Any?){NSApp.terminate(nil)}

    private func finishSmoke(_ directory:URL){
        // No Spotify, permission or capture requests in the automated demo-only launch test.
        let ok=panel?.isVisible==true && studio?.isVisible==true && panel?.collectionBehavior.contains(.ignoresCycle)==true
        do {
            try FileManager.default.createDirectory(at:directory,withIntermediateDirectories:true)
            if let view=studio?.contentView, let rep=view.bitmapImageRepForCachingDisplay(in:view.bounds){
                view.layoutSubtreeIfNeeded();view.cacheDisplay(in:view.bounds,to:rep)
                if let data=rep.representation(using:.png,properties:[:]){try data.write(to:directory.appendingPathComponent("MacStudio.png"))}
            }
            try (ok ? "PASS: floating widget and Studio visible\n":"FAIL: widget or Studio not visible\n")
                .write(to:directory.appendingPathComponent("smoke-result.txt"),atomically:true,encoding:.utf8)
        }catch{NSLog("Ripple smoke test: %@",error.localizedDescription)}
        NSApp.terminate(nil)
    }
}

private struct LiveWidget: View {
    @ObservedObject var store:RippleStore
    weak var delegate:RippleAppDelegate?
    var body:some View {
        WidgetSurface(frame:store.frame,settings:store.settings,command:{store.command($0)},menu:{
            AnyView(Menu {
                Button("Ripple Studio…"){delegate?.showStudio(nil)}
                Button("Connect to Spotify"){delegate?.connect(nil)}
                Button("Preview warm palette"){delegate?.previewWarm(nil)}
                Button("Preview cool palette"){delegate?.previewCool(nil)}
                Divider()
                Button("Always on top"){delegate?.toggleTop(nil)}
                Button("Hide Ripple"){delegate?.toggleWidget(nil)}
                Button("Quit"){delegate?.quit(nil)}
            }label:{Image(systemName:"ellipsis").foregroundStyle(store.frame.palette.text.color).frame(width:26,height:24)}
                .menuStyle(.borderlessButton).menuIndicator(.hidden))
        },draggable:true)
        .overlay(alignment:.bottomLeading){
            if !store.notice.isEmpty{
                Text(store.notice).font(.system(size:10)).lineLimit(1).padding(5)
                    .background(.black.opacity(0.75),in:Capsule()).foregroundStyle(.white).padding(5).allowsHitTesting(false)
            }
        }
    }
}

@main
struct RippleMain {
    static func main() {
        let args=CommandLine.arguments
        let smokeIndex=args.firstIndex(of:"--smoke-test")
        let smokeURL=smokeIndex.flatMap { $0+1<args.count ? URL(fileURLWithPath:args[$0+1],isDirectory:true):nil }
        let demo=args.contains("--preview-only") || smokeURL != nil
        let app=NSApplication.shared
        let delegate=RippleAppDelegate(demoOnly:demo,smokeDirectory:smokeURL)
        app.delegate=delegate
        app.run()
        withExtendedLifetime(delegate){}
    }
}
