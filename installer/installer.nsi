; 今日提醒的安裝程式。用法：installer/build.sh
; 只裝給目前的使用者，不需要系統管理員權限。任務資料在 %APPDATA%\TodayReminder，和程式分開放。
Unicode true
SetCompressor zlib
RequestExecutionLevel user
!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!include StrFunc.nsh
!include WinMessages.nsh
${Using:StrFunc} UnStrStr

!getdllversion "${EXE}" V
!define VERSION "${V1}.${V2}.${V3}"
!define APP "今日提醒"
!define ID "TodayReminder"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!define TBHOST "Software\Mozilla\NativeMessagingHosts\today_reminder"
!define UNINST "Software\Microsoft\Windows\CurrentVersion\Uninstall\${ID}"

Name "${APP}"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\Programs\${ID}"
BrandingText "${APP} ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1028 ProductName "${APP}"
VIAddVersionKey /LANG=1028 FileDescription "${APP}安裝程式"
VIAddVersionKey /LANG=1028 FileVersion "${VERSION}"
VIAddVersionKey /LANG=1028 ProductVersion "${VERSION}"
VIAddVersionKey /LANG=1028 LegalCopyright "Copyright (c) 2026 hsunni, MIT License"

!define MUI_ICON "..\src\app.ico"
!define MUI_UNICON "..\src\app.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "side.bmp"
!define MUI_WELCOMEPAGE_TEXT "開機時問你今天要完成哪些事，並按時提醒你。$\r$\n$\r$\n只會安裝給目前的使用者，不需要系統管理員權限。第一次執行後，開機會自動啟動，可以在設定裡關掉。$\r$\n$\r$\n如果已經在用舊版或免安裝版，會先關閉它，再換成這一版。任務、設定、Google 日曆和 Thunderbird 連結都會保留。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${ID}.exe"
!define MUI_FINISHPAGE_RUN_TEXT "現在就啟動${APP}"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "TradChinese"

; 關掉執行中的程式（任何位置的都算，免安裝版也一樣），等檔案放開。
; 程式每次變更都立刻完整存檔，直接結束不會遺失任務。
!macro CloseApp
  ; Thunderbird 可能剛好又叫起它，所以每次重試都再關一次。
  ${For} $1 1 20
    nsExec::Exec 'taskkill /F /IM ${ID}.exe'
    Pop $0
    ClearErrors
    ${IfNot} ${FileExists} "$INSTDIR\${ID}.exe"
      ${Break}
    ${EndIf}
    FileOpen $0 "$INSTDIR\${ID}.exe" a
    ${IfNot} ${Errors}
      FileClose $0
      ${Break}
    ${EndIf}
    Sleep 250
  ${Next}
!macroend

Function .onInit
  ; 需要 .NET Framework 4.8；Windows 10 1903 之後和 Windows 11 都內建。
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" Release
  ${If} $0 < 528040
    MessageBox MB_YESNO|MB_ICONEXCLAMATION "這台電腦缺少 .NET Framework 4.8，${APP}沒有它就無法執行。$\r$\n$\r$\n要打開微軟的下載頁嗎？裝好之後再執行一次這個安裝程式。" /SD IDNO IDNO +2
      ExecShell open "https://dotnet.microsoft.com/download/dotnet-framework/net48"
    SetErrorLevel 3
    Abort
  ${EndIf}
FunctionEnd

Section
  !insertmacro CloseApp
  SetOutPath "$INSTDIR"
  ClearErrors
  File "/oname=${ID}.exe" "${EXE}"
  File "使用說明.txt"
  File "/oname=LICENSE.txt" "..\LICENSE"
  File "/oname=字型授權 OFL.txt" "..\src\fonts\OFL.txt"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "檔案寫不進去，安裝沒有完成。請先結束${APP}再試一次。" /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
  CreateShortcut "$SMPROGRAMS\${APP}.lnk" "$INSTDIR\${ID}.exe"

  ; 開機啟動：原本有開（包含免安裝版）就改指到新位置；原本關掉的維持關掉。
  ; 全新安裝不在這裡設定，程式第一次執行時會自己開。
  ReadRegStr $0 HKCU "${RUN}" "${ID}"
  ReadRegDWORD $1 HKCU "Software\${ID}" RestoreAutostart
  ${If} $0 != ""
  ${OrIf} $1 = 1
    WriteRegStr HKCU "${RUN}" "${ID}" '"$INSTDIR\${ID}.exe" --autostart'
  ${EndIf}
  ; Thunderbird 連結：上次移除時有連結、資料也保留著，就接回來。平常由程式自己登記。
  ReadRegDWORD $1 HKCU "Software\${ID}" RestoreThunderbird
  ${If} $1 = 1
  ${AndIf} ${FileExists} "$APPDATA\${ID}\thunderbird-host.json"
    WriteRegStr HKCU "${TBHOST}" "" "$APPDATA\${ID}\thunderbird-host.json"
  ${EndIf}
  DeleteRegKey HKCU "Software\${ID}"

  WriteRegStr HKCU "${UNINST}" DisplayName "${APP}"
  WriteRegStr HKCU "${UNINST}" DisplayVersion "${VERSION}"
  WriteRegStr HKCU "${UNINST}" DisplayIcon "$INSTDIR\${ID}.exe"
  WriteRegStr HKCU "${UNINST}" InstallLocation "$INSTDIR"
  WriteRegStr HKCU "${UNINST}" UninstallString '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINST}" QuietUninstallString '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINST}" NoModify 1
  WriteRegDWORD HKCU "${UNINST}" NoRepair 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINST}" EstimatedSize $0
SectionEnd

Section Uninstall
  !insertmacro CloseApp
  Delete "$INSTDIR\${ID}.exe"
  Delete "$INSTDIR\使用說明.txt"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\字型授權 OFL.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${APP}.lnk"
  DeleteRegKey HKCU "${UNINST}"

  ; 只移除指向這個安裝位置的開機啟動，並記下來，重新安裝時才能恢復。
  ReadRegStr $0 HKCU "${RUN}" "${ID}"
  ${UnStrStr} $1 $0 "$INSTDIR\"
  ${If} $1 != ""
    DeleteRegValue HKCU "${RUN}" "${ID}"
    WriteRegDWORD HKCU "Software\${ID}" RestoreAutostart 1
  ${EndIf}

  ReadRegStr $0 HKCU "${TBHOST}" ""
  ${If} $0 != ""
    DeleteRegKey HKCU "${TBHOST}"
    WriteRegDWORD HKCU "Software\${ID}" RestoreThunderbird 1
  ${EndIf}

  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "要一併刪除這台電腦上的任務、設定、Google 日曆和 Thunderbird 連結嗎？$\r$\n$\r$\n選「否」會保留，重新安裝後可以接著用。已經同步到 Google 日曆的內容不會被刪除；Thunderbird 裡的附加元件要在 Thunderbird 移除。" /SD IDNO IDNO keep
    RMDir /r "$APPDATA\${ID}"
    DeleteRegKey HKCU "Software\${ID}"
  keep:
SectionEnd
