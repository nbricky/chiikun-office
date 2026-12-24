# CHiiKUN Office · Windows lightweight edition

[简体中文](README.md) · [Windows x64 installer](https://www.chiikun.com/office/?lang=en#download) · [Source](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [Build](BUILD.md) · [Test report](TEST_REPORT.md)

**The main download is the 284 KB Windows 1.0 RC1 installer.** This edition opens a local HTML editor in a dedicated window. The editor interface is in Simplified Chinese. The download page and instructions are bilingual.

1. Use a Windows x64 PC with Edge or Chrome. Download the EXE and compare the [SHA-256 digest](https://www.chiikun.com/office/SHA256SUMS.txt). This preview is unsigned. If blocked, stop and keep your security settings enabled.
2. Run the installer. Launch CHiiKUN Office from the Start menu or the optional desktop shortcut. The installed `CHiiKUNOffice.exe` opens its embedded `office.html` locally. You can work offline without a sign-in.
3. Press Ctrl+O to open a copy of a DOCX or XLSX file. Choose 打开 (Open). Press Ctrl+S to select a new destination. Subsequent saves update that copy in the same session. Ctrl+Shift+S opens Save As. Check the saved file before closing.

The [native RC2 preview](native/) is retained separately. To move drafts across editions, save a DOCX or XLSX in the original editor first. Their recovery data is separate. Windows installation, recovery and printing still need testing on Windows.

## Scope and limitations

- Documents support paragraph and list formatting, search and replace, word counts, superscript and subscript. Complex layouts can change during a round trip.
- Spreadsheets support commonly used formulas, frozen headers, numeric formats, conditional formatting and basic validation. The grid spans A1 to IV20000. Advanced formulas and charts may lose information.
- PDF viewing and printing depend on the host. The editor includes ten local templates and light and dark themes. Legacy DOC, XLS and macros are unsupported.

The [generator](patches/) builds the editor from the [0.7.2 baselines](src/). The [Windows launcher](windows/) uses a system browser. The [native macOS host](installer/) uses Swift, AppKit, WKWebView and PDFKit. The [Electron host](desktop/) is at source stage. [Regression tests](regression/) cover 12 snapshots and use [60 synthetic Office files](tests/golden/).

[Changes](CHANGELOG.md) · [Feedback](CONTRIBUTING.md) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Components](THIRD_PARTY.md)

## License

CHiiKUN Office is open source under the [MIT License](LICENSE). Official builds are free forever, with occasional updates.
