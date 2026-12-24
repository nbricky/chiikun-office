# CHiiKUN Office 1.0 RC2

[简体中文](README.md) · [Windows x64 portable preview](https://www.chiikun.com/office/?lang=en#download) · [Source ZIP](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [Build](BUILD.md) · [Test report](TEST_REPORT.md)

CHiiKUN Office is a free local editor for documents and spreadsheets. RC2 uses C# and WPF with English and Simplified Chinese menus. The portable ZIP includes the .NET desktop runtime. No browser, Microsoft Office installation or sign-in is required.

**Preview status**　The core ran on macOS and the Windows build was cross-compiled. Windows startup, UI, PDF rendering, printing and offline operation still need testing on Windows. The executable is unsigned. Keep system protections enabled and stop if the download or app is blocked. Try copies and keep independent backups.

## Try a legacy file

1. Extract the entire Windows ZIP to a new folder. Review the license terms and start `CHiiKUN.Office.exe`. Look for **Native 1.0 RC2** in the title. Existing RC1 shortcuts still launch the old version.
2. Press **Ctrl+O** and open `samples/doc-01.doc` or `samples/sheet-01.xls`. Look for `CHIIKUN-DOC-01` in the document or 3 in cell C2.
3. Make a change and press **Ctrl+S** to choose a new DOCX or XLSX file. Reopen it to check your work. Further saves update the selected file. Use **Ctrl+Shift+S** for another copy.

| Format | Scope | Limits |
| --- | --- | --- |
| DOC, XLS | Import common Word 97–2003 body text and Excel BIFF8 cells. Save as DOCX or XLSX | Some formulas import as cached values. Encrypted files, macros, images and advanced layout are outside the supported scope |
| DOCX, XLSX | Open, edit and save locally | Complex styles, pagination, charts or formulas may change |
| PDF | Read using Windows PDF APIs | No PDF editing. Display and printing need Windows validation |
| TXT, CSV, TSV | Import text and tables | Check encoding and separators |

Some RC1 features are still being migrated. Export old workspaces and recovery files from RC1 to DOCX or XLSX first. Removing the extracted folder leaves local settings and recovery data on your PC.

## Code

[Native UI](native/App/) · [File formats and formulas](native/Core/) · [Core tests](native/Tests/) · [Language tests](native/I18nTests/) · [Fixtures](native/verification/)

RC1 references remain in [src](src/), [windows](windows/), [installer](installer/), [desktop](desktop/) and [regression](regression/). They are excluded from the native build.

[Changelog](CHANGELOG.md) · [Privacy](PRIVACY.md) · [Feedback](CONTRIBUTING.md) · [Security](SECURITY.md) · [Component licenses](THIRD_PARTY.md)

The project source uses the [MIT license](LICENSE). Official builds are free forever with occasional updates. Bundled runtime components retain their own licenses.
