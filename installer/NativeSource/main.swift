import AppKit
import WebKit
import PDFKit
import UniformTypeIdentifiers
import CryptoKit

// Separate read-only native PDFKit window; it never writes to the selected PDF.
final class PDFWindowController: NSWindowController, NSWindowDelegate {
    let reader = PDFView()
    let countLabel = NSTextField(labelWithString: "")
    var closed: (() -> Void)?
    let search = NSSearchField(string: "")
    init(document: PDFDocument, name: String) {
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1050, height: 850), styleMask: [.titled,.closable,.miniaturizable,.resizable], backing: .buffered, defer: false)
        super.init(window: window)
        window.title = name + " — PDF 阅读"
        window.minSize = NSSize(width: 540, height: 400)
        window.delegate = self
        reader.document = document
        reader.displayMode = .singlePageContinuous
        reader.autoScales = true
        reader.translatesAutoresizingMaskIntoConstraints = false
        let root = NSView()
        let tools = NSStackView()
        tools.orientation = .horizontal; tools.spacing = 10; tools.alignment = .centerY
        tools.translatesAutoresizingMaskIntoConstraints = false
        for (label, selector) in [("上一页", #selector(previousPage)), ("下一页", #selector(nextPage)), ("缩小", #selector(zoomOut)), ("放大", #selector(zoomIn)), ("适合窗口", #selector(fitWindow))] {
            tools.addArrangedSubview(NSButton(title: label, target: self, action: selector))
        }
        search.placeholderString = "文内搜索"; search.target = self; search.action = #selector(findText); search.sendsWholeSearchString = true
        search.widthAnchor.constraint(equalToConstant: 175).isActive = true
        tools.addArrangedSubview(search); tools.addArrangedSubview(countLabel)
        root.addSubview(tools); root.addSubview(reader); window.contentView = root
        NSLayoutConstraint.activate([
            tools.leadingAnchor.constraint(equalTo: root.leadingAnchor, constant: 14),
            tools.topAnchor.constraint(equalTo: root.topAnchor, constant: 11),
            tools.trailingAnchor.constraint(lessThanOrEqualTo: root.trailingAnchor, constant: -14),
            reader.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            reader.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            reader.topAnchor.constraint(equalTo: tools.bottomAnchor, constant: 11),
            reader.bottomAnchor.constraint(equalTo: root.bottomAnchor)
        ])
        NotificationCenter.default.addObserver(self, selector: #selector(pageChanged(_:)), name: .PDFViewPageChanged, object: reader)
        pageChanged()
        window.center()
    }
    required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }
    @objc func findText() {
        guard let doc = reader.document, !search.stringValue.isEmpty else { return }
        let matches = doc.findString(search.stringValue, withOptions:.caseInsensitive)
        if let first = matches.first { reader.setCurrentSelection(first, animate:true); reader.go(to:first); countLabel.stringValue = "找到 \(matches.count) 处" }
        else { countLabel.stringValue = "未找到匹配" }
    }
    @objc func previousPage() { reader.goToPreviousPage(nil) }
    @objc func nextPage() { reader.goToNextPage(nil) }
    @objc func zoomOut() { reader.zoomOut(nil) }
    @objc func zoomIn() { reader.zoomIn(nil) }
    @objc func fitWindow() { reader.autoScales = true }
    @objc func pageChanged(_ notification: Notification? = nil) {
        if let document = reader.document, let page = reader.currentPage {
            countLabel.stringValue = "第 \(document.index(for: page) + 1) / \(document.pageCount) 页 · 只读"
        } else { countLabel.stringValue = "只读" }
    }
    func windowWillClose(_ notification: Notification) { NotificationCenter.default.removeObserver(self); closed?() }
}

final class OfficeHost: NSObject, NSApplicationDelegate, WKNavigationDelegate, WKUIDelegate, WKScriptMessageHandler, NSWindowDelegate {
    var window: NSWindow!
    var web: WKWebView!
    var editor: URL!
    let limit = 32 * 1024 * 1024
    var saved: [String: (URL, Int, Date)] = [:]
    var standardSaved: [String: (URL, Int, Date, String)] = [:]
    var pdfWindows: [UUID: PDFWindowController] = [:]
    var pendingFiles: [URL] = []
    var editorReady = false
    var processingFiles = false
    var allowClose = false
    var checkingClose = false
    func configureMenu() {
        let menu = NSMenu()
        let appItem = NSMenuItem(); menu.addItem(appItem)
        let appMenu = NSMenu()
        appMenu.addItem(withTitle: "退出 CHiiKUN Office", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        appItem.submenu = appMenu
        let fileItem = NSMenuItem(); menu.addItem(fileItem)
        let fileMenu = NSMenu(title: "文件")
        for (title, action, key) in [("新建", #selector(newDocument), "n"), ("打开", #selector(openDocument), "o"), ("保存", #selector(saveDocument), "s"), ("PDF 阅读", #selector(openPDFDocument), ""), ("打印", #selector(printDocument), "p")] {
            let item = fileMenu.addItem(withTitle: title, action: action, keyEquivalent: key); item.target = self
        }
        fileItem.submenu = fileMenu
        appMenu.addItem(NSMenuItem.separator())
        let reveal = appMenu.addItem(withTitle: "在 Finder 中显示本应用", action: #selector(revealApplication), keyEquivalent: ""); reveal.target = self
        let editItem = NSMenuItem(); menu.addItem(editItem)
        let editMenu = NSMenu(title: "编辑")
        editMenu.addItem(withTitle: "剪切", action: Selector(("cut:")), keyEquivalent: "x")
        editMenu.addItem(withTitle: "复制", action: Selector(("copy:")), keyEquivalent: "c")
        editMenu.addItem(withTitle: "粘贴", action: Selector(("paste:")), keyEquivalent: "v")
        editMenu.addItem(withTitle: "全选", action: Selector(("selectAll:")), keyEquivalent: "a")
        editItem.submenu = editMenu
        NSApp.mainMenu = menu
    }
    @objc func revealApplication() { NSWorkspace.shared.activateFileViewerSelecting([Bundle.main.bundleURL]) }
    @objc func newDocument() { web?.evaluateJavaScript("document.getElementById('newFile').click()") }
    @objc func openDocument() { web?.evaluateJavaScript("document.getElementById('openFile').click()") }
    @objc func saveDocument() { web?.evaluateJavaScript("if(view!=='home') saveDisk(false)") }
    @objc func printDocument() { web?.evaluateJavaScript("printCurrent()") }
    @objc func openPDFDocument() { web?.evaluateJavaScript("document.getElementById(\"pdfOpen\").click()") }
    func confirmClose(_ completion: @escaping (Bool) -> Void) {
        guard let web = web else { completion(true); return }
        web.evaluateJavaScript("try {saveWorkspace(); !storageOK || files.some(f=>f.dirty&&!f.closed)} catch(e){true}") { value,error in
            if error == nil, let dirty = value as? Bool, !dirty { completion(true); return }
            let alert = NSAlert(); alert.messageText = "仍有未保存的文件"; alert.informativeText = "工作区恢复不等于独立文件备份。建议先保存；确定继续退出吗？"
            alert.addButton(withTitle: "返回编辑"); alert.addButton(withTitle: "退出")
            completion(alert.runModal() == .alertSecondButtonReturn)
        }
    }
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        if allowClose { return true }
        if checkingClose { return false }
        checkingClose = true
        confirmClose { ok in self.checkingClose = false; if ok { self.allowClose = true; sender.performClose(nil) } }
        return false
    }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if allowClose { return .terminateNow }
        if checkingClose { return .terminateCancel }
        checkingClose = true
        confirmClose { ok in self.checkingClose = false; if ok { self.allowClose = true }; sender.reply(toApplicationShouldTerminate: ok) }
        return .terminateLater
    }
    func webView(_ webView: WKWebView, runOpenPanelWith parameters: WKOpenPanelParameters, initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping ([URL]?) -> Void) {
        guard frame.isMainFrame else { completionHandler(nil); return }
        let dlg = NSOpenPanel(); dlg.canChooseDirectories = false; dlg.allowsMultipleSelection = parameters.allowsMultipleSelection
        // Allow user-selected images and JSON workspace recovery files.
        dlg.allowedContentTypes = ["png", "jpg", "jpeg", "gif", "webp", "json"].compactMap { UTType(filenameExtension: $0) }
        completionHandler(dlg.runModal() == .OK ? dlg.urls : nil)
    }
    func applicationDidFinishLaunching(_ notification: Notification) {
        guard let source = Bundle.main.resourceURL?.appendingPathComponent("office.html") else { NSApp.terminate(nil); return }
        do {
            let base = try FileManager.default.url(for: .applicationSupportDirectory, in: .userDomainMask, appropriateFor: nil, create: true).appendingPathComponent("CHiiKUN/OfficeNative", isDirectory: true)
            try FileManager.default.createDirectory(at: base, withIntermediateDirectories: true)
            editor = base.appendingPathComponent("office.html")
            try Data(contentsOf: source).write(to: editor, options: .atomic)
        } catch { let a = NSAlert(error: error); a.runModal(); NSApp.terminate(nil); return }
        let cfg = WKWebViewConfiguration()
        cfg.userContentController.add(self, name: "office")
        cfg.websiteDataStore = .default()
        web = WKWebView(frame: .zero, configuration: cfg); web.navigationDelegate = self; web.uiDelegate = self
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1440, height: 900), styleMask: [.titled,.closable,.miniaturizable,.resizable], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false; window.delegate = self; configureMenu(); window.title = "CHiiKUN Office V1.0 RC1"; window.minSize = NSSize(width: 900, height: 600); window.contentView = web; window.center(); window.makeKeyAndOrderFront(nil)
        web.loadFileURL(editor, allowingReadAccessTo: editor)
        NSApp.activate(ignoringOtherApps: true)
    }
    func showPdf(_ url: URL) throws {
        guard let pdf = PDFDocument(url: url), pdf.pageCount > 0, !pdf.isLocked else { throw NSError(domain:"Office",code:9,userInfo:[NSLocalizedDescriptionKey:"PDF 无效或加密，请先使用系统预览检查文件"]) }
        let key = UUID()
        let controller = PDFWindowController(document: pdf, name: url.lastPathComponent)
        controller.closed = { [weak self] in self?.pdfWindows.removeValue(forKey: key) }
        pdfWindows[key] = controller
        controller.showWindow(nil)
        controller.window?.makeKeyAndOrderFront(nil)
    }
    func application(_ sender: NSApplication, openFiles filenames: [String]) {
        // File associations are declared; macOS still owns the user's default preference.
        let remaining = max(0, 20 - pendingFiles.count)
        pendingFiles.append(contentsOf: filenames.prefix(remaining).map { URL(fileURLWithPath:$0) })
        sender.reply(toOpenOrPrint: remaining > 0 ? .success : .failure)
        if filenames.count > remaining { let a = NSAlert(); a.messageText = "打开队列已满"; a.informativeText = "每次最多排队打开 20 个文件。请稍后再打开剩余文件。"; a.runModal() }
        if editorReady { openPendingFile() }
    }
    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        // Wait for the JavaScript recovery handshake, not merely navigation completion.
    }
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
        let alert = NSAlert(error: error)
        alert.informativeText = "无法加载办公编辑器。请检查安装包完整性并重新构建。"
        alert.runModal()
    }
    func openPendingFile() {
        guard editorReady, !processingFiles, !pendingFiles.isEmpty else { return }
        processingFiles = true
        let url = pendingFiles.removeFirst()
        func done() {
            processingFiles = false
            DispatchQueue.main.async { [weak self] in self?.openPendingFile() }
        }
        do {
            let ext = url.pathExtension.lowercased(), attrs = try FileManager.default.attributesOfItem(atPath:url.path)
            let length = attrs[.size] as? Int ?? -1
            let allowed = ["ckdoc","cksheet","docx","xlsx","pdf"]
            guard allowed.contains(ext), length >= 0, length <= (ext == "pdf" ? 100 * 1024 * 1024 : limit) else { throw NSError(domain:"Office",code:10,userInfo:[NSLocalizedDescriptionKey:"不支持该关联文件类型或大小"]) }
            if ext == "pdf" { try showPdf(url); done(); return }
            let data = try Data(contentsOf:url)
            let args: [String:Any] = ["filename":url.lastPathComponent,"base64":data.base64EncodedString()]
            web.callAsyncJavaScript("await window.chiikunOpenAssociatedFile(filename,base64); return true", arguments:args, in:nil, in:.page) { result in
                if case .failure(let error) = result { NSAlert(error:error).runModal() }
                done()
            }
        } catch { NSAlert(error:error).runModal(); done() }
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }
    func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction, decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        decisionHandler(navigationAction.request.url?.standardizedFileURL == editor.standardizedFileURL ? .allow : .cancel)
    }
    func userContentController(_ userContentController: WKUserContentController, didReceive message: WKScriptMessage) {
        guard message.frameInfo.isMainFrame, message.frameInfo.request.url?.standardizedFileURL == editor.standardizedFileURL, let m = message.body as? [String: Any], let id = m["id"] as? String, id.count <= 100, let action = m["action"] as? String else { return }
        func reply(_ obj: [String: Any]) {
            var response = obj; response["id"] = id
            guard let data = try? JSONSerialization.data(withJSONObject: response), let js = String(data: data, encoding: .utf8) else { return }
            web.evaluateJavaScript("window.chiikunNativeResponse(" + js + ")")
        }
        func attrs(_ u: URL) throws -> (Int, Date) {
            let a = try FileManager.default.attributesOfItem(atPath: u.path)
            return (a[.size] as? Int ?? -1, a[.modificationDate] as? Date ?? .distantPast)
        }
        do {
            if action == "editorReady" {
                editorReady = true; reply(["ok":true]); DispatchQueue.main.async { [weak self] in self?.openPendingFile() }; return
            }
            if action == "workspaceGet" || action == "workspacePut" {
                let dir = editor.deletingLastPathComponent()
                let primary = dir.appendingPathComponent("workspace-v2.json")
                let previous = dir.appendingPathComponent("workspace-v2.previous.json")
                let recoveryLimit = 64 * 1024 * 1024
                func validated(_ data: Data) throws -> Data {
                    guard data.count <= recoveryLimit, let obj = try JSONSerialization.jsonObject(with:data) as? [String:Any], obj["version"] as? Int == 2, let entries = obj["files"] as? [[String:Any]], !entries.isEmpty, entries.count <= 60, obj["activeIds"] is [String:Any] else { throw NSError(domain:"Office",code:12,userInfo:[NSLocalizedDescriptionKey:"无效的恢复文件"]) }
                    return data
                }
                func readRecovery(_ url: URL) throws -> Data {
                    let r = try url.resourceValues(forKeys:[.isRegularFileKey,.isSymbolicLinkKey,.fileSizeKey])
                    guard r.isRegularFile == true, r.isSymbolicLink != true, (r.fileSize ?? 0) <= recoveryLimit else { throw NSError(domain:"Office",code:13,userInfo:[NSLocalizedDescriptionKey:"恢复文件太大或不是普通文件"]) }
                    return try validated(Data(contentsOf:url))
                }
                if action == "workspaceGet" {
                    let data = (try? readRecovery(primary)) ?? (try? readRecovery(previous))
                    reply(["ok":true,"raw":data.flatMap{String(data:$0,encoding:.utf8)} ?? ""]); return
                }
                guard let raw = m["raw"] as? String, let bytes = raw.data(using:.utf8) else { throw NSError(domain:"Office",code:14,userInfo:[NSLocalizedDescriptionKey:"恢复内容无效"]) }
                let data = try validated(bytes)
                if let old = try? readRecovery(primary), old != data { try old.write(to:previous, options:.atomic) }
                try data.write(to:primary, options:.atomic)
                reply(["ok":true]); return
            }
            if action == "revealApp" {
                revealApplication()
                reply(["ok":true]); return
            }
            if action == "open" || action == "openPDF" {
                let dlg = NSOpenPanel(); dlg.canChooseDirectories = false; dlg.allowsMultipleSelection = false
                let allowed = action == "openPDF" ? ["pdf"] : ["ckdoc","cksheet","docx","xlsx","csv","tsv","txt","html","htm","json","pdf"]
                dlg.allowedContentTypes = allowed.compactMap { UTType(filenameExtension: $0) }
                guard dlg.runModal() == .OK, let url = dlg.url else { reply(["ok": true, "cancelled": true]); return }
                let ext = url.pathExtension.lowercased()
                let (length, _) = try attrs(url)
                guard allowed.contains(ext), length >= 0, length <= (ext == "pdf" ? 100 * 1024 * 1024 : limit) else { throw NSError(domain:"Office",code:1,userInfo:[NSLocalizedDescriptionKey:"文件类型或大小不受支持"]) }
                if ext == "pdf" {
                    try showPdf(url)
                    reply(["ok":true,"nativePdf":true]); return
                }
                let data = try Data(contentsOf: url)
                reply(["ok":true,"name":url.lastPathComponent,"base64":data.base64EncodedString()]); return
            }
            if action == "saveStandard", let entry = m["entry"] as? String, !entry.isEmpty, entry.count <= 100, let filename = m["filename"] as? String, let base64 = m["base64"] as? String, base64.utf8.count <= (limit * 4 / 3 + 8), let data = Data(base64Encoded: base64), data.count <= limit {
                let name = URL(fileURLWithPath: filename).lastPathComponent
                let ext = URL(fileURLWithPath: name).pathExtension.lowercased()
                guard filename == name, ["docx","xlsx"].contains(ext), data.count > 30, data.prefix(4).elementsEqual([UInt8(0x50), 0x4b, 0x03, 0x04]) else { throw NSError(domain:"Office",code:8,userInfo:[NSLocalizedDescriptionKey:"无效的 DOCX/XLSX 文件"]) }
                func sha(_ bytes: Data) -> String { SHA256.hash(data: bytes).map { String(format:"%02x", $0) }.joined() }
                func regularFile(_ url: URL) throws {
                    let v = try url.resourceValues(forKeys:[.isRegularFileKey,.isSymbolicLinkKey,.fileSizeKey])
                    guard v.isRegularFile == true, v.isSymbolicLink != true, (v.fileSize ?? 0) <= limit else { throw NSError(domain:"Office",code:9,userInfo:[NSLocalizedDescriptionKey:"文件不是受支持的普通文件"]) }
                }
                let key = entry + ":" + ext
                let target: URL
                if m["asNew"] as? Bool != true, let old = standardSaved[key] {
                    try regularFile(old.0)
                    let current = try attrs(old.0)
                    guard current.0 == old.1, current.1 == old.2, sha(try Data(contentsOf:old.0)) == old.3 else { throw NSError(domain:"Office",code:10,userInfo:[NSLocalizedDescriptionKey:"磁盘文件已修改，请另存为"]) }
                    target = old.0
                } else {
                    let dlg = NSSavePanel(); dlg.nameFieldStringValue = name
                    if let t = UTType(filenameExtension: ext) { dlg.allowedContentTypes = [t] }
                    guard dlg.runModal() == .OK, let url = dlg.url else { reply(["ok":true,"cancelled":true]); return }
                    guard url.pathExtension.lowercased() == ext else { throw NSError(domain:"Office",code:11,userInfo:[NSLocalizedDescriptionKey:"请选择正确的文件扩展名"]) }
                    if FileManager.default.fileExists(atPath:url.path) { try regularFile(url) }
                    target = url
                }
                try data.write(to:target, options:.atomic)
                let now = try attrs(target); standardSaved[key] = (target,now.0,now.1,sha(data))
                reply(["ok":true,"name":target.lastPathComponent]); return
            }
            if action == "save", let entry = m["entry"] as? String, entry.count <= 100, let name = m["filename"] as? String, let content = m["content"] as? String, let data = content.data(using: .utf8), data.count <= limit {
                let ext = URL(fileURLWithPath:name).pathExtension.lowercased()
                guard ext == "ckdoc" || ext == "cksheet", let obj = try JSONSerialization.jsonObject(with: data) as? [String:Any], obj["format"] as? String == (ext == "ckdoc" ? "chiikun-doc-v1" : "chiikun-sheet-v1") else { throw NSError(domain:"Office",code:2,userInfo:[NSLocalizedDescriptionKey:"无效原生文件格式"]) }
                let target: URL
                if m["asNew"] as? Bool != true, let old = saved[entry] {
                    let current = try attrs(old.0)
                    guard current.0 == old.1 && current.1 == old.2 else { throw NSError(domain:"Office",code:3,userInfo:[NSLocalizedDescriptionKey:"磁盘文件已变化，请另存为"]) }
                    target = old.0
                } else {
                    let dlg = NSSavePanel(); dlg.nameFieldStringValue = URL(fileURLWithPath:name).lastPathComponent
                    if let t = UTType(filenameExtension: ext) { dlg.allowedContentTypes = [t] }
                    guard dlg.runModal() == .OK, let url = dlg.url else { reply(["ok":true,"cancelled":true]); return }
                    guard url.pathExtension.lowercased() == ext else { throw NSError(domain:"Office",code:4,userInfo:[NSLocalizedDescriptionKey:"请选择正确扩展名"]) }
                    target = url
                }
                try data.write(to: target, options: .atomic); let now = try attrs(target); saved[entry] = (target,now.0,now.1)
                reply(["ok":true,"name":target.lastPathComponent]); return
            }
            if action == "export", let name = m["filename"] as? String, let base64 = m["base64"] as? String, base64.utf8.count <= (limit * 4 / 3 + 8), let data = Data(base64Encoded: base64), data.count <= limit {
                let basename = URL(fileURLWithPath: name).lastPathComponent
                let ext = URL(fileURLWithPath: basename).pathExtension.lowercased()
                let allowed = ["ckdoc","cksheet","docx","xlsx","csv","txt","html","json"]
                guard allowed.contains(ext), !basename.isEmpty else { throw NSError(domain:"Office",code:6,userInfo:[NSLocalizedDescriptionKey:"不支持此导出类型"]) }
                let panel = NSSavePanel(); panel.nameFieldStringValue = basename
                if let t = UTType(filenameExtension: ext) { panel.allowedContentTypes = [t] }
                guard panel.runModal() == .OK, let url = panel.url else { reply(["ok":true,"cancelled":true]); return }
                guard url.pathExtension.lowercased() == ext else { throw NSError(domain:"Office",code:7,userInfo:[NSLocalizedDescriptionKey:"请选择正确扩展名"]) }
                try data.write(to: url, options: .atomic)
                reply(["ok":true,"name":url.lastPathComponent]); return
            }
            if action == "print" {
                let info = NSPrintInfo.shared.copy() as! NSPrintInfo
                let sizes: [String: NSSize] = ["A4":NSSize(width:595.28,height:841.89),"Letter":NSSize(width:612,height:792),"A5":NSSize(width:419.53,height:595.28)]
                info.paperSize = sizes[m["size"] as? String ?? "A4"] ?? sizes["A4"]!
                info.orientation = m["orient"] as? String == "landscape" ? .landscape : .portrait
                info.topMargin = 0; info.bottomMargin = 0; info.leftMargin = 0; info.rightMargin = 0
                info.isHorizontallyCentered = false; info.isVerticallyCentered = false
                let operation = web.printOperation(with: info)
                operation.showsPrintPanel = true
                operation.showsProgressPanel = true
                let ok = operation.run()
                reply(["ok":true,"cancelled":!ok]); return
            }
            throw NSError(domain:"Office",code:5,userInfo:[NSLocalizedDescriptionKey:"未知请求"])
        } catch { reply(["ok":false,"error":error.localizedDescription]) }
    }
}
let app = NSApplication.shared
let delegate = OfficeHost()
app.setActivationPolicy(.regular); app.delegate = delegate; app.run()
