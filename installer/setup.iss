#ifndef MyAppVersion
  #define MyAppVersion "2.3.0"
#endif

#define MyAppName "LoL Focus Guard"
#define MyAppPublisher "LoL-Focus-Guard Contributors"
#define MyAppURL "https://github.com/imAdog231/LoL-Focus-Guard"
#define MyAppExeName "LoL-Focus-Guard.exe"

[Setup]
AppId={{7B6E8E5A-9D1C-4D2B-A3F1-2C8E4B5A9102}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=LoL-Focus-Guard-Setup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=yes
CloseApplicationsFilter=*.exe
AppMutex=LoLFocusGuardMutex
SetupIconFile=..\src\LoLFocusGuard\Resources\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesetrad"; MessagesFile: "Languages\ChineseTraditional.isl"
Name: "chinesesimp"; MessagesFile: "Languages\ChineseSimplified.isl"

[CustomMessages]
english.EditionGroup=Edition Selection
english.EditionAdmin=Admin Mode (Recommended - compatible with UAC-elevated games & emulators)
english.EditionStandard=Standard Mode (No UAC prompt - does not support some UAC-elevated games/emulators)
english.TaskDesktopIcon=Create a desktop shortcut
english.TaskStartMenuIcon=Create a Start Menu shortcut
english.TaskAutoStart=Start automatically with Windows (minimized to system tray)
english.TaskAdditional=Additional options:
english.UninstallName=Uninstall LoL Focus Guard
english.LaunchApp=Launch LoL Focus Guard

chinesetrad.EditionGroup=選擇安裝版本
chinesetrad.EditionAdmin=Admin Mode（管理員版，預設推薦 — 相容高權限（UAC）遊戲與模擬器）
chinesetrad.EditionStandard=Standard Mode（免管理員版 — 無 UAC 提示，不支援部分高權限（UAC）遊戲／模擬器）
chinesetrad.TaskDesktopIcon=建立桌面捷徑
chinesetrad.TaskStartMenuIcon=建立 Windows 開始選單捷徑
chinesetrad.TaskAutoStart=隨 Windows 開機自動啟動（縮小至系統工作列）
chinesetrad.TaskAdditional=其他選項：
chinesetrad.UninstallName=解除安裝 LoL Focus Guard
chinesetrad.LaunchApp=立即啟動 LoL Focus Guard

chinesesimp.EditionGroup=选择安装版本
chinesesimp.EditionAdmin=Admin Mode（管理员版，默认推荐 — 兼容高权限（UAC）游戏与模拟器）
chinesesimp.EditionStandard=Standard Mode（免管理员版 — 无 UAC 提示，不支持部分高权限（UAC）游戏／模拟器）
chinesesimp.TaskDesktopIcon=创建桌面快捷方式
chinesesimp.TaskStartMenuIcon=创建 Windows 开始菜单快捷方式
chinesesimp.TaskAutoStart=随 Windows 开机自动启动（最小化到系统托盘）
chinesesimp.TaskAdditional=附加选项：
chinesesimp.UninstallName=卸载 LoL Focus Guard
chinesesimp.LaunchApp=立即启动 LoL Focus Guard

[Types]
Name: "custom"; Description: "Custom"; Flags: iscustom

[Components]
Name: "edition"; Description: "{cm:EditionGroup}"; Types: custom; Flags: fixed
Name: "edition\admin"; Description: "{cm:EditionAdmin}"; Types: custom; Flags: exclusive
Name: "edition\standard"; Description: "{cm:EditionStandard}"; Flags: exclusive

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktopIcon}"; GroupDescription: "{cm:TaskAdditional}"
Name: "startmenuicon"; Description: "{cm:TaskStartMenuIcon}"; GroupDescription: "{cm:TaskAdditional}"
Name: "autostart"; Description: "{cm:TaskAutoStart}"; GroupDescription: "{cm:TaskAdditional}"; Flags: unchecked

[Files]
Source: "..\dist\installer-payload\shared\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\dist\installer-payload\admin\LoL-Focus-Guard.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Components: edition\admin; Flags: ignoreversion
Source: "..\dist\installer-payload\standard\LoL-Focus-Guard.exe"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Components: edition\standard; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: startmenuicon
Name: "{group}\{cm:UninstallName}"; Filename: "{uninstallexe}"; Tasks: startmenuicon
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "LoLFocusGuard"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Components: edition\standard; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "schtasks.exe"; Parameters: "/create /tn ""LoL Focus Guard"" /tr ""\""{app}\{#MyAppExeName}\"" --minimized"" /sc onlogon /rl highest /f"; Components: edition\admin; Tasks: autostart; Flags: runhidden
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Components: edition\admin; Verb: runas; Flags: nowait postinstall shellexec
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Components: edition\standard; Flags: nowait postinstall shellexec

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM {#MyAppExeName}"; Flags: runhidden; RunOnceId: "KillLoLFocusGuard"
Filename: "schtasks.exe"; Parameters: "/delete /tn ""LoL Focus Guard"" /f"; Flags: runhidden; RunOnceId: "RemoveScheduledTask"
Filename: "schtasks.exe"; Parameters: "/delete /tn ""LoL Focus Guard Watcher"" /f"; Flags: runhidden; RunOnceId: "RemoveWatcherTask"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
procedure TerminateRunningInstances();
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM LoL-Focus-Guard.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM LoL-Focus-Guard-Admin.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM LoL-Focus-Guard-Standard.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  TerminateRunningInstances();
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'LoLFocusGuard');
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'LoLFocusGuardWatcher');
  Exec('schtasks.exe', '/delete /tn "LoL Focus Guard" /f', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('schtasks.exe', '/delete /tn "LoL Focus Guard Watcher" /f', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
