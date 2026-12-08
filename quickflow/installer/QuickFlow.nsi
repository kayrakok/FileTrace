; QuickFlow installer (NSIS 3, Unicode). Per-user install: no administrator rights needed.
; Build: makensis -DVERSION=1.0.0 -DSOURCE_DIR=<publish folder> -DOUT_FILE=<setup.exe> installer/QuickFlow.nsi
; Silent: Setup.exe /S [/AUTOSTART=0|1] [/D=C:\path]   Uninstall silently: Uninstall.exe /S [/REMOVEDATA]

Unicode true
SetCompressor /SOLID lzma
RequestExecutionLevel user
ManifestDPIAware true

!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!ifndef SOURCE_DIR
  !error "SOURCE_DIR must point to the self-contained publish folder"
!endif
!ifndef OUT_FILE
  !define OUT_FILE "QuickFlow-${VERSION}-Setup-x64.exe"
!endif

!define APP "QuickFlow"
!define PUBLISHER "kayrakok"
!define EXE "QuickFlow.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\QuickFlow"
!define RUN_KEY "Software\Microsoft\Windows\CurrentVersion\Run"

Name "${APP}"
OutFile "${OUT_FILE}"
InstallDir "$LOCALAPPDATA\Programs\${APP}"
InstallDirRegKey HKCU "${UNINST_KEY}" "InstallLocation"
BrandingText "${APP} ${VERSION}"

VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "${APP}"
VIAddVersionKey /LANG=1033 "CompanyName" "${PUBLISHER}"
VIAddVersionKey /LANG=1033 "FileDescription" "${APP} Setup"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Copyright (c) 2026 ${PUBLISHER}"

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

!define MUI_ICON "${SOURCE_DIR}\QuickFlow.ico"
!define MUI_UNICON "${SOURCE_DIR}\QuickFlow.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--studio"

Var AutoStart
Var AutoStartBox
Var RemoveData
Var RemoveDataBox

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${SOURCE_DIR}\LICENSE.txt"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE DirLeave
!insertmacro MUI_PAGE_DIRECTORY
Page custom OptionsPage OptionsLeave
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
UninstPage custom un.OptionsPage un.OptionsLeave
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Turkish"
!insertmacro MUI_LANGUAGE "English"

LangString OptTitle ${LANG_TURKISH} "Seçenekler"
LangString OptTitle ${LANG_ENGLISH} "Options"
LangString OptSub ${LANG_TURKISH} "QuickFlow'un nasıl başlayacağını seçin."
LangString OptSub ${LANG_ENGLISH} "Choose how QuickFlow starts."
LangString OptAutostart ${LANG_TURKISH} "Windows ile birlikte başlat (önerilir; Alt+Space her zaman hazır olur)"
LangString OptAutostart ${LANG_ENGLISH} "Start with Windows (recommended; Alt+Space is always ready)"
LangString UnOptTitle ${LANG_TURKISH} "Verileriniz"
LangString UnOptTitle ${LANG_ENGLISH} "Your data"
LangString UnOptSub ${LANG_TURKISH} "Notlarınız, pano geçmişiniz ve ayarlarınız varsayılan olarak korunur."
LangString UnOptSub ${LANG_ENGLISH} "Your notes, clipboard history and settings are kept by default."
LangString UnOptRemove ${LANG_TURKISH} "Verilerimi de kalıcı olarak sil (notlar, pano geçmişi, ayarlar, yedekler)"
LangString UnOptRemove ${LANG_ENGLISH} "Also permanently delete my data (notes, clipboard history, settings, backups)"
LangString NeedWin10 ${LANG_TURKISH} "QuickFlow için 64 bit Windows 10 (1809) veya üstü gerekir."
LangString NeedWin10 ${LANG_ENGLISH} "QuickFlow needs 64-bit Windows 10 (1809) or later."
LangString StillRunning ${LANG_TURKISH} "QuickFlow hâlâ çalışıyor. Lütfen sistem tepsisinden kapatıp Yeniden Dene'ye basın."
LangString StillRunning ${LANG_ENGLISH} "QuickFlow is still running. Please quit it from the system tray and press Retry."

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP $(NeedWin10)
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP $(NeedWin10)
    Abort
  ${EndIf}
  StrCpy $AutoStart 1
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/AUTOSTART=" $1
  ${IfNot} ${Errors}
    StrCpy $AutoStart $1
  ${EndIf}
  ; Follow the Windows display language: Turkish systems get Turkish, everyone else English.
  System::Call 'kernel32::GetUserDefaultUILanguage() i .r2'
  IntOp $2 $2 & 0x3FF
  ${If} $2 = 0x1F
    StrCpy $LANGUAGE ${LANG_TURKISH}
  ${Else}
    StrCpy $LANGUAGE ${LANG_ENGLISH}
  ${EndIf}
FunctionEnd

; The install folder always ends in "\QuickFlow" so the uninstaller can safely remove the whole folder.
!macro EnsureOwnFolder
  StrCpy $0 "$INSTDIR" "" -10
  ${If} $0 != "\QuickFlow"
  ${AndIf} $0 != "QuickFlow"
    StrCpy $INSTDIR "$INSTDIR\QuickFlow"
  ${EndIf}
!macroend

Function DirLeave
  !insertmacro EnsureOwnFolder
FunctionEnd

Function OptionsPage
  !insertmacro MUI_HEADER_TEXT $(OptTitle) $(OptSub)
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateCheckbox} 0 0 100% 24u $(OptAutostart)
  Pop $AutoStartBox
  ${If} $AutoStart = 1
    ${NSD_Check} $AutoStartBox
  ${EndIf}
  nsDialogs::Show
FunctionEnd

Function OptionsLeave
  ${NSD_GetState} $AutoStartBox $AutoStart
  ${If} $AutoStart = ${BST_CHECKED}
    StrCpy $AutoStart 1
  ${Else}
    StrCpy $AutoStart 0
  ${EndIf}
FunctionEnd

; Asks a running QuickFlow to quit (it saves its data) and waits until the exe can be replaced.
!macro CloseRunning UN
Function ${UN}CloseRunning
  IfFileExists "$INSTDIR\${EXE}" 0 done
  ExecWait '"$INSTDIR\${EXE}" --quit'
  StrCpy $1 0
  loop:
    ClearErrors
    FileOpen $0 "$INSTDIR\${EXE}" a
    ${IfNot} ${Errors}
      FileClose $0
      Goto done
    ${EndIf}
    IntOp $1 $1 + 1
    ${If} $1 > 20
      IfSilent done
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION $(StillRunning) IDRETRY retry
      Abort
      retry:
      StrCpy $1 0
    ${EndIf}
    Sleep 250
    Goto loop
  done:
FunctionEnd
!macroend
!insertmacro CloseRunning ""
!insertmacro CloseRunning "un."

Section "QuickFlow" SecMain
  SectionIn RO
  !insertmacro EnsureOwnFolder
  Call CloseRunning
  SetOutPath "$INSTDIR"
  ; Remove files of the previous version (only our own install folder) so stale DLLs never linger.
  IfFileExists "$INSTDIR\Uninstall.exe" 0 +3
    RMDir /r "$INSTDIR\runtimes"
    Delete "$INSTDIR\*.dll"
  File /r "${SOURCE_DIR}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\${EXE}" "--studio" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "QuickFlow"

  ${If} $AutoStart = 1
    WriteRegStr HKCU "${RUN_KEY}" "${APP}" '"$INSTDIR\${EXE}" --minimized'
  ${Else}
    DeleteRegValue HKCU "${RUN_KEY}" "${APP}"
  ${EndIf}

  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${EXE},0"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegStr HKCU "${UNINST_KEY}" "URLInfoAbout" "https://github.com/kayrakok/kayrakok"
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize" "$0"
SectionEnd

Function un.onInit
  StrCpy $RemoveData 0
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/REMOVEDATA" $1
  ${IfNot} ${Errors}
    StrCpy $RemoveData 1
  ${EndIf}
  System::Call 'kernel32::GetUserDefaultUILanguage() i .r2'
  IntOp $2 $2 & 0x3FF
  ${If} $2 = 0x1F
    StrCpy $LANGUAGE ${LANG_TURKISH}
  ${Else}
    StrCpy $LANGUAGE ${LANG_ENGLISH}
  ${EndIf}
FunctionEnd

Function un.OptionsPage
  !insertmacro MUI_HEADER_TEXT $(UnOptTitle) $(UnOptSub)
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateCheckbox} 0 0 100% 24u $(UnOptRemove)
  Pop $RemoveDataBox
  nsDialogs::Show
FunctionEnd

Function un.OptionsLeave
  ${NSD_GetState} $RemoveDataBox $0
  ${If} $0 = ${BST_CHECKED}
    StrCpy $RemoveData 1
  ${EndIf}
FunctionEnd

Section "Uninstall"
  Call un.CloseRunning
  DeleteRegValue HKCU "${RUN_KEY}" "${APP}"
  Delete "$SMPROGRAMS\${APP}.lnk"
  Delete "$DESKTOP\${APP}.lnk"
  ; The install folder only ever contains QuickFlow's own files (its name always ends in \QuickFlow).
  StrCpy $0 "$INSTDIR" "" -10
  ${If} $0 == "\QuickFlow"
  ${AndIf} ${FileExists} "$INSTDIR\${EXE}"
    RMDir /r "$INSTDIR"
  ${Else}
    Delete "$INSTDIR\${EXE}"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
  ${EndIf}
  DeleteRegKey HKCU "${UNINST_KEY}"
  ${If} $RemoveData = 1
    ; Default data folder only. A custom data folder chosen in Settings is left untouched.
    RMDir /r "$LOCALAPPDATA\${APP}"
  ${EndIf}
SectionEnd
