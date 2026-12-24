Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
!include MUI2.nsh
!include x64.nsh
!include FileFunc.nsh
!include Sections.nsh
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\RailwayAtlas"
Name "Railway${APP} · 铁道图志"
OutFile "${OUT}\Railway${APP}-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\RailwayAtlas"
BrandingText "RailwayAtlas · 铁道图志"
VIProductVersion "0.1.2.0"
VIAddVersionKey ProductName "RailwayAtlas"
VIAddVersionKey FileDescription "Railway${APP} 安装程序"
VIAddVersionKey FileVersion "0.1.2"
VIAddVersionKey LegalCopyright "© 2026 Thunder-Liu-bit and RailwayAtlas contributors"
!define MUI_WELCOMEPAGE_TITLE "安装 Railway${APP}"
!define MUI_WELCOMEPAGE_TEXT "将为当前用户安装到：$\r$\n$INSTDIR$\r$\n$\r$\n安装前请关闭正在使用的铁道图志程序。两个程序共用数据目录，卸载铁道图志时将一并移除已安装的程序，保留数据库、草稿和备份。"
!insertmacro MUI_PAGE_WELCOME
!if "${APP}" == "Desk"
  !define MUI_COMPONENTSPAGE_NODESC
  !define MUI_COMPONENTSPAGE_TEXT_TOP "Desk 用于离线时刻查询。若还需要创建或修改运行图，请保留勾选 Editor。取消勾选不会移除已安装的 Editor。"
  !insertmacro MUI_PAGE_COMPONENTS
!endif
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除本目录中已安装的铁道图志程序（Desk 和/或 Editor）及其快捷方式。数据库、草稿和备份会保留。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Section -Common
  !include "${STAGE}\Shared.nsh"
  CreateDirectory "$SMPROGRAMS\RailwayAtlas"
SectionEnd

!macro shortcuts app
  CreateShortcut "$SMPROGRAMS\RailwayAtlas\Railway${app}.lnk" "$INSTDIR\Railway${app}.exe"
  CreateShortcut "$DESKTOP\Railway${app}.lnk" "$INSTDIR\Railway${app}.exe"
!macroend
!if "${APP}" == "Desk"
Section "RailwayDesk · 时刻查询（必装）"
  SectionIn RO
  !include "${STAGE}\Desk.nsh"
  !insertmacro shortcuts Desk
SectionEnd
!endif
Section "安装 Editor · 运行图编辑器" Editor
  !include "${STAGE}\Editor.nsh"
  !insertmacro shortcuts Editor
SectionEnd

Section -Register
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${KEY}" DisplayName "RailwayAtlas · 铁道图志"
  WriteRegStr HKCU "${KEY}" DisplayVersion "0.1.2"
  WriteRegStr HKCU "${KEY}" Publisher "Thunder-Liu-bit"
  WriteRegStr HKCU "${KEY}" InstallLocation "$INSTDIR"
  WriteRegStr HKCU "${KEY}" DisplayIcon "$INSTDIR\Railway${APP}.exe"
  WriteRegStr HKCU "${KEY}" UninstallString '$\"$INSTDIR\Uninstall.exe$\"'
  WriteRegDWORD HKCU "${KEY}" NoModify 1
  WriteRegDWORD HKCU "${KEY}" NoRepair 1
SectionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "需要 64 位 Windows。" /SD IDOK
    Abort
  ${EndIf}
  !if "${APP}" == "Desk"
    ${GetParameters} $0
    ClearErrors
    ${GetOptions} $0 "/NoEditor" $1
    ${IfNot} ${Errors}
      !insertmacro UnselectSection ${Editor}
    ${EndIf}
  !endif
FunctionEnd

Section Uninstall
  !include "${STAGE}\RemoveDesk.nsh"
  !include "${STAGE}\RemoveEditor.nsh"
  !include "${STAGE}\RemoveShared.nsh"
  Delete "$DESKTOP\RailwayDesk.lnk"
  Delete "$DESKTOP\RailwayEditor.lnk"
  Delete "$SMPROGRAMS\RailwayAtlas\RailwayDesk.lnk"
  Delete "$SMPROGRAMS\RailwayAtlas\RailwayEditor.lnk"
  RMDir "$SMPROGRAMS\RailwayAtlas"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
