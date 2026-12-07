; FileTrace installer (Inno Setup 6). Built by build/publish.ps1:
;   ISCC /DAppVersion=1.0.0 /DSourceDir=<publish folder> /DOutputDir=<dist> FileTrace.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\dist\FileTrace-" + AppVersion + "-win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\dist"
#endif
#define ServiceName "FileTraceService"

[Setup]
AppId={{6F1E3C2A-8B4D-4E7A-9C15-3D2F7A9B0E41}
AppName=FileTrace
AppVersion={#AppVersion}
AppVerName=FileTrace {#AppVersion}
AppPublisher=kayrakok
AppPublisherURL=https://github.com/kayrakok/kayrakok
AppSupportURL=https://github.com/kayrakok/kayrakok/issues
VersionInfoVersion={#AppVersion}
VersionInfoProductName=FileTrace
DefaultDirName={autopf}\FileTrace
DefaultGroupName=FileTrace
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename=FileTrace-{#AppVersion}-win-x64-setup
SetupIconFile=..\..\src\FileTrace.App\Assets\FileTrace.ico
UninstallDisplayIcon={app}\FileTrace.exe
UninstallDisplayName=FileTrace
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
LicenseFile=..\..\LICENSE
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.AutoStart=Oturum açıldığında FileTrace'i bildirim alanında başlat
en.AutoStart=Start FileTrace in the notification area when I sign in
tr.Launch=FileTrace'i şimdi aç
en.Launch=Open FileTrace now
tr.DeleteData=FileTrace'in kaydettiği dosya geçmişi ve ayarlar da silinsin mi?%n%nHayır derseniz veriler korunur ve yeniden kurulumda kullanılır.
en.DeleteData=Also delete the file history and settings recorded by FileTrace?%n%nIf you choose No the data is kept and used if you reinstall.
tr.ServiceDesc=Dosya ve klasör hareketlerini NTFS değişiklik günlüğünden kaydeder. Veriler yalnızca bu bilgisayarda kalır.
en.ServiceDesc=Records file and folder movements from the NTFS change journal. Data stays on this computer.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:AutoStart}"

[Dirs]
Name: "{commonappdata}\FileTrace"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\FileTrace"; Filename: "{app}\FileTrace.exe"
Name: "{autodesktop}\FileTrace"; Filename: "{app}\FileTrace.exe"; Tasks: desktopicon

[Run]
; Background service (LocalSystem) that reads the NTFS change journal.
Filename: "{sys}\sc.exe"; Parameters: "create {#ServiceName} binPath= ""\""{app}\FileTrace.Service.exe\"""" start= delayed-auto DisplayName= ""FileTrace"""; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "config {#ServiceName} binPath= ""\""{app}\FileTrace.Service.exe\"""" start= delayed-auto"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "description {#ServiceName} ""{cm:ServiceDesc}"""; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "failure {#ServiceName} reset= 86400 actions= restart/60000/restart/60000/restart/300000"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "start {#ServiceName}"; Flags: runhidden waituntilterminated
Filename: "{app}\FileTrace.exe"; Parameters: "--enable-autostart"; Tasks: autostart; Flags: runasoriginaluser runhidden waituntilterminated
Filename: "{app}\FileTrace.exe"; Description: "{cm:Launch}"; Flags: postinstall nowait skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM FileTrace.exe"; Flags: runhidden; RunOnceId: "KillApp"
Filename: "{app}\FileTrace.exe"; Parameters: "--disable-autostart"; Flags: runhidden waituntilterminated; RunOnceId: "Autostart"
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -Command ""Stop-Service -Name {#ServiceName} -Force -ErrorAction SilentlyContinue"""; Flags: runhidden waituntilterminated; RunOnceId: "StopService"
Filename: "{sys}\sc.exe"; Parameters: "delete {#ServiceName}"; Flags: runhidden waituntilterminated; RunOnceId: "DeleteService"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
procedure StopRunning();
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -Command "Stop-Service -Name {#ServiceName} -Force -ErrorAction SilentlyContinue"',
    '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM FileTrace.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  // Upgrades: release file locks held by the service and the app.
  StopRunning();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    if UninstallSilent then exit;
    if MsgBox(ExpandConstant('{cm:DeleteData}'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    begin
      DelTree(ExpandConstant('{commonappdata}\FileTrace'), True, True, True);
      DelTree(ExpandConstant('{localappdata}\FileTrace'), True, True, True);
    end;
  end;
end;
