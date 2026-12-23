#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
python3 build.py build/office_test.exe
cat > build/mock_payload.s <<'ASM'
.section .rodata,"a"
.globl office_html,office_html_end
office_html:
.incbin "office.html"
office_html_end:
.section .note.GNU-stack,"",@progbits
ASM
as --64 -o build/mock_payload.o build/mock_payload.s
gcc -O2 -o build/mock build/launcher.o build/mock_payload.o mock.c
./build/mock
file build/office_test.exe
objdump -p build/office_test.exe | grep -E 'DLL Name|Subsystem|DIR64'
