; Inno Setup script for CopyAll Windows.
; Build locally:  iscc installer\clipwell.iss
; CI passes /DPublishDir and /DAppVersion; defaults below suit a local build.

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\src\Clipwell.Win\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
#endif

[Setup]
AppId={{8B7A2E64-3F4D-4C8A-9E11-C11BCE110001}
AppName=CopyAll
AppVersion={#AppVersion}
AppPublisher=Mio Miao Labs LLC
AppPublisherURL=https://clipwell.mioerlab.com/
DefaultDirName={autopf}\CopyAll
DefaultGroupName=CopyAll
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=output
OutputBaseFilename=CopyAll-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
; Simplified Chinese is not bundled with stock Inno Setup; add the unofficial
; ChineseSimplified.isl to the repo later if a localized installer is wanted.
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "launchatlogin"; Description: "Start CopyAll when Windows starts"; GroupDescription: "Startup:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\CopyAll"; Filename: "{app}\Clipwell.exe"
Name: "{autodesktop}\CopyAll"; Filename: "{app}\Clipwell.exe"; Tasks: launchatlogin

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
    ValueName: "CopyAll"; ValueData: """{app}\Clipwell.exe"""; Flags: uninsdeletevalue; Tasks: launchatlogin

[Run]
Filename: "{app}\Clipwell.exe"; Description: "Launch CopyAll"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill"; Parameters: "/im Clipwell.exe /f"; Flags: runhidden skipifdoesntexist; RunOnceId: "KillCopyAll"
