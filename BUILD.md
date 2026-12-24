# 构建与测试 · Build and test

## 1.0 RC2 · Windows x64 原生版

请从 [native](native/README.md) 开始，内含 .NET 10 测试与单文件构建命令。已编译的便携版在[官网](https://www.chiikun.com/office/#download)。GitHub 的源码压缩包供开发使用。

For the Windows RC2 preview, use the [native build instructions](native/README.md). The following sections document the older RC1 hosts.

## RC1 历史实现

浏览器试用只需打开 `src/office.html`。下列命令从仓库根目录运行。建议在独立副本中操作，生成器会重写多个目录中的 HTML。

## 编辑器与文件读写回归

RC1 原始测试环境为 Linux x86_64、Python 3.12.16、Node.js 24.24.0。安装测试依赖需要访问软件源。这里记录当时使用的直接依赖版本，完整依赖树尚未锁定。

```bash
python3 -m venv .venv
. .venv/bin/activate
python3 -m pip install python-docx==1.2.0 openpyxl==3.1.5 lxml==6.1.1 Pillow==13.0.0
npm install --prefix regression --ignore-scripts --no-save --package-lock=false xml-js@1.6.11
python3 patches/build_editor.py
node regression/tests/test_core.js
python3 regression/tests/verify_ooxml.py
node desktop/test_storage.cjs
```

- 生成器从 `src/office-0.7.2.html` 和 `src/office-mac-0.7.2.html` 读取基线。功能修改请从 `patches/` 开始，避免单独编辑生成页。Git 工作副本可用 `git diff` 核对重建差异。
- 先运行 `test_core.js`。后两项检查依赖它在 `regression/tests/` 生成的 DOCX 和 XLSX。需要支持 Blob、DecompressionStream 的 Node.js。存储测试无需安装 Electron。
- `tests/golden/manifest.json` 列出随仓库提供的 60 个样本。按需执行 `python3 tests/generate_golden.py` 会重写它们，压缩包元数据可能变化。

## Windows x64 轻量启动器

原测试环境使用 Linux x86_64、GCC 14.2、支持 i386pep 的 GNU binutils 和 file。以下命令构建轻量版并运行模拟测试。请使用当前源码生成的载荷。

```bash
unset CHIIKUN_PORTABLE
bash windows/test_installers.sh "$PWD/release"
bash windows/test.sh
```

产物位于 `release/`，依赖用户电脑已有的 Edge 或 Chrome。安装器和启动器测试使用模拟系统调用，仍需在 Windows 实测安装、浏览器读写、更新和卸载。

## macOS 本机构建

在安装 Xcode Command Line Tools 的 Mac 上，以普通用户运行以下命令。

```bash
bash installer/Install.command
```

脚本校验 `installer/SHA256SUMS`、编译 Swift、执行本机签名、生成并挂载检查 DMG。结果与构建日志保存在下载目录。脚本的本机签名只用于开发验证。变更校验清单中的源文件后，请审阅变更并重新计算对应摘要。保留系统安全检查。

`make_bootstrap_dmg.py` 依赖 libarchive，用于封装构建材料。要得到可运行的 Mac 应用，需要完成上述本机构建。

## Electron 桌面宿主

`desktop/package.json` 包含 Windows NSIS 和 Mac DMG 的目标配置。Electron 和 electron-builder 的版本及锁文件尚待确定。当前可单独验证存储模块。桌面打包、运行时离线测试和签名验收仍待完成。
