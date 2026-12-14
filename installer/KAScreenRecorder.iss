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

[InstallDelete]
; 1.0.x versiyalarda .NET dastur ichida edi — eski fayllarni tozalaymiz (sozlamalar %LocalAppData% da, ularga tegilmaydi)
Type: filesandordirs; Name: "{app}\*"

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

[Code]
// .NET Desktop Runtime 10 kompyuterda bo'lmasa — yuklab olib o'rnatamiz (faqat bir marta).
const
  DotNetUrl = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe';

var
  DownloadPage: TDownloadWizardPage;

function NeedsDotNet: Boolean;
var
  R: TFindRec;
begin
  Result := True;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), R) then
  begin
    Result := False;
    FindClose(R);
  end;
end;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), @OnDownloadProgress);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Code: Integer;
begin
  Result := True;
  if (CurPageID = wpReady) and NeedsDotNet then
  begin
    DownloadPage.Clear;
    DownloadPage.Add(DotNetUrl, 'windowsdesktop-runtime.exe', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        DownloadPage.SetText('Microsoft .NET o''rnatilmoqda…', 'Bu bir necha daqiqa davom etishi mumkin.');
        if not Exec(ExpandConstant('{tmp}\windowsdesktop-runtime.exe'), '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, Code)
           or ((Code <> 0) and (Code <> 3010) and (Code <> 1638)) then
        begin
          SuppressibleMsgBox('Microsoft .NET o''rnatilmadi (kod ' + IntToStr(Code) + ').' + #13#10 +
            'Internet aloqasini tekshirib, o''rnatishni qaytadan boshlang.', mbCriticalError, MB_OK, IDOK);
          Result := False;
        end;
      except
        if not DownloadPage.AbortedByUser then
          SuppressibleMsgBox('Microsoft .NET yuklab olinmadi: ' + GetExceptionMessage + #13#10 +
            'Internet aloqasini tekshirib, qaytadan urinib ko''ring.', mbCriticalError, MB_OK, IDOK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;
