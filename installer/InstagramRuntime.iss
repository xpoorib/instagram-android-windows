; Instagram Runtime for Windows — Inno Setup installer script
; Build: ISCC.exe installer\InstagramRuntime.iss
; Requires the self-contained publish output in ..\publish (see README).

#define MyAppName "Instagram Runtime for Windows"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Instagram Runtime for Windows contributors"
#define MyAppExeName "InstagramRuntime.exe"

[Setup]
AppId={{8F3A2B1C-4D5E-4F60-9A7B-1C2D3E4F5A6B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\InstagramRuntime
DefaultGroupName=Instagram Runtime for Windows
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=InstagramRuntime-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
MinVersion=10.0.17763
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayName={#MyAppName}
PrivilegesRequired=lowest

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  RemoveDataPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  RemoveDataPage := CreateInputQueryPage(wpWelcome,
    'Remove runtime data on uninstall?',
    'Remove Android runtime data',
    'The Android SDK, virtual devices and settings stored in %LOCALAPPDATA%\InstagramRuntime can be removed when uninstalling. ' +
    'Choose "No" to keep them (for example when reinstalling).');
  RemoveDataPage.Add('Remove runtime data:', False);
  RemoveDataPage.Values[0] := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    if RemoveDataPage.Values[0] then
    begin
      DataDir := ExpandConstant('{localappdata}\InstagramRuntime');
      if DirExists(DataDir) then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
