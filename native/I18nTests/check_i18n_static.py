#!/usr/bin/env python3
"""Static i18n regression verification for CHiiKUN Office Native RC2 (PC).

Zero third-party dependencies; runs on Windows, macOS, and Linux with Python 3.
Note: Static checks do NOT replace real Windows compilation, GUI, or NSIS tests.
"""
from __future__ import annotations

import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
APP_DIR = ROOT / "App"
CORE_DIR = ROOT / "Core"
RES_DIR = APP_DIR / "Resources"
ZH_PATH = RES_DIR / "strings.zh-CN.json"
EN_PATH = RES_DIR / "strings.en.json"
CSPROJ_PATH = APP_DIR / "CHiiKUN.Office.csproj"
NSI_PATH = ROOT / "Installer" / "Setup.nsi"
I18N_TESTS_DIR = ROOT / "I18nTests"

PLACEHOLDER_RX = re.compile(r"\{(\d+)(?:,[^}:]+)?(?::[^}]+)?\}")
CJK_RX = re.compile(r"[\u4e00-\u9fff]")
BANNED_APIS = ("WebView2", "Process.Start(", "HttpClient", "WebBrowser", "window.chrome", "httpClient")
CS_TOKEN_RX = re.compile(r'(?s)/\*.*?\*/|//[^\n]*|@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'')


def load_json_no_duplicates(path: Path) -> dict[str, str]:
    raw = path.read_text(encoding="utf-8")

    def hook(pairs: list[tuple[str, object]]) -> dict[str, str]:
        result: dict[str, str] = {}
        for k, v in pairs:
            if k in result:
                raise AssertionError(f"Duplicate JSON key '{k}' in {path.name}")
            if not isinstance(k, str) or not isinstance(v, str):
                raise AssertionError(f"Non-string entry '{k}' in {path.name}")
            result[k] = v
        return result

    data = json.loads(raw, object_pairs_hook=hook)
    if not isinstance(data, dict):
        raise AssertionError(f"Root of {path.name} must be a JSON object")
    return data


def extract_placeholders(text: str, key: str, lang: str) -> set[str]:
    stripped = text.replace("{{", "").replace("}}", "")
    found = set(PLACEHOLDER_RX.findall(stripped))
    remainder = PLACEHOLDER_RX.sub("", stripped)
    if "{" in remainder or "}" in remainder:
        raise AssertionError(f"Malformed brace placeholder in {lang} key '{key}': {text!r}")
    return found


def strip_cs_comments(raw: str) -> str:
    return re.sub(r"(?s)/\*.*?\*/|//[^\n]*", "", raw)


def decode_cs_regular_literal(inner: str) -> str:
    def repl(m: re.Match[str]) -> str:
        esc = m.group(1)
        simple = {"n": "\n", "r": "\r", "t": "\t", '"': '"', "\\": "\\", "0": "\0", "'": "'"}
        if esc in simple:
            return simple[esc]
        if esc.startswith("u") and len(esc) == 5:
            return chr(int(esc[1:], 16))
        if esc.startswith("U") and len(esc) == 9:
            return chr(int(esc[1:], 16))
        return m.group(0)

    return re.sub(r'\\(u[0-9a-fA-F]{4}|U[0-9a-fA-F]{8}|.)', repl, inner)


def extract_string_literals(raw: str) -> list[str]:
    code = strip_cs_comments(raw)
    literals: list[str] = []
    for m in re.finditer(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\])*"', code):
        tok = m.group(0)
        if tok.startswith('@"'):
            literals.append(tok[2:-1].replace('""', '"'))
        else:
            literals.append(decode_cs_regular_literal(tok[1:-1]))
    return literals


def check_balanced_delimiters(path: Path) -> None:
    raw = path.read_text(encoding="utf-8")
    for banned in BANNED_APIS:
        if banned in raw:
            raise AssertionError(f"Banned API token '{banned}' found in {path.relative_to(ROOT)}")
    cleaned = CS_TOKEN_RX.sub(
        lambda m: "\n" * m.group().count("\n") + " " * (len(m.group()) - m.group().count("\n")),
        raw,
    )
    stk: list[str] = []
    for i, c in enumerate(cleaned):
        if c in "([{":
            stk.append(c)
        elif c in ")]}":
            if not stk or "([{".index(stk[-1]) != ")]}".index(c):
                line = cleaned.count("\n", 0, i) + 1
                raise AssertionError(f"Unbalanced delimiter '{c}' in {path.relative_to(ROOT)}:{line}")
            stk.pop()
    if stk:
        raise AssertionError(f"Unclosed delimiters {stk} in {path.relative_to(ROOT)}")


def check_resources() -> tuple[dict[str, str], dict[str, str]]:
    zh = load_json_no_duplicates(ZH_PATH)
    en = load_json_no_duplicates(EN_PATH)
    assert len(zh) > 0, "zh-CN resource table is empty"

    zh_keys = set(zh.keys())
    en_keys = set(en.keys())
    missing_in_en = sorted(zh_keys - en_keys)
    missing_in_zh = sorted(en_keys - zh_keys)
    assert not missing_in_en, f"Keys missing in strings.en.json: {missing_in_en}"
    assert not missing_in_zh, f"Keys missing in strings.zh-CN.json: {missing_in_zh}"

    for key in sorted(zh_keys):
        assert zh[key].strip() != "", f"Empty zh-CN value for key '{key}'"
        assert en[key].strip() != "", f"Empty en value for key '{key}'"
        ph_zh = extract_placeholders(zh[key], key, "zh-CN")
        ph_en = extract_placeholders(en[key], key, "en")
        assert ph_zh == ph_en, f"Placeholder mismatch for '{key}': zh={ph_zh} vs en={ph_en}"

    print(f"PASS resources: {len(zh)} keys matched between zh-CN and en with valid placeholders")
    return zh, en


def check_app_references_and_hardcoded_cjk(zh: dict[str, str], en: dict[str, str]) -> None:
    app_files = sorted(APP_DIR.glob("*.cs"))
    assert app_files, "No C# files found in App/"

    referenced_keys: set[str] = set()
    all_keys = set(zh.keys())

    # Patterns that pass localization keys directly in App/*.cs
    key_patterns = [
        re.compile(r'\bLoc\.T\(\s*"([^"]+)"'),
        re.compile(r'\bLoc\.F\(\s*"([^"]+)"'),
        re.compile(r'\bLoc\.FLang\(\s*[^,]+,\s*"([^"]+)"'),
        re.compile(r'\bNav\(\s*"([^"]+)"'),
        re.compile(r'\bB\(\s*"([^"]+)"'),
        re.compile(r'\bAddGroup\(\s*"([^"]+)"'),
        re.compile(r'\bS\(\s*"([^"]+)"'),
        re.compile(r'\bAsk\(\s*"([^"]+)"\s*,\s*"([^"]+)"'),
        re.compile(r'\blastErrorKey\s*=\s*"([^"]+)"'),
        re.compile(r'\bnew\(\s*"[^"]+"\s*,\s*(?:true|false)\s*,\s*"([^"]+)"'),
        re.compile(r'\(\s*"[^"]+"\s*,\s*"((?:numfmt|dialog\.page_paper)[^"]+)"\s*\)'),
        re.compile(r'"(lang\.(?:zh_cn|en))"'),
        re.compile(r'"(core\.err\.missing_part(?:_prefix)?)"'),
        re.compile(r'"(pdf\.(?:prev_page|next_page|zoom_in|zoom_out|fit_window|print_current))"'),
    ]

    allowed_cjk_literals = {"中文"}

    for cs in app_files:
        check_balanced_delimiters(cs)
        raw = cs.read_text(encoding="utf-8")
        code = strip_cs_comments(raw)

        for rx in key_patterns:
            for m in rx.finditer(code):
                for grp in m.groups():
                    if grp is not None:
                        referenced_keys.add(grp)

        # Dynamic template name key: "template." + templateId + ".name"
        if cs.name == "TemplatesCatalog.cs":
            for m in re.finditer(r'new\(\s*"([a-z0-9_]+)"\s*,\s*(?:true|false)\s*,\s*"([^"]+)"', code):
                referenced_keys.add(m.group(2))

        for lit in extract_string_literals(raw):
            if CJK_RX.search(lit) and lit not in allowed_cjk_literals:
                raise AssertionError(f"Hardcoded CJK string literal {lit!r} found in {cs.relative_to(ROOT)}")

    unknown_keys = sorted(referenced_keys - all_keys)
    assert not unknown_keys, f"Unknown localization keys referenced in App/*.cs: {unknown_keys}"

    non_core_keys = {k for k in all_keys if not k.startswith("core.err.")}
    unused_keys = sorted(non_core_keys - referenced_keys)
    assert not unused_keys, f"Unused non-core localization keys in strings.*.json: {unused_keys}"

    # Verify every core.err.* zh-CN string corresponds to a real string in Core/*.cs
    core_text = "\n".join(p.read_text(encoding="utf-8") for p in sorted(CORE_DIR.glob("*.cs")))
    for k, zh_val in zh.items():
        if not k.startswith("core.err.") or k in ("core.err.missing_part", "core.err.missing_part_prefix"):
            continue
        assert f'"{zh_val}"' in core_text, f"Core error key '{k}' ({zh_val!r}) not found in Core/*.cs"

    print(
        f"PASS App/*.cs: {len(referenced_keys)} UI keys verified, 0 unknown, 0 unused, "
        f"0 leaked hardcoded CJK UI strings"
    )


def check_csproj() -> None:
    tree = ET.parse(CSPROJ_PATH)
    root = tree.getroot()
    assert root.findall(".//PackageReference") == [], "App csproj must not add third-party PackageReference"
    embeds = {
        e.attrib.get("LogicalName"): e.attrib.get("Include")
        for e in root.findall(".//EmbeddedResource")
    }
    expected = {
        "CHiiKUN.Office.Resources.strings.zh-CN.json",
        "CHiiKUN.Office.Resources.strings.en.json",
    }
    assert expected.issubset(embeds.keys()), f"Missing embedded language resources in csproj: {expected - set(embeds.keys())}"
    assert root.findtext(".//PublishSingleFile") == "true", "PublishSingleFile must remain true"
    assert root.findtext(".//SelfContained") == "true", "SelfContained must remain true"
    print("PASS App/CHiiKUN.Office.csproj: embedded zh-CN/en resources, single-file, zero external packages")


def check_i18n_tests_cs() -> None:
    csproj = I18N_TESTS_DIR / "CHiiKUN.Office.I18nTests.csproj"
    ET.parse(csproj)
    for cs in sorted(I18N_TESTS_DIR.glob("*.cs")):
        check_balanced_delimiters(cs)
    print("PASS I18nTests C# project XML and balanced delimiters")


def check_nsis() -> None:
    raw_bytes = NSI_PATH.read_bytes()
    has_bom = raw_bytes.startswith(b"\xef\xbb\xbf")
    text = raw_bytes.decode("utf-8-sig")

    required_directives = [
        "Unicode true",
        '!include "MUI2.nsh"',
        '!insertmacro MUI_PAGE_WELCOME',
        '!insertmacro MUI_PAGE_DIRECTORY',
        '!insertmacro MUI_PAGE_INSTFILES',
        '!insertmacro MUI_PAGE_FINISH',
        '!insertmacro MUI_UNPAGE_CONFIRM',
        '!insertmacro MUI_UNPAGE_INSTFILES',
        '!insertmacro MUI_LANGUAGE "English"',
        '!insertmacro MUI_LANGUAGE "SimpChinese"',
        '!insertmacro MUI_RESERVEFILE_LANGDLL',
        '!insertmacro MUI_LANGDLL_DISPLAY',
        '!insertmacro MUI_UNGETLANGUAGE',
        'MUI_FINISHPAGE_RUN',
        'MUI_FINISHPAGE_RUN_TEXT',
        'MUI_LANGDLL_REGISTRY_VALUENAME',
    ]
    for directive in required_directives:
        assert directive in text, f"Missing NSIS directive '{directive}' in Setup.nsi"

    # Official MUI2 order: all MUI_PAGE_* / MUI_UNPAGE_* must appear before MUI_LANGUAGE
    last_page_idx = max(text.rfind("MUI_PAGE_"), text.rfind("MUI_UNPAGE_"))
    first_lang_idx = text.find("!insertmacro MUI_LANGUAGE")
    assert last_page_idx < first_lang_idx, "MUI_LANGUAGE must come after all MUI_PAGE_* / MUI_UNPAGE_* macros"

    # Verify LangString coverage for both English and SimpChinese
    lang_defs: dict[str, set[str]] = {}
    for m in re.finditer(r'^\s*LangString\s+(\w+)\s+\$\{(LANG_ENGLISH|LANG_SIMPCHINESE)\}\s+"([^"]+)"', text, re.M):
        name, lang, val = m.group(1), m.group(2), m.group(3)
        assert val.strip() != "", f"Empty NSIS LangString {name} ({lang})"
        lang_defs.setdefault(name, set()).add(lang)

    assert lang_defs, "No LangString definitions found in Setup.nsi"
    for name, langs in lang_defs.items():
        assert langs == {"LANG_ENGLISH", "LANG_SIMPCHINESE"}, f"Incomplete NSIS LangString '{name}': {langs}"

    for ref in re.findall(r"\$\((\w+)\)", text):
        assert ref in lang_defs, f"NSIS LangString reference '$({ref})' is not defined"

    # Safety check: uninstall must not use recursive RMDir /r
    uninstall_part = text.split('Section "Uninstall"', 1)[1]
    assert "RMDir /r" not in uninstall_part and "RMDir /R" not in uninstall_part, "Unsafe recursive RMDir in Uninstall section"

    print(
        f"PASS Installer/Setup.nsi: bilingual MUI2 (English + SimpChinese), "
        f"{len(lang_defs)} LangStrings verified, safe uninstall, utf8_bom={has_bom}"
    )


def main() -> int:
    zh, en = check_resources()
    check_app_references_and_hardcoded_cjk(zh, en)
    check_csproj()
    check_i18n_tests_cs()
    check_nsis()
    print("ALL STATIC I18N CHECKS PASSED (static verification only; Windows build/GUI/NSIS tests still required)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
