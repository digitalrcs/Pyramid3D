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
  #define AppVersion "1.0.0"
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
OutputDir=..\Builds\Installer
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
Source: "..\Builds\Windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*_BackUpThisFolder_ButDontShipItWithYourGame*,*_BurstDebugInformation_DoNotShip*"
; The player guide (built from docs\PlayerGuide.md). The secrets addendum is not shipped.
Source: "..\docs\Pyramid3D-PlayerGuide.pdf"; DestDir: "{app}"; Flags: ignoreversion
; The title font's licence (SIL OFL) must ship with the font (ArtSource\LICENSES-fonts.md).
Source: "..\ArtSource\Fonts\OFL-CinzelDecorative.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion

[InstallDelete]
; Remove files from older versions before copying the new ones.
Type: filesandordirs; Name: "{app}\Pyramid3D_Data"

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{#AppName} (safe mode)"; Filename: "{app}\{#AppExe}"; Parameters: "-force-d3d11 -preset low"; Comment: "Starts on DirectX 11 with the lightest graphics"
Name: "{group}\{#AppName} Player Guide"; Filename: "{app}\Pyramid3D-PlayerGuide.pdf"
Name: "{group}\DigitalRCS website"; Filename: "https://digitalrcs.com"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Co-op: let the game through the Windows Firewall on home networks (Windows asks first).
Filename: "{cmd}"; Parameters: "/c netsh advfirewall firewall delete rule name=all dir=in program=""{app}\{#AppExe}"" & netsh advfirewall firewall add rule name=""Pyramid 3D"" dir=in action=allow enable=yes profile=private,domain program=""{app}\{#AppExe}"""; Description: "Allow co-op play through Windows Firewall (Windows asks for permission)"; Verb: runas; Flags: postinstall shellexec runhidden waituntilterminated skipifsilent
Filename: "{app}\{#AppExe}"; Description: "Play {#AppName} now"; Flags: nowait postinstall skipifsilent
; After an in-game update (a silent install) start the new version straight away.
Filename: "{app}\{#AppExe}"; Flags: nowait; Check: WizardSilent
