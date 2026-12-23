#!/bin/bash
# CHiiKUN Office V1.0 RC1 : local native build + verified disk image.
# Read-only source; never disable Gatekeeper, remove quarantine, or run as root.
set -Eeuo pipefail
umask 077
HERE="$(cd "$(dirname "$0")" && pwd -P)"
SRC="$HERE/NativeSource"
MODE="local"
if [[ "${1:-}" == "--release" ]]; then MODE="release"; shift; fi
if [[ $# -ne 0 ]]; then echo "Usage: bash Install.command [--release]"; exit 2; fi
if [[ "$(uname -s)" != Darwin ]]; then echo "请在 macOS 上运行此安装构建脚本。"; exit 1; fi
if [[ "$(id -u)" == 0 ]]; then echo "请使用普通 Mac 用户运行，不要加 sudo。"; exit 1; fi
if ! /usr/bin/xcode-select -p >/dev/null 2>&1 || ! /usr/bin/xcrun --find swiftc >/dev/null 2>&1; then
  echo "缺少 Apple Xcode / Command Line Tools。请先运行 xcode-select --install，安装完成后重试。"
  exit 1
fi
ARCH="$(uname -m)"
if [[ "$(/usr/sbin/sysctl -in hw.optional.arm64 2>/dev/null || true)" == 1 ]]; then ARCH=arm64; fi
case "$ARCH" in arm64|x86_64) ;; *) echo "不支持的架构：$ARCH"; exit 1;; esac
if [[ "$MODE" == release ]]; then
  : "${CHIIKUN_SIGN_IDENTITY:?请设置 Developer ID Application 签名身份}"
  : "${CHIIKUN_NOTARY_PROFILE:?请设置已创建的 notarytool 钥匙串配置名}"
  if [[ "$CHIIKUN_SIGN_IDENTITY" != "Developer ID Application:"* ]]; then echo "发布模式要求 Developer ID Application 签名身份。"; exit 1; fi
fi
echo "CHiiKUN Office V1.0 RC1 | $ARCH | $MODE"
echo "Ningbo CHiiKUN Information Technology Co., Ltd."
cd "$HERE"
/usr/bin/shasum -a 256 -c SHA256SUMS
OUT="$HOME/Downloads"
mkdir -p "$OUT"
SUFFIX="$ARCH"
if [[ "$MODE" == release ]]; then SUFFIX="$ARCH-notarized"; fi
FINAL="$OUT/CHiiKUN_Office_V1.0_RC1_macOS_${SUFFIX}.dmg"
if [[ -e "$FINAL" ]]; then FINAL="$OUT/CHiiKUN_Office_V1.0_RC1_macOS_${SUFFIX}_$(date +%Y%m%d-%H%M%S)_$$.dmg"; fi
TMP="$(/usr/bin/mktemp -d "$OUT/.chiikun-build.XXXXXXXX")"
LOG="$OUT/CHiiKUN_Office_V1.0_RC1_build_$(date +%Y%m%d-%H%M%S)_$$.log"
MOUNT="$TMP/Mount"
ATTACHED=0
cleanup() {
  if [[ "$ATTACHED" == 1 ]]; then /usr/bin/hdiutil detach "$MOUNT" || { echo "请手动弹出 $MOUNT，构建临时目录保留。"; return; }; fi
  /bin/rm -rf -- "$TMP"
}
trap cleanup EXIT
trap 'printf "\n构建失败：第 %s 行；请发送完整日志：%s\n" "$LINENO" "$LOG" >&2' ERR
# Tee diagnostics to a user-readable log while preserving command failures.
exec > >(/usr/bin/tee "$LOG") 2>&1
echo "[1/5] 编译原生 AppKit / WKWebView / PDFKit..."
STAGE="$TMP/Distribution"
APP="$STAGE/CHiiKUN Office.app"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$MOUNT"
/usr/bin/xcrun swiftc -swift-version 5 -O -sdk "$(/usr/bin/xcrun --sdk macosx --show-sdk-path)" -target "$ARCH-apple-macos12.0" "$SRC/main.swift" -framework AppKit -framework WebKit -framework PDFKit -framework UniformTypeIdentifiers -o "$APP/Contents/MacOS/CHiiKUNOffice"
/bin/cp "$SRC/Info.plist" "$APP/Contents/"
/bin/cp "$SRC/Office.icns" "$SRC/source/office.html" "$APP/Contents/Resources/"
printf 'APPL????' > "$APP/Contents/PkgInfo"
/usr/bin/plutil -lint "$APP/Contents/Info.plist"
/usr/bin/file "$APP/Contents/MacOS/CHiiKUNOffice"
/usr/bin/xcrun lipo -verify_arch "$ARCH" "$APP/Contents/MacOS/CHiiKUNOffice"
echo "[2/5] 签名并校验应用..."
notarize() {
  local target="$1" json="$TMP/notary.json"
  /usr/bin/xcrun notarytool submit "$target" --keychain-profile "$CHIIKUN_NOTARY_PROFILE" --wait --output-format json > "$json"
  /bin/cat "$json"
  [[ "$(/usr/bin/plutil -extract status raw -o - "$json")" == Accepted ]]
}
if [[ "$MODE" == release ]]; then
  /usr/bin/codesign --force --options runtime --timestamp --sign "$CHIIKUN_SIGN_IDENTITY" "$APP"
  /usr/bin/ditto -c -k --keepParent "$APP" "$TMP/App.zip"
  notarize "$TMP/App.zip"
  /usr/bin/xcrun stapler staple "$APP"
  /usr/bin/xcrun stapler validate "$APP"
  /usr/sbin/spctl --assess --type execute --verbose=4 "$APP"
else
  /usr/bin/codesign --force --sign - "$APP"
fi
/usr/bin/codesign --verify --deep --strict --verbose=2 "$APP"
echo "[3/5] 创建标准 HFS+ UDZO 拖拽式安装镜像..."
/bin/ln -s /Applications "$STAGE/Applications"
/bin/cp "$HERE/Drag_Install.txt" "$STAGE/Read_Me.txt"
IMAGE="$TMP/CHiiKUN_Office.dmg"
/usr/bin/hdiutil create -volname "CHiiKUN Office 1.0 RC1" -srcfolder "$STAGE" -fs HFS+ -format UDZO "$IMAGE"
if [[ "$MODE" == release ]]; then
  /usr/bin/codesign --force --timestamp --sign "$CHIIKUN_SIGN_IDENTITY" "$IMAGE"
  notarize "$IMAGE"
  /usr/bin/xcrun stapler staple "$IMAGE"
  /usr/bin/xcrun stapler validate "$IMAGE"
  /usr/sbin/spctl --assess --type open --context context:primary-signature --verbose=4 "$IMAGE"
fi
echo "[4/5] 校验 DMG 并进行实际挂载回读..."
/usr/bin/hdiutil verify "$IMAGE"
/usr/bin/hdiutil attach -readonly -nobrowse -mountpoint "$MOUNT" "$IMAGE"
ATTACHED=1
/usr/bin/codesign --verify --deep --strict --verbose=2 "$MOUNT/CHiiKUN Office.app"
[[ "$(/usr/bin/readlink "$MOUNT/Applications")" == /Applications ]]
/usr/bin/cmp "$APP/Contents/Resources/office.html" "$MOUNT/CHiiKUN Office.app/Contents/Resources/office.html"
/usr/bin/hdiutil detach "$MOUNT"
ATTACHED=0
echo "[5/5] 成品..."
/bin/mv "$IMAGE" "$FINAL"
/usr/bin/shasum -a 256 "$FINAL" > "$FINAL.sha256"
echo "完成：$FINAL"
echo "日志：$LOG"
if [[ "$MODE" == local ]]; then echo "本机开发用 ad-hoc 签名；不是 Apple 公证发布版。"; fi
echo "打开生成的镜像，将 CHiiKUN Office 拖入 Applications 后启动。"
/usr/bin/open "$FINAL" || echo "请从下载文件夹手动打开成品 DMG。"
