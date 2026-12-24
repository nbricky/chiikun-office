# CHANGELOG

## 2026-12-24 · Windows 轻量版恢复为主下载

- 官网恢复 1.0 RC1 安装 EXE。安装后由 CHiiKUNOffice.exe 在本机启动内置 HTML，编辑器和安装包保持原版字节。
- The Windows RC1 installer is the primary download again. It opens the embedded editor locally using Edge or Chrome. The separate native preview remains available for existing users.

## 1.0.0-rc.2 · Windows x64 portable preview

- Native WPF desktop application with a self-contained .NET 10 runtime and English and Simplified Chinese settings.
- Import common DOC body text, XLS cell values and selected simple formulas. Save to DOCX or XLSX.
- Local settings, recovery drafts and a Windows PDF reader. Windows UI and printing verification is pending.
- The ZIP includes a DOC and an XLS sample. Use the original application to export RC1 recovery files first.
- 原生 Windows 便携测试版，支持中英文和旧 DOC、XLS 导入。请先阅读[适用范围](README.md)和[测试记录](TEST_REPORT.md)。

## 1.0.0-rc.1
- Direct Save/Save As to DOCX and XLSX; optional private recovery backups.
- Document paragraph formatting, search/replace, statistics, superscript/subscript, common OOXML list numbering.
- Sparse virtual worksheet with 20,000 rows and 256 columns; expanded formulas, formats, first row/column freeze, numeric conditional rules and basic data validation.
- Ten local templates, light/dark themes, retained PDF and print workflow.
- Validated local ZIP/OOXML and dual-generation recovery; new isolated desktop-host source and atomic filesystem save tests.
- Rebuilt Windows lightweight installation package (custom directory, progress, optional launch); Mac source-build bundle.
- RC: physical OS/UI, independent desktop packaging, Office visual compatibility, signed builds and network audit remain release gates.
