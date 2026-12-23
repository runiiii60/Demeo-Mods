import AppKit

// Answers the page's file requests (host.js), like Bridge.cs in the Windows app. The page can only read .json and .log
// files and only write .json files: a mode downloaded from someone else must never reach the rest of the disk.
enum Bridge {
    struct Failure: LocalizedError {
        let errorDescription: String?
        init(_ message: String) { errorDescription = message }
    }

    // the answer, as JSON
    static func handle(_ request: String) -> String {
        var answer: [String: Any] = [:]
        do {
            guard let m = try JSONSerialization.jsonObject(with: Data(request.utf8)) as? [String: Any],
                  let op = m["op"] as? String, let args = m["args"] as? [String] else { throw Failure("Demande illisible") }
            answer["id"] = m["id"]
            answer["value"] = try run(op, args)
        } catch {
            answer["error"] = error.localizedDescription
        }
        guard let data = try? JSONSerialization.data(withJSONObject: answer) else { return "{}" }
        return String(decoding: data, as: UTF8.self)
    }

    static func run(_ op: String, _ a: [String]) throws -> Any {
        let files = FileManager.default
        switch op {
        case "exists":
            return files.fileExists(atPath: full(a[0]))
        case "stat":
            let info = try files.attributesOfItem(atPath: full(a[0]))
            return ["size": info[.size] ?? 0, "mtimeMs": ((info[.modificationDate] as? Date)?.timeIntervalSince1970 ?? 0) * 1000]
        case "readdir":
            let dir = full(a[0])
            return try files.contentsOfDirectory(atPath: dir).sorted().map { name -> [String: Any] in
                var isDir: ObjCBool = false
                files.fileExists(atPath: dir + "/" + name, isDirectory: &isDir)
                return ["name": name, "isFile": !isDir.boolValue]
            }
        case "readFile":
            var text = String(decoding: try Data(contentsOf: URL(fileURLWithPath: only(a[0], "json", "log"))), as: UTF8.self)
            if text.unicodeScalars.first == "\u{FEFF}" { text.unicodeScalars.removeFirst() }
            return text
        case "writeFile":
            try write(a[1], to: only(a[0], "json"))
            return true
        case "copyFile":
            try Data(contentsOf: URL(fileURLWithPath: only(a[0], "json"))).write(to: URL(fileURLWithPath: only(a[1], "json")), options: .atomic)
            return true
        case "mkdir":
            try files.createDirectory(atPath: full(a[0]), withIntermediateDirectories: true)
            return true
        case "copy":
            NSPasteboard.general.clearContents()
            return NSPasteboard.general.setString(a[0], forType: .string)
        case "save":
            let panel = NSSavePanel()
            panel.nameFieldStringValue = a[0]
            guard panel.runModal() == .OK, let url = panel.url else { return false }
            try write(a[1], to: url.path)
            return true
        default:
            throw Failure("Action inconnue : " + op)
        }
    }

    // atomic: a full disk or a crash leaves the previous file whole
    static func write(_ text: String, to path: String) throws {
        try Data(text.utf8).write(to: URL(fileURLWithPath: path), options: .atomic)
    }

    static func full(_ path: String) -> String {
        ((path as NSString).expandingTildeInPath as NSString).standardizingPath
    }

    static func only(_ path: String, _ extensions: String...) throws -> String {
        let path = full(path)
        guard extensions.contains((path as NSString).pathExtension.lowercased()) else {
            throw Failure("Type de fichier refusé : " + (path as NSString).lastPathComponent)
        }
        return path
    }
}
