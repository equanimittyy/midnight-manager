; Per-user installer: no admin rights, files under %LOCALAPPDATA%\Programs.
; Build it with ..\build.ps1, which compiles the Release app first.

#define AppName "Midnight Manager"
#define AppExe "MidnightManager.exe"
#define BuildDir "..\MidnightManager\bin\Release\net48"
#define AppVersion GetVersionNumbersString(BuildDir + "\" + AppExe)
; Must match Autostart.ValueName in the app.
#define RunValue "Midnight Manager"
; Must match RestartTask.Name in the app.
#define RestartTask "Midnight Manager"

[Setup]
; Never change AppId: Windows uses it to match upgrades and the uninstaller to this app.
AppId={{336C283B-1A22-4FA0-9301-3A04A1C74FEF}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
; Matches the mutex in Program.cs, so setup and uninstall ask the user to quit the running app first.
AppMutex=MidnightManager.Running
OutputDir=Output
OutputBaseFilename=MidnightManagerSetup-{#AppVersion}
SetupIconFile=..\MidnightManager\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Tasks]
; Offered on a fresh install only. On an upgrade the app's own "Start with Windows" switch has the final word.
Name: autostart; Description: "Start {#AppName} when Windows starts"; Check: not IsUpgrade
; The uninstaller keeps settings.ini, so without this a reinstall always brings the old settings back.
Name: defaultsettings; Description: "Use default settings"; Flags: unchecked

[InstallDelete]
; Must match the settings path in the app. The history (nights.txt) stays, because it is a record, not a setting.
Type: files; Name: "{userappdata}\{#AppName}\settings.ini"; Tasks: defaultsettings

[Files]
Source: "{#BuildDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\MidnightManager.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BuildDir}\third_party_notices.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#RunValue}"; ValueData: """{app}\{#AppExe}"" /background"; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "Open {#AppName} now"; Flags: nowait postinstall skipifsilent

[Code]
// Windows 10 before version 1903 does not include .NET Framework 4.8.
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    MsgBox('{#AppName} needs .NET Framework 4.8. Install the latest Windows updates, or get .NET Framework 4.8 from Microsoft, then run this setup again.', mbCriticalError, MB_OK);
end;

function IsUpgrade(): Boolean;
begin
  Result := RegKeyExists(HKCU, ExpandConstant('Software\Microsoft\Windows\CurrentVersion\Uninstall\{#SetupSetting("AppId")}_is1'));
end;

// The app's own "Start with Windows" switch can write the Run value even when the install task
// was unticked, so the uninstaller removes it unconditionally instead of through [Registry] flags.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#RunValue}');
    // The app removes its restart task itself, except after a kill.
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /F /TN "{#RestartTask}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  end;
end;
