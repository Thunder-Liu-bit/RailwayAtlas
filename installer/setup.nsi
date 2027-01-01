Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
!include MUI2.nsh
!include x64.nsh
; Keep old Desk/Editor installations, shared runtimes and shortcuts intact.
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RailwayEditor"
!define SHORTCUT "RailwayEditor · 运行图工坊.lnk"
Name "RailwayEditor · 运行图工坊"
OutFile "${OUT}\RailwayEditor-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\RailwayEditor"
BrandingText "RailwayAtlas · 铁道图志"
VIProductVersion "${VERSION}.0"
VIAddVersionKey ProductName "RailwayEditor"
VIAddVersionKey ProductVersion "${VERSION}"
VIAddVersionKey FileDescription "RailwayEditor 安装程序"
VIAddVersionKey FileVersion "${VERSION}"
VIAddVersionKey LegalCopyright "© 2026–2027 Thunder-Liu-bit and RailwayAtlas contributors"
!define MUI_WELCOMEPAGE_TITLE "安装 RailwayEditor"
!define MUI_WELCOMEPAGE_TEXT "将为当前用户安装到：$\r$\n$INSTDIR$\r$\n$\r$\n请先关闭正在运行的编辑器。新版独立安装，保留旧版铁道图志及其资料。可用“导入本地包”打开旧版导出的 .db 文件。"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除本目录中的 RailwayEditor 和快捷方式。数据库、草稿和备份将保留。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Section "RailwayEditor"
  !include "${STAGE}\Editor.nsh"
  SetOutPath "$INSTDIR"
  CreateDirectory "$SMPROGRAMS\RailwayAtlas"
  CreateShortcut "$SMPROGRAMS\RailwayAtlas\${SHORTCUT}" "$INSTDIR\RailwayEditor.exe"
  CreateShortcut "$DESKTOP\${SHORTCUT}" "$INSTDIR\RailwayEditor.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${KEY}" DisplayName "RailwayEditor · 运行图工坊"
  WriteRegStr HKCU "${KEY}" DisplayVersion "${VERSION}"
  WriteRegStr HKCU "${KEY}" Publisher "Thunder-Liu-bit"
  WriteRegStr HKCU "${KEY}" InstallLocation "$INSTDIR"
  WriteRegStr HKCU "${KEY}" DisplayIcon "$INSTDIR\RailwayEditor.exe"
  WriteRegStr HKCU "${KEY}" UninstallString '$\"$INSTDIR\Uninstall.exe$\"'
  WriteRegDWORD HKCU "${KEY}" NoModify 1
  WriteRegDWORD HKCU "${KEY}" NoRepair 1
SectionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "需要 64 位 Windows。" /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section Uninstall
  !include "${STAGE}\RemoveEditor.nsh"
  Delete "$DESKTOP\${SHORTCUT}"
  Delete "$SMPROGRAMS\RailwayAtlas\${SHORTCUT}"
  RMDir "$SMPROGRAMS\RailwayAtlas"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
