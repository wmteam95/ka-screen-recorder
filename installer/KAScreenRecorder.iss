; KA Screen Recorder — Windows installer (Inno Setup 6)
; GitHub Actions: iscc /DAppVersion=1.2.3 installer\KAScreenRecorder.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{3C9E2B71-5A4D-4F0E-8B36-7E1D9A2C5F84}
AppName=KA Screen Recorder
AppVersion={#AppVersion}
AppVerName=KA Screen Recorder {#AppVersion}
AppPublisher=Kompyuter Akademiyasi (umaxmudov.uz)
AppPublisherURL=https://github.com/wmteam95/ka-screen-recorder
AppSupportURL=https://umaxmudov.uz
DefaultDirName={autopf}\KA Screen Recorder
DisableProgramGroupPage=yes
OutputDir=..\out
OutputBaseFilename=KA-Screen-Recorder-Setup-{#AppVersion}
SetupIconFile=..\src\KAScreenRecorder\app.ico
UninstallDisplayIcon={app}\KAScreenRecorder.exe
UninstallDisplayName=KA Screen Recorder
CloseApplications=yes
RestartApplications=no
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
MinVersion=10.0.19041
LicenseFile=..\LICENSE

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\KA Screen Recorder"; Filename: "{app}\KAScreenRecorder.exe"
Name: "{autodesktop}\KA Screen Recorder"; Filename: "{app}\KAScreenRecorder.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KAScreenRecorder.exe"; Description: "{cm:LaunchProgram,KA Screen Recorder}"; Flags: nowait postinstall skipifsilent
; Dastur ichidan yangilanganda (jim rejim) dasturni qayta ochish
Filename: "{app}\KAScreenRecorder.exe"; Flags: nowait postinstall skipifnotsilent runasoriginaluser

; Sozlamalar va yozuvlar ro'yxati (%LocalAppData%\KAScreenRecorder) o'chirilmaydi.
