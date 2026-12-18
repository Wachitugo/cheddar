; Cheddar for Windows: installer (Inno Setup 6.7+).
;
; Three screens: options, progress (the mouse fills with cheese) and done. The pictures in art\ come from
; windows\tools\Artwork.
;
; Build (after `dotnet publish` into dist\win-x64 or dist\win-arm64):
;   ISCC.exe /DMyAppVersion=1.4.0 /DMyArch=x64   windows\installer\Cheddar.iss
;   ISCC.exe /DMyAppVersion=1.4.0 /DMyArch=arm64 windows\installer\Cheddar.iss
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
; One screen before installing: the options. /DIR= still works.
DisableDirPage=yes
DisableReadyPage=yes
UsePreviousAppDir=yes
SetupIconFile=..\Cheddar.Windows\Assets\Cheddar.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
; Cheddar's own colors, the same in the light and dark modes of Windows.
WizardStyle=modern dark hidebevels
WizardBackColor=#2A303D
WizardImageFile=
WizardSmallImageFile=
WizardSizePercent=110,100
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
en.StartupTask=Start with Windows
es.StartupTask=Iniciar con Windows
ptbr.StartupTask=Iniciar com o Windows
en.DesktopTask=Create a desktop shortcut
es.DesktopTask=Crear un acceso directo en el escritorio
ptbr.DesktopTask=Criar um atalho na área de trabalho
en.LaunchApp=Open Cheddar
es.LaunchApp=Abrir Cheddar
ptbr.LaunchApp=Abrir o Cheddar
en.CloseSetup=Close
es.CloseSetup=Cerrar
ptbr.CloseSetup=Fechar
en.WelcomeTitle=Your battery, always in sight
es.WelcomeTitle=Tu batería, siempre a la vista
ptbr.WelcomeTitle=Sua bateria, sempre à vista
en.WelcomeText=Cheddar is installed only for your user and doesn't ask for administrator permissions.
es.WelcomeText=Cheddar se instala solo para tu usuario y no pide permisos de administrador.
ptbr.WelcomeText=O Cheddar é instalado só para o seu usuário e não pede permissões de administrador.
en.InstallingTitle=Installing Cheddar
es.InstallingTitle=Instalando Cheddar
ptbr.InstallingTitle=Instalando o Cheddar
en.InstallingText=It takes a few seconds.
es.InstallingText=Toma unos segundos.
ptbr.InstallingText=Leva alguns segundos.
en.DoneTitle=Cheddar is ready
es.DoneTitle=Cheddar está listo
ptbr.DoneTitle=O Cheddar está pronto
en.DoneText=You'll see it next to the clock. Click it to open Cheddar, or drag it wherever you like.
es.DoneText=Lo vas a ver junto al reloj. Haz clic ahí para abrirlo, o arrástralo donde quieras.
ptbr.DoneText=Você vai vê-lo ao lado do relógio. Clique nele para abrir o Cheddar, ou arraste-o para onde quiser.
#if FileExists(CompilerPath + "Languages\ChineseSimplified.isl")
zhcn.StartupTask=开机时启动
zhcn.DesktopTask=创建桌面快捷方式
zhcn.LaunchApp=打开 Cheddar
zhcn.CloseSetup=关闭
zhcn.WelcomeTitle=电量始终可见
zhcn.WelcomeText=Cheddar 只为当前用户安装，不需要管理员权限。
zhcn.InstallingTitle=正在安装 Cheddar
zhcn.InstallingText=只需几秒钟。
zhcn.DoneTitle=Cheddar 已就绪
zhcn.DoneText=它就在时钟旁边。点击即可打开，也可以拖到任意位置。
#endif

[Tasks]
Name: "startup"; Description: "{cm:StartupTask}"
Name: "desktopicon"; Description: "{cm:DesktopTask}"; Flags: unchecked

[Files]
Source: "art\*.png"; Flags: dontcopy
Source: "{#SourceDir}\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion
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
const
  ArtSteps = 20;

var
  Side, Mouse: TBitmapImage;
  CloseButton: TNewButton;
  ArtShown: Integer;

{ The mouse with the cheese at a level (0..ArtSteps). }
procedure ShowCheese(Step: Integer);
begin
  if (Mouse = nil) or (Step = ArtShown) then
    Exit;
  ArtShown := Step;
  Mouse.PngImage.LoadFromFile(ExpandConstant(Format('{tmp}\mouse-%.2d.png', [Step])));
  Mouse.Invalidate;
end;

{ "Close" on the last screen: ends without opening Cheddar. }
procedure CloseWithoutOpening(Sender: TObject);
begin
  if WizardForm.RunList.Items.Count > 0 then
    WizardForm.RunList.Checked[0] := False;
  WizardForm.NextButton.OnClick(WizardForm.NextButton);
end;

procedure BigTitle(TitleLabel, TextLabel: TNewStaticText; Page: TWinControl);
begin
  TitleLabel.Font.Size := 15;
  TitleLabel.Font.Style := [];
  TitleLabel.Font.Name := 'Segoe UI Semibold';
  TitleLabel.AutoSize := False;
  TitleLabel.WordWrap := True;
  TitleLabel.SetBounds(ScaleX(28), ScaleY(34), Page.Width - ScaleX(52), ScaleY(34));
  TextLabel.AutoSize := False;
  TextLabel.WordWrap := True;
  TextLabel.SetBounds(ScaleX(28), TitleLabel.Top + TitleLabel.Height + ScaleY(6), Page.Width - ScaleX(52), ScaleY(52));
end;

procedure InitializeWizard;
var
  SideWidth: Integer;
begin
  if WizardSilent then
    Exit;
  SideWidth := ScaleX(210);

  { All of them now: nothing can be extracted while the files are being installed. }
  ExtractTemporaryFiles('*.png');
  Side := TBitmapImage.Create(WizardForm);
  Side.Parent := WizardForm;
  Side.SetBounds(0, 0, SideWidth, WizardForm.ClientHeight);
  Side.Anchors := [akLeft, akTop, akBottom];
  Side.Stretch := True;
  Side.PngImage.LoadFromFile(ExpandConstant('{tmp}\side.png'));

  Mouse := TBitmapImage.Create(WizardForm);
  Mouse.Parent := WizardForm;
  Mouse.SetBounds((SideWidth - ScaleX(160)) div 2, (WizardForm.ClientHeight - ScaleX(160)) div 2, ScaleX(160), ScaleX(160));
  Mouse.Stretch := True;
  Mouse.BackColor := clNone;
  ArtShown := -1;
  ShowCheese(5);

  { The pages go to the right of the picture. }
  WizardForm.OuterNotebook.SetBounds(SideWidth, 0, WizardForm.ClientWidth - SideWidth, WizardForm.OuterNotebook.Height);
  WizardForm.MainPanel.SetBounds(0, 0, WizardForm.OuterNotebook.Width, ScaleY(130));
  WizardForm.InnerNotebook.SetBounds(ScaleX(28), ScaleY(136), WizardForm.OuterNotebook.Width - ScaleX(52), WizardForm.InnerPage.Height - ScaleY(136));
  WizardForm.WizardSmallBitmapImage.Visible := False;
  BigTitle(WizardForm.PageNameLabel, WizardForm.PageDescriptionLabel, WizardForm.MainPanel);

  { Options }
  WizardForm.SelectTasksLabel.Visible := False;
  WizardForm.TasksList.SetBounds(0, 0, WizardForm.InnerNotebook.Width, WizardForm.InnerNotebook.Height);
  WizardForm.TasksList.BorderStyle := bsNone;
  WizardForm.TasksList.MinItemHeight := ScaleY(30);

  { Progress }
  WizardForm.StatusLabel.Visible := False;
  WizardForm.FilenameLabel.Visible := False;
  WizardForm.ProgressGauge.SetBounds(0, ScaleY(4), WizardForm.InnerNotebook.Width, ScaleY(10));

  { Done }
  WizardForm.WizardBitmapImage2.Visible := False;
  BigTitle(WizardForm.FinishedHeadingLabel, WizardForm.FinishedLabel, WizardForm.FinishedPage);
  CloseButton := TNewButton.Create(WizardForm);
  CloseButton.Parent := WizardForm;
  CloseButton.SetBounds(WizardForm.BackButton.Left, WizardForm.NextButton.Top, WizardForm.NextButton.Width, WizardForm.NextButton.Height);
  CloseButton.Anchors := [akRight, akBottom];
  CloseButton.Caption := CustomMessage('CloseSetup');
  CloseButton.OnClick := @CloseWithoutOpening;
  CloseButton.Visible := False;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if WizardSilent then
    Exit;
  WizardForm.BackButton.Visible := False;
  case CurPageID of
    wpSelectTasks:
      begin
        WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
        WizardForm.PageNameLabel.Caption := CustomMessage('WelcomeTitle');
        WizardForm.PageDescriptionLabel.Caption := CustomMessage('WelcomeText');
      end;
    wpInstalling:
      begin
        WizardForm.PageNameLabel.Caption := CustomMessage('InstallingTitle');
        WizardForm.PageDescriptionLabel.Caption := CustomMessage('InstallingText');
        ShowCheese(0);
      end;
    wpFinished:
      begin
        ShowCheese(ArtSteps);
        WizardForm.FinishedHeadingLabel.Caption := CustomMessage('DoneTitle');
        { A pending restart keeps Windows' own explanation and its options. }
        if not WizardForm.YesRadio.Visible then
        begin
          WizardForm.FinishedLabel.Caption := CustomMessage('DoneText');
          WizardForm.RunList.Visible := False;
          WizardForm.NextButton.Caption := CustomMessage('LaunchApp');
          WizardForm.NextButton.Width := WizardForm.NextButton.Width + ScaleX(24);
          WizardForm.NextButton.Left := WizardForm.ClientWidth - WizardForm.NextButton.Width - ScaleX(16);
          CloseButton.Left := WizardForm.NextButton.Left - CloseButton.Width - ScaleX(8);
          CloseButton.Visible := True;
        end;
      end;
  end;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  if (not WizardSilent) and (MaxProgress > 0) then
    ShowCheese((CurProgress * ArtSteps) div MaxProgress);
end;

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
