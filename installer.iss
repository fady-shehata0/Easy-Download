; Inno Setup script for Easy Download (إيزي داونلود - التنزيل السهل)
; Build with Inno Setup 6+ (ISCC.exe installer.iss)

#ifndef MyAppVersion
#error Build this installer with build-csharp.ps1 so MyAppVersion is supplied.
#endif

#define MyAppName "إيزي داونلود - التنزيل السهل"
#define MyAppPublisher "فادي شحاته (Fady Shehata)"
#define MyAppURL "https://github.com/fady-shehata0/Easy-Download"
#define MyAppSupportURL "https://github.com/fady-shehata0/Easy-Download/issues"
#define MyAppUpdatesURL "https://github.com/fady-shehata0/Easy-Download/releases/latest"
#define MyAppExeName "EasyDownload.exe"

[Setup]
AppId={{8E3B4E7A-4C1D-4B8A-9F0D-5C2E7A9B6D31}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppSupportURL}
AppUpdatesURL={#MyAppUpdatesURL}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Easy Download - General Download Manager installer
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCopyright=Copyright (C) 2026 Fady Shehata
DefaultDirName={autopf}\Easy Download
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=LICENSE-en.txt
OutputDir=installer-output
OutputBaseFilename=EasyDownload-Setup-{#MyAppVersion}
SetupIconFile=EasyDownload\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ShowLanguageDialog=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"; LicenseFile: "LICENSE-ar.txt"
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "LICENSE-en.txt"

[CustomMessages]
arabic.DesktopIcon=إنشاء اختصار على سطح المكتب
english.DesktopIcon=Create a desktop shortcut
arabic.LaunchApp=تشغيل إيزي داونلود الآن
english.LaunchApp=Launch Easy Download now
arabic.ProgramOnTheWeb=موقع البرنامج على GitHub
english.ProgramOnTheWeb=Project page on GitHub

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Registry]
Root: HKCU; Subkey: "Software\EasyDownload"; ValueType: string; ValueName: "InstallerLanguage"; ValueData: "arabic"; Languages: arabic; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\EasyDownload"; ValueType: string; ValueName: "InstallerLanguage"; ValueData: "english"; Languages: english; Flags: uninsdeletevalue

[Files]
Source: "dist-csharp\EasyDownload.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist-csharp\yt-dlp.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist-csharp\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE-ar.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE-en.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "third-party-licenses\FFmpeg-LICENSE.txt"; DestDir: "{app}\third-party-licenses"; Flags: ignoreversion
Source: "third-party-licenses\yt-dlp-LICENSE.txt"; DestDir: "{app}\third-party-licenses"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
