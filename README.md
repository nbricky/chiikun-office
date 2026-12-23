# CHiiKUN Office

[English](README.en.md) · [下载源码 ZIP](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [构建与测试](BUILD.md) · [验收记录](TEST_REPORT.md)

CHiiKUN Office 是一款面向日常写作、制表和 PDF 阅读的本地办公工具。无需注册账号，文档直接保存为 DOCX，表格直接保存为 XLSX。

**当前为 1.0.0-rc.1 源码预览。** 建议先用文件副本体验。Windows 和 macOS 的真机验收、独立安装包和正式签名仍在准备中。

## 三步试用

1. 下载并解压源码 ZIP，在 `src` 目录找到 [office.html](src/office.html)。
2. 用支持本地文件读写的新版 Edge 或 Chrome 打开解压后的 HTML。GitHub 文件页用于查看代码。浏览器版无需编译。
3. 新建一份文档或工作簿，按 **Ctrl+S** 或 **⌘S** 选择位置。输入新内容再保存，用另一个阅读器打开刚才的文件确认结果。

同一会话再次保存会写回所选文件。按 **Ctrl+Shift+S** 或 **⌘Shift+S** 可另存为。打开外部文件后首次保存、重新启动后保存，可能需要重新选择路径。若浏览器没有写入权限，请先保留恢复副本并确认目标文件已写入。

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
