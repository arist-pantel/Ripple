[Setup]
AppId=AristPantel.Ripple
AppName=Ripple
AppVersion=1.2.0
AppPublisher=arist-pantel
AppPublisherURL=https://github.com/arist-pantel/Ripple
DefaultDirName={localappdata}\Programs\Ripple
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.17763
OutputDir=..\bin
OutputBaseFilename=RippleSetup
SetupIconFile=Ripple.ico
UninstallDisplayIcon={app}\Ripple.exe
WizardStyle=modern
Compression=lzma2
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.2.0.0
#ifdef Sandbox
Uninstallable=yes
CreateUninstallRegKey=no
UsePreviousAppDir=no
UninstallFilesDir={app}
#else
Uninstallable=yes
#endif

[Tasks]
Name: "startup"; Description: "Launch Ripple when I sign in to Windows"; GroupDescription: "Startup:"

[Files]
Source: "..\bin\Ripple.exe"; DestDir: "{app}"; Flags: ignoreversion

#ifndef Sandbox
[Icons]
Name: "{userprograms}\Ripple"; Filename: "{app}\Ripple.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Ripple"; ValueData: """{app}\Ripple.exe"""; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Ripple"; Tasks: not startup; Flags: deletevalue uninsdeletevalue

[Run]
Filename: "{app}\Ripple.exe"; Description: "Open Ripple"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{localappdata}\Ripple\layout.txt"
Type: dirifempty; Name: "{localappdata}\Ripple"
#endif
