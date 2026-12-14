; Pyramid3D.iss
; Inno Setup script for the Pyramid 3D Windows installer.
; Build it with Installer\build-installer.ps1, which passes the version from
; the VERSION file. The installer:
;   - installs to its own folder (per user by default, so updates need no
;     administrator prompt; the player may choose "all users" instead),
;   - adds Start menu and optional desktop shortcuts,
;   - registers an uninstaller under Settings > Apps,
;   - closes a running copy of the game before replacing files, and
;   - starts the game afterwards (also after a silent in-game update).

#ifndef AppVersion
  #error Run Installer/build-installer.ps1 to supply the version and checked file list.
#endif
#ifndef SourceFiles
  #error Missing Windows player file list.
#endif
#ifndef TargetDir
  #error Missing installer output directory.
#endif
#define AppName "Pyramid 3D"
#define AppExe "Pyramid3D.exe"

[Setup]
AppId={{6E7C1D2A-5B4F-4C8E-9A3D-2F1B7E0C9D41}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=DigitalRCS
AppPublisherURL=https://digitalrcs.com
AppSupportURL=https://github.com/digitalrcs/Pyramid3D
AppUpdatesURL=https://github.com/digitalrcs/Pyramid3D/releases
AppCopyright=Copyright (c) 2026 DigitalRCS. All rights reserved.
DefaultDirName={autopf}\DigitalRCS\Pyramid 3D
DefaultGroupName=DigitalRCS
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
LicenseFile=..\LICENSE.md
OutputDir={#TargetDir}
OutputBaseFilename=Pyramid3D-Setup-{#AppVersion}
SetupIconFile=..\ArtSource\Branding\Pyramid3D.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardImageFile=..\ArtSource\Branding\wizard-large.bmp
WizardSmallImageFile=..\ArtSource\Branding\wizard-small.bmp
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
; Code signing: build-installer.ps1 passes /DUseCodeSigning and defines the
; "pyramid" sign tool with /S when Installer\signing.json is set up. Inno Setup
; then signs Setup.exe and the uninstaller it embeds.
#ifdef UseCodeSigning
SignTool=pyramid
SignedUninstaller=yes
SignToolRetryCount=3
SignToolRetryDelay=2000
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
; build-installer.ps1 writes one entry per approved payload file.
; Never recursively ship a build folder or delete a player's whole data directory.
#include SourceFiles

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11"; Comment: "Standard graphics with faster startup"
Name: "{group}\{#AppName} (DirectX 12)"; Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d12"; Comment: "Ray tracing on supported cards. Initial shader setup can take longer."
Name: "{group}\{#AppName} (safe mode)"; Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11 -preset low"; Comment: "Starts on DirectX 11 with the lightest graphics"
Name: "{group}\{#AppName} Player Guide"; Filename: "{app}\Pyramid3D-PlayerGuide.pdf"
Name: "{group}\DigitalRCS website"; Filename: "https://digitalrcs.com"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11"; Tasks: desktopicon

[Run]
; Opt-in only. Let Windows manage the private-network prompt when hosting.
; A command-line install can leave the player closed with /NOLAUNCH.
Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11"; Description: "Play {#AppName} now"; Flags: nowait postinstall skipifsilent; Check: LaunchAfterSetup
Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11"; Flags: nowait skipifnotsilent; Check: LaunchAfterSetup

[Code]
function LaunchAfterSetup: Boolean;
var
  I: Integer;
begin
  Result := True;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/NOLAUNCH') = 0 then
    begin
      Result := False;
      Exit;
    end;
end;
