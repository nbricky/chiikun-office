# Windows x64 · Native RC2

[简体中文使用说明与测试样本](../README.md) · [English guide](../README.en.md) · [便携包说明 / Portable guide](PORTABLE.txt)

`App` 为 Windows WPF 桌面程序，`Core` 为 .NET 10 文档与表格核心。测试数据均为合成文件。`Installer` 内的 NSIS 模板和 PowerShell 脚本仅供开发验证。此次提供便携 ZIP，不包含安装或卸载程序。

Run these commands in this directory with .NET 10 SDK and Python 3. Build tools may retrieve Microsoft targeting packs and runtimes. End users get a self-contained Windows executable.

```powershell
python I18nTests/check_i18n_static.py
dotnet run --project I18nTests/CHiiKUN.Office.I18nTests.csproj -c Release
dotnet run --project Tests/CHiiKUN.Office.Tests.csproj -c Release -- verification verification/native-results
dotnet publish App/CHiiKUN.Office.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -o artifacts/win-x64
```

Windows developers can use `./Build-Windows.ps1 -Publish` for a separate uncompressed verification build. Check any generated files in a new output directory. A successful build alone does not validate the GUI or installer. Run tests on Windows before using the installer scripts.

请在新文件夹使用单独的测试数据。逐项核对菜单和语言切换、旧件打开与另存、同名冲突、关闭重开和恢复、断网、PDF 与打印。RC1 的多系列图表、工作区恢复和部分排版功能仍有差异。详见[测试记录](../TEST_REPORT.md)。
