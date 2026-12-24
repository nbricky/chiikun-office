# Windows 轻量版 · 1.0.0-rc.1

2026-12-24 核对 283,648 字节 Windows x64 安装程序。内嵌 HTML 与 `src/office.html`、`windows/office.html` 逐字节相同。在 macOS 隔离 WebKit 中使用这份 HTML 打开、修改、导出合成 DOCX 和 XLSX，检查表格 C2 结果为 3，导出 ZIP 完整且 XML 含修改内容。WebKit 使用测试接口传入文件，尚未验证 Windows 的安装界面、快捷方式、文件选择器和打印。

The embedded HTML passed a local WebKit import, edit and export check with synthetic DOCX and XLSX files. Windows installation, browser integration and printing still require Windows testing. The installer is unsigned.

```text
114dcf7ec734d9b66ac6fe3500aef760ae14dc604bdd9ba14cb3cb818444cab7  CHiiKUN-Office-1.0-RC1-Windows-x64.exe
42ff942e1684491cd8b30dbb5db1f2ef3ff8b48e9a9d6af97c125502ddee5029  office.html
```

## 1.0.0-rc.1 验收记录

本页整理自 2026-12-23 随 RC1 提供的测试报告与日志。原测试使用 Linux x86_64。下表列出原报告中通过的项目及其适用范围。[复现步骤及版本](BUILD.md)

| 范围 | 原测试结果 | 如何理解 |
| --- | --- | --- |
| 编辑器初始化与计算 | 12 个阶段通过 | Node 模拟 DOM，包含合计和循环引用 |
| DOCX、XLSX 直接保存 | 通过 | 模拟浏览器文件句柄，首次选择路径，再次写回并生成实物文件 |
| 桌面读写与恢复 | 6 组通过 | Node 在临时目录实际写盘，覆盖外部修改、另存为、取消、无效输入、符号链接、两代恢复和临时文件清理 |
| 独立样本导入 | DOCX、XLSX 各 30 份通过 | 检查内容标记和选定特性，未测版面一致性 |
| 导出文件独立解析 | 通过 | ZIP CRC、XML、python-docx 与 openpyxl 检查编号、表格、图片、公式、图表、冻结、格式与验证等选定项 |
| 稀疏表格 | 100,001 条记录及 20,000 个单元格求和通过 | 数据模型计算，未测界面滚动 |
| 异常输入 | 已列样本通过 | ZIP 路径、XML 外部实体和 CSV 公式处理，参见[安全说明](SECURITY.md) |
| Windows 安装及卸载、便携启动 | 分别通过 16 和 5 个场景 | 模拟 Windows 调用，未运行真实系统界面 |
| 包结构 | Windows 载荷和 Mac 构建材料检查通过 | 仅验证文件与字节，未在 Mac 挂载镜像 |

## 正式发布前仍需验证

- Windows 和 macOS 的安装、启动、文件关联、编辑、保存、恢复、打印、PDF 阅读以及卸载。
- 用 Word 和 Excel 交叉打开真实文件副本，核对样式、分页、公式、图表和再次保存效果。
- 独立桌面宿主的打包与离线运行，网络行为检查，Windows 签名、macOS Developer ID 签名与公证。

本仓库提供[测试代码](regression/tests/)、[存储测试](desktop/test_storage.cjs)和[合成样本](tests/golden/)。本地运行日志和历史二进制产物不随源码提供。

---

## Windows RC2 便携测试版 · 2026-12-24

本次验证使用 macOS arm64 和 .NET SDK 10.0.405。运行了 .NET 核心与语言测试，并交叉编译 Windows x64 程序。复现步骤见 [native](native/README.md)。

| 检查项目 | 结果 |
| --- | --- |
| 文档与表格核心 | 267 条断言通过。覆盖 30 DOCX、30 XLSX、10 DOC、10 XLS、冲突检测和重复保存 |
| 旧件转换 | 20 份样本经编辑、另存、重开、再次保存。原件摘要不变，另核对输出的文本、单元格、公式与缓存值 |
| 语言资源 | 339 对中英文键，1,820 条 C# 断言通过。单文件中包含两套资源 |
| 程序 | 自包含的 Windows x64 GUI EXE，386 个内部条目。已比对应用和核心程序集、发布依赖与 SDK 组件 |
| 便携 ZIP | 包含可执行文件、两个合成样本、说明和许可，9 项 CRC 与内容校验通过 |

**仍需 Windows 验证**　启动、界面操作、字体输入、实际文件对话框、切换语言、恢复、PDF、打印、断网和使用 Word、Excel 复核。未签名。NSIS 安装、升级和卸载仍待测试。本版不包含安装器。

**Scope**　Core and localization tests ran on macOS. The Windows build was cross-compiled. The unsigned preview still needs real Windows startup, UI, recovery, printing, PDF, offline and interoperability tests. Installer testing is separate.

## SHA-256

```text
1f4b05822f7b116aa52bfa1b51e3cce0d5268f437c132abfe1951509c4a80daa  CHiiKUN-Office-1.0-RC2-Windows-x64.zip
2d0455da009baa94d0d6ad322c7c0dd554e9aa365334f25c45bc192a714d69f3  CHiiKUN.Office.exe
```
