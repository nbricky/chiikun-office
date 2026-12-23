#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
OUT="${1:-$PWD/release}"
mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd -P)"
if [[ -n "${CHIIKUN_PORTABLE:-}" ]]; then
  cp "$CHIIKUN_PORTABLE" "$OUT/CHiiKUN_Office_V1.0_RC1_Windows_x64_Portable.exe"
else
  python3 build.py "$OUT/CHiiKUN_Office_V1.0_RC1_Windows_x64_Portable.exe"
fi
CHIIKUN_SOURCE=uninstall.c CHIIKUN_PAYLOAD="$PWD/uninstaller_marker.txt" python3 build.py "$PWD/Uninstall.exe"
CHIIKUN_SOURCE=setup.c CHIIKUN_PAYLOAD="$OUT/CHiiKUN_Office_V1.0_RC1_Windows_x64_Portable.exe" CHIIKUN_EXTRA="$PWD/Uninstall.exe" python3 build.py "$OUT/CHiiKUN_Office_V1.0_RC1_Windows_x64_Setup.exe"
