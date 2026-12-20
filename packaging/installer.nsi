Unicode True
!include "MUI2.nsh"
!include "x64.nsh"

!ifndef PAYLOAD
  !error "PAYLOAD is required"
!endif
!ifndef OUTPUT_FILE
  !error "OUTPUT_FILE is required"
!endif
!ifndef UNINSTALL_MANIFEST
  !error "UNINSTALL_MANIFEST is required"
!endif
!ifndef APP_VERSION
  !error "APP_VERSION is required"
!endif
!ifndef WIZARD_ART
  !error "WIZARD_ART is required"
!endif

!ifdef PUBLIC_RELEASE
  !define APP_KEY "FeiDiEnclave.Public"
  !define APP_GROUP "飞地 Enclave 预览版"
  !define APP_MUTEX "FeiDiKuai.Public"
!else ifdef ISOLATED_SMOKE
  !define APP_KEY "FeiDiEnclave.InstallerSmoke"
  !define APP_GROUP "飞地 Enclave Installer Smoke"
!else
  !define APP_MUTEX "FeiDiKuai"
  !define APP_KEY "FeiDiEnclave"
  !define APP_GROUP "飞地 Enclave"
!endif

Name "飞地 Enclave 预览版"
OutFile "${OUTPUT_FILE}"
InstallDir "$LOCALAPPDATA\Programs\${APP_KEY}"
InstallDirRegKey HKCU "Software\${APP_KEY}" "InstallDir"
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
!ifdef WITH_IOS
  ; The two self-contained executables share runtime data. Keep the shorter
  ; driver first so the matching blocks fit in a 64 MiB compression window.
  SetCompressorDictSize 64
!endif
BrandingText " "
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "飞地 Enclave"
VIAddVersionKey "FileDescription" "飞地 Enclave 预览版安装程序"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "飞地 Enclave"

!define MUI_ABORTWARNING
!define MUI_ICON "${PAYLOAD}\飞地Enclave.ico"
!define MUI_UNICON "${PAYLOAD}\飞地Enclave.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${WIZARD_ART}"
!define MUI_WELCOMEPAGE_TITLE "飞地 Enclave"
!ifdef PUBLIC_RELEASE
  !define MUI_WELCOMEPAGE_TEXT "把手机画面带到电脑。$\r$\n$\r$\nAndroid 安装后即可连接。手机端飞地 APK 随附，仅传回图片时需要。$\r$\n$\r$\niPhone 支持为实验功能。首次使用需自行从原作者处取得并导入指定 ZIP。触控组件仅限非商业用途。"
!else
!define MUI_WELCOMEPAGE_TEXT "把手机画面带到电脑。$\r$\n$\r$\n点击“下一步”继续安装。"
!endif
!insertmacro MUI_PAGE_WELCOME
!ifdef WITH_IOS
  !define MUI_COMPONENTSPAGE_TEXT_TOP "保留 iPhone 支持时，飞地会联网从 Microsoft Store 安装「Apple 设备」并接受相应商店及应用条款。已有应用会保留。仅用安卓可取消勾选。"
  !insertmacro MUI_PAGE_COMPONENTS
!endif
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\飞地Enclave.exe"
!define MUI_FINISHPAGE_RUN_TEXT "打开飞地 Enclave"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!define MUI_FINISHPAGE_TITLE "安装完成"
!define MUI_FINISHPAGE_TEXT "飞地 Enclave 已经安装。"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
SetFont /LANG=2052 "Microsoft YaHei UI" 9

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "此预览版需要 64 位 Windows。"
    Abort
  ${EndIf}
FunctionEnd

Section "飞地 Enclave" EnclaveMain
  SectionIn RO
  SetShellVarContext current

  ; Stop before extracting if a prior installation is in use. Never stop it here.
  !ifndef ISOLATED_SMOKE
  System::Call 'kernel32::OpenMutexW(i 0x00100000, i 0, w "Local\${APP_MUTEX}.Desktop.v1") p .r0'
  StrCmp $0 0 not_running
  System::Call 'kernel32::CloseHandle(p r0)'
  IfSilent 0 show_running
  SetErrorLevel 2
  Abort
  show_running:
  MessageBox MB_OK|MB_ICONEXCLAMATION "请先关闭飞地，再重新运行安装。"
  Abort
  not_running:
  !endif
  !ifdef WITH_IOS
    SetOutPath "$INSTDIR\components\ios"
    File "${PAYLOAD}\components\ios\iPhoneMirror.Driver.exe"
    File "${PAYLOAD}\components\ios\Enclave.iOS.Engine.exe"
    SetOutPath "$INSTDIR"
    File /r /x "iPhoneMirror.Driver.exe" /x "Enclave.iOS.Engine.exe" "${PAYLOAD}\*"
  !else
    SetOutPath "$INSTDIR"
    File /r "${PAYLOAD}\*"
  !endif
  WriteUninstaller "$INSTDIR\卸载飞地.exe"
  CreateDirectory "$SMPROGRAMS\${APP_GROUP}"
  CreateShortcut "$SMPROGRAMS\${APP_GROUP}\飞地 Enclave.lnk" "$INSTDIR\飞地Enclave.exe" "" "$INSTDIR\飞地Enclave.ico"
  WriteRegStr HKCU "Software\${APP_KEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "DisplayName" "${APP_GROUP} ${APP_VERSION} 预览版"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "DisplayIcon" "$INSTDIR\飞地Enclave.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "UninstallString" '"$INSTDIR\卸载飞地.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}" "NoRepair" 1
SectionEnd

!ifdef WITH_IOS
Section "Apple 设备与 iPhone 连接支持" AppleSupport
    ${IfNot} ${IsNativeAMD64}
        IfSilent apple_support_done
        MessageBox MB_OK|MB_ICONINFORMATION "此安装包的 Apple 连接支持适用于 x64 电脑。飞地已安装，可使用 Android 和 iPhone 无线投屏。"
        Goto apple_support_done
    ${EndIf}
    DetailPrint "正在检查「Apple 设备」。首次安装需连接微软商店。"
    !ifdef ISOLATED_SMOKE
    nsExec::ExecToLog '"$INSTDIR\components\ios\Enclave.AppleSupportSetup.exe" --check-installed'
    !else
    nsExec::ExecToLog '"$INSTDIR\components\ios\Enclave.AppleSupportSetup.exe" --install-devices'
    !endif
    Pop $0
    StrCmp $0 "0" 0 apple_support_result
    DetailPrint "正在准备 iPhone 有线画面。未插 iPhone 时将在首次连接时完成。"
    !ifdef ISOLATED_SMOKE
    nsExec::ExecToLog '"$INSTDIR\components\ios\Enclave.iOS.Engine.exe" --check-wired-driver'
    !else
    nsExec::ExecToLog '"$INSTDIR\components\ios\Enclave.iOS.Engine.exe" --prepare-wired-driver'
    !endif
    Pop $0
    apple_support_result:
    StrCmp $0 "0" apple_support_done
    StrCmp $0 "10" apple_support_restart
    StrCmp $0 "11" apple_support_cancelled
    StrCmp $0 "12" apple_support_replug
    IfSilent apple_support_failed_silent
    StrCmp $0 "21" apple_store_failed
    StrCmp $0 "22" apple_service_pending
    StrCmp $0 "23" apple_service_conflict
    StrCmp $0 "24" apple_driver_failed
    MessageBox MB_OK|MB_ICONEXCLAMATION "飞地已安装。iPhone 有线准备未完成。可以在飞地选择有线连接并重试。"
    Goto apple_support_done
    apple_store_failed:
    MessageBox MB_YESNO|MB_ICONQUESTION "飞地已安装。微软商店暂未完成「Apple 设备」安装。现在打开官方安装页吗？安装后可直接在飞地重试。" IDNO apple_support_done
    ExecShell "open" "ms-windows-store://pdp/?ProductId=9NP83LWLPZ9K"
    Goto apple_support_done
    apple_service_pending:
    MessageBox MB_OK|MB_ICONINFORMATION "「Apple 设备」已安装，连接服务或驱动暂未就绪。请打开「Apple 设备」并重新插入 iPhone，再到飞地重试。"
    Goto apple_support_done
    apple_service_conflict:
    MessageBox MB_OK|MB_ICONINFORMATION "Apple 连接服务被占用。请关闭其他手机管理工具后，在飞地重试。"
    Goto apple_support_done
    apple_driver_failed:
    MessageBox MB_OK|MB_ICONINFORMATION "Apple USB 驱动未能准备好。请检查 Windows 更新和网络后，在飞地重试。"
    Goto apple_support_done
    apple_support_failed_silent:
    SetErrorLevel 20
    Goto apple_support_done
    apple_support_restart:
    SetRebootFlag true
    IfSilent 0 apple_support_done
    SetErrorLevel 3010
    Goto apple_support_done
    apple_support_cancelled:
    IfSilent apple_support_cancelled_silent
    MessageBox MB_OK|MB_ICONINFORMATION "飞地已安装。下次在飞地连接 iPhone 时，可以继续准备连接组件。"
    Goto apple_support_done
    apple_support_cancelled_silent:
    SetErrorLevel 11
    Goto apple_support_done
    apple_support_replug:
    IfSilent apple_support_replug_silent
    MessageBox MB_OK|MB_ICONINFORMATION "这台 iPhone 的有线画面组件已准备好。请重新插入数据线，再打开飞地连接。"
    Goto apple_support_done
    apple_support_replug_silent:
    SetErrorLevel 12
    apple_support_done:
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${EnclaveMain} "安装飞地与 Android、iPhone 投屏组件。"
  !insertmacro MUI_DESCRIPTION_TEXT ${AppleSupport} "从微软商店安装 Apple 官方应用，检查连接服务并准备驱动。首次连接仍需在 iPhone 上确认信任。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END
!endif

Section "Uninstall"
  SetShellVarContext current
  !ifdef PUBLIC_RELEASE
    System::Call 'kernel32::OpenMutexW(i 0x00100000, i 0, w "Local\${APP_MUTEX}.Desktop.v1") p .r0'
    StrCmp $0 0 un_not_running
    System::Call 'kernel32::CloseHandle(p r0)'
    IfSilent +2
    MessageBox MB_OK|MB_ICONEXCLAMATION "请先关闭飞地预览版，再卸载。"
    SetErrorLevel 2
    Abort
    un_not_running:
  !endif
  Delete "$SMPROGRAMS\${APP_GROUP}\飞地 Enclave.lnk"
  RMDir "$SMPROGRAMS\${APP_GROUP}"
  !include "${UNINSTALL_MANIFEST}"
  Delete "$INSTDIR\卸载飞地.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_KEY}"
  DeleteRegKey HKCU "Software\${APP_KEY}"
SectionEnd
