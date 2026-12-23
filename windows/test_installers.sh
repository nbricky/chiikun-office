#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
OUT="${1:-$PWD/release}"
bash build_all.sh "$OUT"
OUT="$(cd "$OUT" && pwd -P)"
gcc -c setup.c -o build/setup_test.o -std=c11 -Os -mabi=ms -mno-red-zone -fshort-wchar -fPIE -fno-stack-protector -fno-builtin
gcc -c uninstall.c -o build/uninstall_test.o -std=c11 -Os -mabi=ms -mno-red-zone -fshort-wchar -fPIE -fno-stack-protector -fno-builtin
cat > build/mock_setup_payload.s <<ASM
.section .rodata,"a"
.globl office_html,office_html_end,uninstall_payload,uninstall_payload_end
office_html:
.incbin "$OUT/CHiiKUN_Office_V1.0_RC1_Windows_x64_Portable.exe"
office_html_end:
uninstall_payload:
.incbin "Uninstall.exe"
uninstall_payload_end:
.section .note.GNU-stack,"",@progbits
ASM
as --64 -o build/mock_setup_payload.o build/mock_setup_payload.s
gcc -O2 -o build/setup_mock build/setup_test.o build/mock_setup_payload.o mock_installer.c
gcc -O2 -o build/uninstall_mock build/uninstall_test.o mock_installer.c
./build/setup_mock
./build/uninstall_mock uninst
