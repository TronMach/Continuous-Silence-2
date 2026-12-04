; Per-user installer for Continuous Silence 2 (Inno Setup 6). Build it with make-installer.cmd.
; No admin rights: installs to %LocalAppData%\Programs\Continuous Silence 2.

#define AppName "Continuous Silence 2"
#define AppExe "Continuous Silence 2.exe"
#ifndef SourceExe
  #define SourceExe AddBackslash(SourcePath) + "..\dist\app\" + AppExe
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr GetVersionComponents(SourceExe, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVersion Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)
#define RepoUrl "https://github.com/TronMach/Continuous-Silence-2"

[Setup]
AppId={{8F2E6C1A-4B7D-4E39-9A15-3C6D2B9E7F41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=JohnMark Alpers
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
PrivilegesRequired=lowest
DisableProgramGroupPage=yes
DisableDirPage=yes
DisableReadyPage=yes
CloseApplications=no
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\dist
OutputBaseFilename=ContinuousSilence2-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "startup"; Description: "Start {#AppName} with Windows (recommended)"

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Tells the app that the installer decides about Start with Windows.
Root: HKCU; Subkey: "Software\ContinuousSilence"; ValueType: dword; ValueName: "Installed"; ValueData: 1; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ContinuousSilence"; ValueData: """{app}\{#AppExe}"""; Tasks: startup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "ContinuousSilence"; Flags: deletevalue; Tasks: not startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start {#AppName} now"; Flags: postinstall nowait

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

// The tray app has no window to close, so stop it before replacing or removing the exe.
procedure StopApp;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im "{#AppExe}"', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopApp;
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopApp;
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value, DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // Remove Start with Windows only if it points at this installation (the app can also set it from Settings).
    if RegQueryStringValue(HKCU, RunKey, 'ContinuousSilence', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, RunKey, 'ContinuousSilence');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{userappdata}\ContinuousSilence');
    if DirExists(DataDir) and not UninstallSilent then
      if MsgBox('Also delete your {#AppName} settings and log?', mbConfirmation, MB_YESNO) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
