; Windows installer built from the publish output with Inno Setup 6.3 or
; newer:
;
;   iscc /DVersion=0.1.0 /DArch=x86_64 /DPublishDir=...\publish ^
;        /DOutputDir=dist packaging\windows\wapfast.iss
;
; PublishDir is the dotnet publish output: wapfast.exe with its managed and
; native libraries, the Windows App SDK runtime, assets and locale
; resources, which this installs as one tree. Arch matches the Rust target:
; x86_64 or aarch64. Installation uses the current user's Programs folder
; and does not need administrator rights. Updates close a running copy
; before replacing it. Releases ship this as the first-install companion of
; the Windows Installer package (wapfast.wxs): the updater prefers the MSI,
; and this setup program is the fallback download it asks for by name
; (<slug>-v<version>-<arch>-pc-windows-msvc-setup.exe).

#ifndef Version
  #error Version must be defined on the ISCC command line
#endif
#ifndef Arch
  #error Arch must be defined on the ISCC command line (x86_64 or aarch64)
#endif
#ifndef NumericVersion
  #define NumericVersion Version
#endif
#ifndef PublishDir
  #error PublishDir must be defined on the ISCC command line
#endif
#ifndef OutputDir
  #error OutputDir must be defined on the ISCC command line
#endif
#if Arch == "aarch64"
  #define InnoArch "arm64"
#else
  #define InnoArch "x64compatible"
#endif

#define AppName "WapFast"
#define AppExeName "wapfast.exe"

[Setup]
; Never change: this is how Windows tells an update from a new program.
AppId={{F2512314-384A-4002-9933-AB840FD01639}
AppName={#AppName}
AppVersion={#Version}
AppVerName={#AppName} {#Version}
AppPublisher=Carmine Paolino
AppCopyright=© 2026 Carmine Paolino
AppPublisherURL=https://github.com/Coobyk/wapfast
AppSupportURL=https://github.com/Coobyk/wapfast/issues
AppUpdatesURL=https://github.com/Coobyk/wapfast/releases
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed={#InnoArch}
ArchitecturesInstallIn64BitMode={#InnoArch}
MinVersion=10.0
LicenseFile=..\..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=wapfast-v{#Version}-{#Arch}-pc-windows-msvc-setup
SetupIconFile=wapfast.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\{#AppExeName}
VersionInfoVersion={#NumericVersion}.0

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
; The publish tree: the executable, its managed and native libraries, the
; Windows App SDK runtime, assets and locale resources, in their own folders.
; Upgrades replace it wholesale, so files an older version shipped and the
; new one does not are removed rather than left beside the new program.
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

Source: "wapfast-installer.txt"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; AppId keeps upgrades in the existing installation directory. Remove the
; previous shortcuts. No fastsapp.exe shim is installed: no updater of the
; egui era knows this program, and a copy under that name would only ever be
; mistaken for the old application.
Type: files; Name: "{autoprograms}\FastsApp.lnk"
Type: files; Name: "{autodesktop}\FastsApp.lnk"
Type: files; Name: "{app}\fastsapp.exe"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; AppUserModelID: "me.paolino.wapfast"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon; AppUserModelID: "me.paolino.wapfast"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent
