# CHiiKUN Office · Windows 轻量版

[English](README.en.md) · [下载 Windows x64 安装程序](https://www.chiikun.com/office/?lang=zh#download) · [下载源码](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [构建与测试](BUILD.md) · [验收记录](TEST_REPORT.md)

**当前主版本为 Windows 1.0 RC1 轻量版，安装包约 284 KB。** 安装一次，以后点快捷方式就能打开本机的 HTML 编辑器。无需注册，日常编辑可以离线完成。编辑器为简体中文，官网和使用说明提供中英文。

## 安装和使用

1. 确认 64 位 Windows 电脑上已有 Edge 或 Chrome。下载 EXE 并核对 [SHA-256](https://www.chiikun.com/office/SHA256SUMS.txt)。测试版未签名，如系统拦截请停止并保留原有安全设置。
2. 运行安装程序，按提示选择安装目录。打开开始菜单中的 CHiiKUN Office，或双击安装时选建的桌面快捷方式。`CHiiKUNOffice.exe` 会自动调用内置的 `office.html`，用独立窗口显示。
3. 按 **Ctrl+O** 打开 DOCX 或 XLSX 的副本。首次按 **Ctrl+S** 选择新文件名，同一会话继续保存会更新该文件。按 **Ctrl+Shift+S** 另存为。关闭前请重新打开文件核对。

[原生 RC2](native/) 作为独立预览保留。两版草稿不互通，切换前请先在原版本中另存为 DOCX、XLSX。Windows 实机安装、恢复和打印仍待验证。

## 可以做什么

| 工作 | 已有功能 | 试用时请留意 |
| --- | --- | --- |
| 撰写文档 | 段落排版、列表、上下标、查找替换、字数统计 | 复杂分页、浮动对象等可能改变 |
| 编辑表格 | 常用公式、首行首列冻结、数字格式、条件格式、基础数据验证 | 工作表范围 A1 到 IV20000，共 256 列、20,000 行。部分高级公式和图表可能无法保留 |
| 阅读与整理 | PDF 阅读、打印、10 个本地模板、浅色与深色主题 | PDF 阅读和打印效果受宿主环境影响 |

暂不支持旧式二进制 DOC、XLS 或宏。保留外部原件，另存一份检查排版和计算结果。CKDOC、CKSHEET 和工作区 JSON 可用于恢复，本地自动恢复也可能随浏览器数据被清理。

## 从哪里开始读代码

- [编辑器](src/) 保留 0.7.2 基线和浏览器入口。[补丁和生成器](patches/) 生成各宿主使用的 HTML。
- [Windows](windows/) 提供依赖本机浏览器的轻量启动器和安装器。[macOS](installer/) 采用 Swift、AppKit、WKWebView 和 PDFKit。
- [桌面宿主](desktop/) 包含 Electron 入口与本地存储实现，尚未锁定打包依赖。
- [回归测试](regression/) 包含 12 个阶段快照。[测试样本](tests/golden/) 包含 30 份 DOCX 和 30 份 XLSX，均为合成数据。

[更新记录](CHANGELOG.md) · [参与反馈](CONTRIBUTING.md) · [隐私说明](PRIVACY.md) · [安全说明](SECURITY.md) · [第三方组件](THIRD_PARTY.md)

## 许可

本项目以 [MIT 许可证](LICENSE) 免费开源。官方版本永久免费，不定期更新。
