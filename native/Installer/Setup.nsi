Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!ifndef NATIVE_EXE
 !error "Pass /DNATIVE_EXE=<actual tested WPF publish EXE>; never substitute an HTML launcher."
!endif
!ifndef SETUP_OUT
 !define SETUP_OUT "CHiiKUN_Office_Native_RC2_x64_Setup.exe"
!endif

Name "CHiiKUN Office (Native RC2)"
OutFile "${SETUP_OUT}"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\CHiiKUN\Office"
InstallDirRegKey HKCU "Software\CHiiKUN\OfficeNative" "InstallLocation"
ShowInstDetails show
ShowUninstDetails show
SetCompressor /SOLID lzma

!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_LANGDLL_ALWAYSSHOW
!define MUI_LANGDLL_WINDOWTITLE "CHiiKUN Office Setup / 安装语言"
!define MUI_LANGDLL_INFO "Please select a language / 请选择安装语言："
!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "Software\CHiiKUN\OfficeNative"
!define MUI_LANGDLL_REGISTRY_VALUENAME "InstallerLanguage"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\CHiiKUN.Office.exe"
!define MUI_FINISHPAGE_RUN_TEXT "$(LaunchAppText)"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

; English first so non-Chinese Windows defaults to English; Simplified Chinese Windows auto-matches SimpChinese.
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_RESERVEFILE_LANGDLL

LangString SecMainName ${LANG_ENGLISH} "CHiiKUN Office (Native)"
LangString SecMainName ${LANG_SIMPCHINESE} "CHiiKUN Office 原生版"
LangString LaunchAppText ${LANG_ENGLISH} "Launch CHiiKUN Office now"
LangString LaunchAppText ${LANG_SIMPCHINESE} "安装完成后立即运行 CHiiKUN Office"
LangString DetailInstalling ${LANG_ENGLISH} "Installing native office application..."
LangString DetailInstalling ${LANG_SIMPCHINESE} "正在写入原生办公程序..."
LangString DetailShortcuts ${LANG_ENGLISH} "Creating shortcuts..."
LangString DetailShortcuts ${LANG_SIMPCHINESE} "正在创建快捷方式..."
LangString DetailUninstalling ${LANG_ENGLISH} "Removing CHiiKUN Office program files (keeping user documents and local data)..."
LangString DetailUninstalling ${LANG_SIMPCHINESE} "正在移除 CHiiKUN Office 程序文件（保留用户文档和本地数据）..."
LangString UninstallDisplayName ${LANG_ENGLISH} "CHiiKUN Office Native"
LangString UninstallDisplayName ${LANG_SIMPCHINESE} "CHiiKUN Office 原生版"

Function .onInit
 !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
 !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Section "$(SecMainName)" SecMain
 SetOutPath "$INSTDIR"
 DetailPrint "$(DetailInstalling)"
 File /oname=CHiiKUN.Office.exe "${NATIVE_EXE}"
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 DetailPrint "$(DetailShortcuts)"
 CreateDirectory "$SMPROGRAMS\CHiiKUN Office"
 CreateShortcut "$SMPROGRAMS\CHiiKUN Office\CHiiKUN Office.lnk" "$INSTDIR\CHiiKUN.Office.exe"
 CreateShortcut "$DESKTOP\CHiiKUN Office.lnk" "$INSTDIR\CHiiKUN.Office.exe"
 WriteRegStr HKCU "Software\CHiiKUN\OfficeNative" "InstallLocation" "$INSTDIR"
 WriteRegStr HKCU "Software\CHiiKUN\OfficeNative" "InstallerLanguage" "$LANGUAGE"
 WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "DisplayName" "$(UninstallDisplayName)"
 WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "DisplayVersion" "1.0.0-rc.2"
 WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "Publisher" "Ningbo CHiiKUN Information Technology Co., Ltd."
 WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "UninstallString" '"$INSTDIR\Uninstall.exe"'
 WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "InstallLocation" "$INSTDIR"
 WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "NoModify" 1
 WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative" "NoRepair" 1
SectionEnd

Section "Uninstall"
 DetailPrint "$(DetailUninstalling)"
 Delete "$INSTDIR\CHiiKUN.Office.exe"
 Delete "$SMPROGRAMS\CHiiKUN Office\CHiiKUN Office.lnk"
 Delete "$DESKTOP\CHiiKUN Office.lnk"
 RMDir "$SMPROGRAMS\CHiiKUN Office"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
 DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CHiiKUNOfficeNative"
 DeleteRegKey HKCU "Software\CHiiKUN\OfficeNative"
 ; Never remove user documents, settings, or local recovery directory.
SectionEnd
