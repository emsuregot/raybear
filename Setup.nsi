Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "nsDialogs.nsh"
!include "LogicLib.nsh"
!ifndef VERSION
!define VERSION "1.2.1"
!endif
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\Raybear"
Name "Raybear"
OutFile "Raybear-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\Raybear"
SetCompressor /SOLID lzma
BrandingText "Raybear  ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Raybear"
VIAddVersionKey "FileDescription" "Raybear Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Raybear"
!define MUI_ICON "raybear.ico"
!define MUI_UNICON "raybear.ico"
!define MUI_ABORTWARNING
Var Auto
Var Login
Var MenuLink
Var Desk
Var A
Var L
Var M
Var D
Var Dialog
Var Heading
Page custom OptionsPage SaveOptions
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Raybear is ready"
!define MUI_FINISHPAGE_TEXT "Press Alt + Space to search apps. Use Ctrl + , to open settings.$\r$\n$\r$\nOptional integrations like Obsidian are under Extensions."
!define MUI_FINISHPAGE_RUN "$INSTDIR\raybear.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Open Raybear now"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro CheckClosed
retry:
  System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\raybearV1") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Quit Raybear from its tray icon, then choose Retry." /SD IDCANCEL IDRETRY retry
    Abort
  ${EndIf}
!macroend

Function .onInit
  SetShellVarContext current
  !insertmacro CheckClosed
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "Please install Microsoft .NET Framework 4.8 before installing Raybear." /SD IDOK
    Abort
  ${EndIf}
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "raybear.exe"
  ClearErrors
  ExecWait '"$PLUGINSDIR\raybear.exe" --setup-state' $0
  ${If} ${Errors}
  ${OrIf} $0 > 3
    MessageBox MB_OK|MB_ICONSTOP "Could not read your current configuration. Setup stopped without changing it." /SD IDOK
    Abort
  ${EndIf}
  IntOp $L $0 & 1
  IntOp $A $0 >> 1
  StrCpy $M 1
  StrCpy $D 0
  IfFileExists "$DESKTOP\Raybear.lnk" 0 +2
    StrCpy $D 1
  IfFileExists "$INSTDIR\Uninstall.exe" 0 done
  IfFileExists "$SMPROGRAMS\Raybear.lnk" done 0
    StrCpy $M 0
done:
FunctionEnd

!macro Opt VarName Caption Y State
  ${NSD_CreateCheckbox} 13u ${Y} 265u 13u "${Caption}"
  Pop ${VarName}
  ; Windows visual styles can override WM_CTLCOLORSTATIC for button captions.
  ; Disable them only on these four native checkboxes, keeping their labels,
  ; tab order, keyboard toggles and full click targets intact.
  System::Call 'uxtheme::SetWindowTheme(p ${VarName}, w "", w "") i.r0'
  SetCtlColors ${VarName} F5F4EF 141615
  ${NSD_SetState} ${VarName} ${State}
!macroend
Function OptionsPage
  !insertmacro MUI_HEADER_TEXT "Install Raybear" "A keyboard launcher for your Windows account."
  GetDlgItem $0 $HWNDPARENT 1
  SendMessage $0 ${WM_SETTEXT} 0 "STR:Install"
  nsDialogs::Create 1018
  Pop $Dialog
  ${If} $Dialog == error
    Abort
  ${EndIf}
  SetCtlColors $Dialog F5F4EF 141615
  ${NSD_CreateLabel} 12u 8u 274u 20u "Alt + Space"
  Pop $0
  CreateFont $Heading "Segoe UI" 15 600
  SendMessage $0 ${WM_SETFONT} $Heading 1
  SetCtlColors $0 9DC5A8 141615
  ${NSD_CreateLabel} 13u 30u 272u 14u "Search apps instantly. No account required."
  Pop $0
  SetCtlColors $0 F5F4EF 141615
  !insertmacro Opt $Login "Start Raybear when I sign in" 49u $L
  !insertmacro Opt $Auto "Download updates and install on exit" 67u $A
  !insertmacro Opt $MenuLink "Add a Start menu shortcut" 85u $M
  !insertmacro Opt $Desk "Add a desktop shortcut" 103u $D
  ${NSD_CreateLabel} 13u 124u 272u 23u "$INSTDIR"
  Pop $0
  SetCtlColors $0 C7CEC9 141615
  nsDialogs::Show
FunctionEnd
Function SaveOptions
  ${NSD_GetState} $Login $L
  ${NSD_GetState} $Auto $A
  ${NSD_GetState} $MenuLink $M
  ${NSD_GetState} $Desk $D
FunctionEnd

Section "Raybear"
  !insertmacro CheckClosed
  SetOutPath "$INSTDIR"
  Delete "$INSTDIR\raybear.new"
  ClearErrors
  System::Call 'kernel32::CopyFileW(w "$PLUGINSDIR\raybear.exe", w "$INSTDIR\raybear.new", i 1) i.r0'
  StrCmp $0 0 failed
  IfFileExists "$INSTDIR\raybear.exe" 0 place
  Delete "$INSTDIR\raybear.setup-backup"
  ClearErrors
  Rename "$INSTDIR\raybear.exe" "$INSTDIR\raybear.setup-backup"
  IfErrors failed
place:
  ClearErrors
  Rename "$INSTDIR\raybear.new" "$INSTDIR\raybear.exe"
  IfErrors restore
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors restore
  File "FONT-LICENSE.txt"
  File "HESTIA.md"
  File "INSTALL.md"
  ClearErrors
  ExecWait '"$INSTDIR\raybear.exe" --setup-config $L $A $M $D' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Check Launch at sign-in and Updates in Raybear Settings. Windows could not apply every option." /SD IDOK
  ${EndIf}
  ${If} $M == 1
    CreateShortcut "$SMPROGRAMS\Raybear.lnk" "$INSTDIR\raybear.exe"
  ${EndIf}
  ${If} $D == 1
    CreateShortcut "$DESKTOP\Raybear.lnk" "$INSTDIR\raybear.exe"
  ${EndIf}
  WriteRegStr HKCU "${ARP}" "DisplayName" "Raybear"
  WriteRegStr HKCU "${ARP}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${ARP}" "DisplayIcon" "$INSTDIR\raybear.exe"
  WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${ARP}" "NoModify" 1
  WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
  Delete "$INSTDIR\raybear.setup-backup"
  Goto done
restore:
  Delete "$INSTDIR\raybear.exe"
  Rename "$INSTDIR\raybear.setup-backup" "$INSTDIR\raybear.exe"
failed:
  Delete "$INSTDIR\raybear.new"
  Abort "Could not replace Raybear. Close running copies and check the destination."
done:
SectionEnd
Function un.onInit
  SetShellVarContext current
  !insertmacro CheckClosed
FunctionEnd
Section "Uninstall"
  ClearErrors
  ExecWait '"$INSTDIR\raybear.exe" --setup-remove' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Check your Windows startup entries. Setup could not verify sign-in cleanup." /SD IDOK
  ${EndIf}
  Delete "$INSTDIR\raybear.exe"
  Delete "$INSTDIR\raybear.exe.previous"
  Delete "$INSTDIR\raybear.exe.update.exe"
  Delete "$INSTDIR\FONT-LICENSE.txt"
  Delete "$INSTDIR\INSTALL.md"
  Delete "$INSTDIR\HESTIA.md"
  Delete "$INSTDIR\Uninstall.exe"
  DeleteRegKey HKCU "${ARP}"
  RMDir "$INSTDIR"
SectionEnd
