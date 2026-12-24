# CHiiKUN Office 1.0 RC2

[English](README.en.md) · [下载 Windows x64 便携测试版](https://www.chiikun.com/office/?lang=zh#download) · [源码 ZIP](https://github.com/nbricky/chiikun-office/archive/refs/heads/main.zip) · [构建](BUILD.md) · [验收记录](TEST_REPORT.md)

CHiiKUN Office 是免费开源的本地办公工具。RC2 采用 C# 和 WPF，支持简体中文和英文。Windows 便携包内含 .NET 桌面运行环境，无需浏览器或 Microsoft Office，无需注册。

**测试范围**　已在 macOS 交叉编译并验证文档读写核心。Windows 真机启动、界面操作、PDF、打印和断网运行待验证。程序未签名。如果系统拦截，请保留系统安全设置并停止运行。在副本上试用，重要文件请独立备份。

## 先试一个旧文件

1. 下载官网的便携 ZIP，完整解压到新目录。阅读许可后打开 `CHiiKUN.Office.exe`，检查标题栏中的 **Native 1.0 RC2**。原 RC1 快捷方式仍打开旧版。
2. 按 **Ctrl+O** 选择 `samples/doc-01.doc` 或 `samples/sheet-01.xls`。前者正文含 `CHIIKUN-DOC-01`，后者的 C2 应为 3。
3. 编辑后按 **Ctrl+S**，选择新文件名保存。重新打开核对内容。同一会话再次保存会更新所选文件。用 **Ctrl+Shift+S** 另存副本。

| 格式 | 本版用途 | 需要核对 |
| --- | --- | --- |
| DOC、XLS | 导入常见 Word 97–2003 正文和 Excel BIFF8 单元格，保存为 DOCX、XLSX | 部分简单公式可转换，其他公式可能仅保留缓存值。加密文档、宏、图片与复杂排版不保证保留 |
| DOCX、XLSX | 本地打开、编辑和保存 | 复杂样式、分页、图表和高级公式可能变化 |
| PDF | 调用 Windows 本机 PDF 接口阅读 | 不含 PDF 编辑。显示和打印仍待实机验证 |
| TXT、CSV、TSV | 导入文本或表格 | 请检查编码和分隔符 |

RC2 尚未覆盖 RC1 全部操作。旧版工作区和私有恢复格式请先在 RC1 导出为 DOCX 或 XLSX。关闭程序后可移除解压目录，设置和恢复数据可能仍保留在本机。

## 源码导览

- [原生应用](native/App/) · [读写和公式](native/Core/) · [文档测试](native/Tests/) · [语言测试](native/I18nTests/) · [合成样本](native/verification/)
- [原生版构建与限制](native/) · [更新记录](CHANGELOG.md) · [隐私](PRIVACY.md) · [反馈](CONTRIBUTING.md) · [安全](SECURITY.md)
- RC1 参考实现保留在 [浏览器编辑器](src/)、[旧 Windows 启动器](windows/)、[Mac 宿主](installer/)、[桌面宿主](desktop/) 和 [回归基线](regression/)。这些目录不参与 RC2 便携包构建。

项目源码采用 [MIT](LICENSE)，官方版本永久免费，不定期更新。下载包内的运行库适用各自的[组件许可](THIRD_PARTY.md)。
