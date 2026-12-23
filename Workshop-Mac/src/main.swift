import AppKit
import WebKit

// display language of the Mac: French, or English for everyone else
let french = Locale.preferredLanguages.first?.hasPrefix("fr") ?? false
func T(_ fr: String, _ en: String) -> String { french ? fr : en }
let title = T("Atelier Demeo Mods", "Demeo Mods Workshop")

// the page lives inside the app; "workshop" is a scheme that only this window knows
let origin = "workshop://app/"
let csp = "default-src 'self' 'unsafe-inline' data: blob:" // nothing can leave the app

final class App: NSObject, NSApplicationDelegate, WKURLSchemeHandler, WKScriptMessageHandler, WKNavigationDelegate, WKUIDelegate {
    var window: NSWindow!
    var web: WKWebView!

    func applicationDidFinishLaunching(_ note: Notification) {
        NSApp.appearance = NSAppearance(named: .darkAqua)
        NSApp.mainMenu = menu()
        let dark = NSColor(red: 0x1e / 255, green: 0x1e / 255, blue: 0x1e / 255, alpha: 1)

        let settings = WKWebViewConfiguration()
        settings.setURLSchemeHandler(self, forURLScheme: "workshop")
        settings.userContentController.add(self, name: "host")
        #if TESTING
        Test.prepare(settings)
        #endif
        web = WKWebView(frame: .zero, configuration: settings)
        web.navigationDelegate = self
        web.uiDelegate = self
        web.underPageBackgroundColor = dark

        window = NSWindow(contentRect: NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1400, height: 900),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.title = title
        window.backgroundColor = dark
        window.contentView = web
        if let screen = NSScreen.main { window.setFrame(screen.visibleFrame, display: true) }
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        web.load(URLRequest(url: URL(string: origin + "?lang=" + (french ? "fr" : "en"))!))
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ app: NSApplication) -> Bool { true }

    // copy, paste and undo only work on a Mac when a menu offers them
    func menu() -> NSMenu {
        let bar = NSMenu()
        func add(_ name: String, _ items: [(String, String, String)?]) {
            let sub = NSMenu(title: name)
            for item in items {
                if let (text, action, key) = item { sub.addItem(withTitle: text, action: Selector(action), keyEquivalent: key) }
                else { sub.addItem(.separator()) }
            }
            bar.addItem(withTitle: name, action: nil, keyEquivalent: "").submenu = sub
        }
        add(title, [(T("Masquer", "Hide"), "hide:", "h"), nil, (T("Quitter", "Quit"), "terminate:", "q")])
        add(T("Édition", "Edit"), [(T("Annuler", "Undo"), "undo:", "z"), (T("Rétablir", "Redo"), "redo:", "Z"), nil,
                                   (T("Couper", "Cut"), "cut:", "x"), (T("Copier", "Copy"), "copy:", "c"),
                                   (T("Coller", "Paste"), "paste:", "v"), (T("Tout sélectionner", "Select All"), "selectAll:", "a")])
        add(T("Fenêtre", "Window"), [(T("Réduire", "Minimize"), "performMiniaturize:", "m"), (T("Fermer", "Close"), "performClose:", "w")])
        return bar
    }

    // MARK: the page's own files

    func webView(_ web: WKWebView, start task: WKURLSchemeTask) {
        let url = task.request.url!
        let name = url.path.isEmpty || url.path == "/" ? "index.html" : String(url.path.dropFirst())
        let root = Bundle.main.resourceURL!.appendingPathComponent("www").standardizedFileURL
        let file = root.appendingPathComponent(name).standardizedFileURL
        let data = file.path.hasPrefix(root.path + "/") ? try? Data(contentsOf: file) : nil
        let types = ["js": "text/javascript; charset=utf-8", "css": "text/css; charset=utf-8",
                     "json": "application/json; charset=utf-8", "woff2": "font/woff2"]
        task.didReceive(HTTPURLResponse(url: url, statusCode: data == nil ? 404 : 200, httpVersion: "HTTP/1.1", headerFields: [
            "Content-Type": types[file.pathExtension] ?? "text/html; charset=utf-8", "Content-Security-Policy": csp])!)
        task.didReceive(data ?? Data())
        task.didFinish()
    }

    func webView(_ web: WKWebView, stop task: WKURLSchemeTask) {}

    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        guard let request = message.body as? String else { return }
        web.evaluateJavaScript("hostAnswer(" + Bridge.handle(request) + ")", completionHandler: nil)
    }

    // MARK: links: never a page from elsewhere in this window

    func webView(_ web: WKWebView, decidePolicyFor action: WKNavigationAction, decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard let url = action.request.url, !url.absoluteString.hasPrefix(origin) else { return decisionHandler(.allow) }
        openOutside(url)
        decisionHandler(.cancel)
    }

    func webView(_ web: WKWebView, createWebViewWith configuration: WKWebViewConfiguration, for action: WKNavigationAction,
                 windowFeatures: WKWindowFeatures) -> WKWebView? {
        if let url = action.request.url { openOutside(url) }
        return nil
    }

    func openOutside(_ url: URL) {
        if url.scheme == "https" || url.scheme == "http" { NSWorkspace.shared.open(url) }
    }

    // MARK: dialogs that a page cannot show by itself here

    func webView(_ web: WKWebView, runJavaScriptAlertPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo,
                 completionHandler: @escaping () -> Void) {
        _ = ask(message, cancel: false)
        completionHandler()
    }

    func webView(_ web: WKWebView, runJavaScriptConfirmPanelWithMessage message: String, initiatedByFrame frame: WKFrameInfo,
                 completionHandler: @escaping (Bool) -> Void) {
        completionHandler(ask(message, cancel: true))
    }

    func ask(_ message: String, cancel: Bool) -> Bool {
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = message
        alert.addButton(withTitle: "OK")
        if cancel { alert.addButton(withTitle: T("Annuler", "Cancel")) }
        return alert.runModal() == .alertFirstButtonReturn
    }

    func webView(_ web: WKWebView, runOpenPanelWith parameters: WKOpenPanelParameters, initiatedByFrame frame: WKFrameInfo,
                 completionHandler: @escaping ([URL]?) -> Void) {
        let panel = NSOpenPanel()
        panel.allowsMultipleSelection = parameters.allowsMultipleSelection
        completionHandler(panel.runModal() == .OK ? panel.urls : nil)
    }
}

let app = App()
NSApplication.shared.setActivationPolicy(.regular)
NSApplication.shared.delegate = app
NSApplication.shared.run()
