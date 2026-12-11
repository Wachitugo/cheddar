; Cheddar for Windows: installer (Inno Setup 6.5+).
;
; Build (after `dotnet publish` into dist\win-x64 or dist\win-arm64):
;   ISCC.exe /DMyAppVersion=1.2.1 /DMyArch=x64   windows\installer\Cheddar.iss
;   ISCC.exe /DMyAppVersion=1.2.1 /DMyArch=arm64 windows\installer\Cheddar.iss
;
; Per-user install, no administrator rights: %LOCALAPPDATA%\Programs\Cheddar.

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#ifndef MyArch
  #define MyArch "x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\dist\win-" + MyArch
#endif

#define MyAppName "Cheddar"
#define MyAppExe "Cheddar.exe"
#define MyAppURL "https://github.com/Wachitugo/cheddar"
#if MyArch == "arm64"
  #define OutputName "Cheddar-Setup-arm64"
#else
  #define OutputName "Cheddar-Setup"
#endif

[Setup]
; Never change AppId: Windows uses it to upgrade and uninstall the same app.
AppId={{C7DF8CA0-17BB-41FB-AC92-59A37511767C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=Wachitugo
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
AppCopyright=© 2026 Wachitugo · MIT
VersionInfoVersion={#MyAppVersion}
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#MyAppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousAppDir=yes
LicenseFile=..\..\LICENSE
SetupIconFile=..\Cheddar.Windows\Assets\Cheddar.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
WizardStyle=modern
Compression=lzma2/ultra64
SolidCompression=yes
LZMANumBlockThreads=4
OutputDir=..\..\dist
OutputBaseFilename={#OutputName}
; Close a running Cheddar before upgrading or uninstalling (the app holds this mutex).
AppMutex=io.github.wachitugo.cheddar,Local\io.github.wachitugo.cheddar
CloseApplications=yes
RestartApplications=no
#if MyArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
MinVersion=10.0.17763
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
; Simplified Chinese is an official translation since Inno Setup 6.5.
#if FileExists(CompilerPath + "Languages\ChineseSimplified.isl")
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
#else
  #pragma warning "ChineseSimplified.isl not found: install Inno Setup 6.5 or later to include Simplified Chinese"
#endif

[CustomMessages]
en.StartupTask=Start Cheddar when Windows starts
es.StartupTask=Iniciar Cheddar al iniciar Windows
ptbr.StartupTask=Iniciar o Cheddar com o Windows
en.TaskGroup=Options:
es.TaskGroup=Opciones:
ptbr.TaskGroup=Opções:
en.LaunchApp=Open Cheddar
es.LaunchApp=Abrir Cheddar
ptbr.LaunchApp=Abrir o Cheddar
#if FileExists(CompilerPath + "Languages\ChineseSimplified.isl")
zhcn.StartupTask=开机时启动 Cheddar
zhcn.TaskGroup=选项：
zhcn.LaunchApp=打开 Cheddar
#endif

[Tasks]
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:TaskGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LEEME.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; WorkingDir: "{app}"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; Lets the app know it was installed, so the update notice offers Cheddar-Setup.exe instead of the zip.
Root: HKCU; Subkey: "Software\Cheddar"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletevalue uninsdeletekeyifempty
; Same key and value name the app uses for Preferences → "Start with Windows".
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Cheddar"; ValueData: """{app}\{#MyAppExe}"" --background"; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM {#MyAppExe} /F"; Flags: runhidden; RunOnceId: "StopCheddar"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  { Unchecking the startup task on an upgrade must also remove a value the app may have written. }
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('startup') then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Cheddar');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    { Also remove the startup entry if it was turned on later from the app's Preferences. }
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Cheddar');
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Cheddar', 'InstallDir');
  end;
end;
