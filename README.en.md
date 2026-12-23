# CHiiKUN Office

[中文](README.md) · [Download source](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [Build and test](BUILD.md) · [Test report](TEST_REPORT.md)

CHiiKUN Office is a local document editor, spreadsheet and PDF reader. It saves documents as DOCX and workbooks as XLSX without requiring an account.

**1.0.0-rc.1 is a source preview.** Windows and macOS desktop validation, standalone packaging and release signing are pending. Work on copies of files you can afford to replace.

## Try the browser editor

1. Download and extract the source archive.
2. Open the extracted [src/office.html](src/office.html) in a recent version of Edge or Chrome with local file access enabled. The browser editor requires no build step.
3. Create a document or spreadsheet, then press **Ctrl+S** or **⌘S** to choose a location. Edit and save again. Check the resulting file in another reader.

Further saves in the same session use the selected file. Press **Ctrl+Shift+S** or **⌘Shift+S** for Save As. Imported files and new sessions may need a fresh destination. Check that the file was written before closing the editor. Browser storage and optional recovery files should be backed up separately.

## Scope and limitations

- Documents support paragraph and list formatting, search and replace, word counts, superscript and subscript. Complex layouts can change during a round trip.
- Spreadsheets support commonly used formulas, frozen headers, numeric formats, conditional formatting and basic validation. The grid spans A1 to IV20000. Advanced formulas and charts may lose information.
- PDF viewing and printing depend on the host. The editor includes ten local templates and light and dark themes. Legacy DOC, XLS and macros are unsupported.

The [generator](patches/) builds the editor from the [0.7.2 baselines](src/). The [Windows launcher](windows/) uses a system browser. The [native macOS host](installer/) uses Swift, AppKit, WKWebView and PDFKit. The [Electron host](desktop/) is at source stage. [Regression tests](regression/) cover 12 snapshots and use [60 synthetic Office files](tests/golden/).

[Changes](CHANGELOG.md) · [Feedback](CONTRIBUTING.md) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Components](THIRD_PARTY.md)

## License

CHiiKUN Office is open source under the [MIT License](LICENSE). Official builds are free forever, with occasional updates.
