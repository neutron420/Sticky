; Inno Setup 6 installer script for Sticky (Windows)
; Build with: iscc /DEdition=Preview /DAppVersion=0.4.0 /DSourceDir=..\dist\Sticky scripts\Sticky.iss
#ifndef Edition
  #define Edition "Preview"
#endif
#ifndef AppVersion
  #define AppVersion "0.4.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\Sticky"
#endif

[Setup]
AppId={{8E9B7D12-5C4A-4B21-9A3E-71D5C2F084A1}
AppName=Sticky
AppVersion={#AppVersion}
AppVerName=Sticky {#AppVersion} ({#Edition})
AppPublisher=Sticky
DefaultDirName={localappdata}\Programs\Sticky
DefaultGroupName=Sticky
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=Sticky-{#Edition}-{#AppVersion}-Setup
SetupIconFile=..\assets\icons\cat.ico
UninstallDisplayIcon={app}\Sticky.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "startup"; Description: "Start Sticky when Windows starts"; Flags: unchecked
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "{#SourceDir}\Sticky.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\User-Guide.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\assets\*"; DestDir: "{app}\assets"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Sticky"; Filename: "{app}\Sticky.exe"; WorkingDir: "{app}"; Comment: "Sticky — Quick edge-docked notes for Windows"
Name: "{autodesktop}\Sticky"; Filename: "{app}\Sticky.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Sticky"; ValueData: """{app}\Sticky.exe"""; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Sticky.exe"; Description: "Launch Sticky"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill"; Parameters: "/IM Sticky.exe /F"; Flags: runhidden skipifdoesntexist; RunOnceId: "KillSticky"

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/IM Sticky.exe /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;
