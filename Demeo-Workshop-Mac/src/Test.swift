// Only in the test build (build.sh test), never in the app that is shipped:
// runs Demeo-Workshop/test/smoke.js inside the real window, prints its report and quits.
#if TESTING
import AppKit
import WebKit

final class Test: NSObject, WKScriptMessageHandler {
    static let shared = Test()

    static func prepare(_ settings: WKWebViewConfiguration) {
        guard let path = ProcessInfo.processInfo.environment["WORKSHOP_TEST"], let script = try? String(contentsOfFile: path, encoding: .utf8) else { return }
        settings.userContentController.add(shared, name: "report")
        settings.userContentController.addUserScript(WKUserScript(source: script, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        settings.userContentController.addUserScript(WKUserScript(
            source: "smoke().catch(e => 'FAIL ' + e + ' ' + e.stack).then(r => webkit.messageHandlers.report.postMessage(r))",
            injectionTime: .atDocumentEnd, forMainFrameOnly: true))
    }

    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        let report = message.body as? String ?? "FAIL no report"
        print(report)
        fflush(stdout)
        // time for the screenshot
        DispatchQueue.main.asyncAfter(deadline: .now() + 5) { exit(report.contains("FAIL") ? 1 : 0) }
    }
}
#endif
