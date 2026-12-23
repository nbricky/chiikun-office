# 第三方组件 · Third-party components

下表记录 RC1 的依赖范围。仓库包含项目源码、应用图标和合成测试资料。仓库不附带操作系统、浏览器、Electron 运行时或包管理器安装目录。

| 用途 | 组件 | 来源与许可核对入口 |
| --- | --- | --- |
| 浏览器与 Windows 轻量版 | Edge 或 Chrome | 使用本机浏览器提供的功能，参阅所用浏览器的许可条款 |
| Mac 原生宿主 | Swift、AppKit、WebKit、PDFKit | 通过 Apple 开发工具及系统框架提供 |
| 引导镜像与 Windows 构建工具 | libarchive、GCC、GNU binutils | [libarchive](https://github.com/libarchive/libarchive)、[GCC](https://gcc.gnu.org/)、[binutils](https://www.gnu.org/software/binutils/) |
| 独立桌面宿主 | Electron、electron-builder | [Electron](https://github.com/electron/electron)、[electron-builder](https://github.com/electron-userland/electron-builder)，版本待锁定 |
| 回归测试 | Node.js、xml-js | [Node.js](https://github.com/nodejs/node)、[xml-js](https://www.npmjs.com/package/xml-js) |
| 生成与解析合成样本 | Python、python-docx、openpyxl、Pillow、lxml、ReportLab 生成的 PDF 样本 | [Python](https://www.python.org/)、[python-docx](https://pypi.org/project/python-docx/)、[openpyxl](https://pypi.org/project/openpyxl/)、[Pillow](https://pypi.org/project/Pillow/)、[lxml](https://pypi.org/project/lxml/)、[ReportLab](https://pypi.org/project/reportlab/) |

测试版本见[构建文档](BUILD.md)。发布独立安装包前，仍需依据最终锁文件与包内实际内容核对第三方许可和随附声明。
