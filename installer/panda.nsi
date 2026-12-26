Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!ifndef DIST
  !define DIST "..\dist"
!endif
!define APP "ImageToText Panda"
!define EXE "ImageToTextPanda.exe"
!define UN "Software\Microsoft\Windows\CurrentVersion\Uninstall\ImageToTextPanda"
Name "${APP}"
OutFile "PandaSetup.exe"
InstallDir "$LOCALAPPDATA\Programs\ImageToTextPanda"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 64
VIProductVersion "1.11.0.0"
VIAddVersionKey "ProductName" "${APP}"
VIAddVersionKey "FileDescription" "${APP} Setup"
VIAddVersionKey "FileVersion" "1.11.0"
VIAddVersionKey "LegalCopyright" "${APP}"
!define MUI_ICON "panda.ico"
!define MUI_UNICON "panda.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_WELCOMEPAGE_TITLE "Welcome to ${APP}"
!define MUI_WELCOMEPAGE_TEXT "This puts a friendly panda on your desktop that converts your files in one click.$\r$\n$\r$\nIt installs only for you and does not need an administrator.$\r$\n$\r$\nClick Next to continue."
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Start the panda now"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "${APP} needs 64-bit Windows 10 or 11."
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "${APP} needs Windows 10 or 11."
    Abort
  ${EndIf}
FunctionEnd

Section "${APP} (required)"
  SectionIn RO
  nsExec::Exec 'taskkill /IM ${EXE} /F'
  Sleep 600
  RMDir /r "$INSTDIR"
  SetOutPath "$INSTDIR"
  File /r "${DIST}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${UN}" "DisplayName" "${APP}"
  WriteRegStr HKCU "${UN}" "DisplayVersion" "1.11.0"
  WriteRegStr HKCU "${UN}" "Publisher" "${APP}"
  WriteRegStr HKCU "${UN}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "${UN}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UN}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UN}" "NoModify" 1
  WriteRegDWORD HKCU "${UN}" "NoRepair" 1
  WriteRegDWORD HKCU "${UN}" "EstimatedSize" 190000
SectionEnd
; The launcher has its own desktop shortcut, so it asks for no second one
Section "Desktop shortcut"
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/LAUNCHER" $R1
  IfErrors 0 skip
  CreateShortcut "$DESKTOP\${APP}.lnk" "$INSTDIR\${EXE}"
  skip:
SectionEnd
Section "Start the panda with Windows"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ImageToTextPanda" '"$INSTDIR\${EXE}"'
SectionEnd
Section "Add 'Convert with Panda' to the right-click menu"
  WriteRegStr HKCU "Software\Classes\*\shell\PandaConvert" "" "Convert with Panda"
  WriteRegStr HKCU "Software\Classes\*\shell\PandaConvert" "Icon" "$INSTDIR\${EXE}"
  WriteRegStr HKCU "Software\Classes\*\shell\PandaConvert" "MultiSelectModel" "Player"
  WriteRegStr HKCU "Software\Classes\*\shell\PandaConvert\command" "" '"$INSTDIR\${EXE}" "%1"'
SectionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /IM ${EXE} /F'
  Sleep 600
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "ImageToTextPanda"
  DeleteRegKey HKCU "Software\Classes\*\shell\PandaConvert"
  DeleteRegKey HKCU "${UN}"
  Delete "$DESKTOP\${APP}.lnk"
  Delete "$SMPROGRAMS\${APP}.lnk"
  RMDir /r "$INSTDIR"
  MessageBox MB_YESNO|MB_ICONQUESTION "Also delete your panda settings, history and downloaded languages?$\r$\nYour converted files are always kept." /SD IDNO IDNO keep
    RMDir /r "$LOCALAPPDATA\ImageToTextPanda"
  keep:
SectionEnd
