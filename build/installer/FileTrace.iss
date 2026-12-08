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
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
tr.AutoStart=Oturum açıldığında FileTrace'i bildirim alanında başlat
en.AutoStart=Start FileTrace in the notification area when I sign in
tr.Launch=FileTrace'i şimdi aç
en.Launch=Open FileTrace now
tr.DeleteData=FileTrace'in kaydettiği dosya geçmişi ve ayarlar da silinsin mi?%n%nHayır derseniz veriler korunur ve yeniden kurulumda kullanılır.
en.DeleteData=Also delete the file history and settings recorded by FileTrace?%n%nIf you choose No the data is kept and used if you reinstall.
tr.ServiceDesc=Dosya ve klasör hareketlerini NTFS değişiklik günlüğünden kaydeder. Veriler yalnızca bu bilgisayarda kalır.
en.ServiceDesc=Records file and folder movements from the NTFS change journal. Data stays on this computer.

tr.InstallingService=FileTrace hizmeti kuruluyor...
en.InstallingService=Installing the FileTrace service...

de.AutoStart=FileTrace bei der Anmeldung im Infobereich starten
fr.AutoStart=Démarrer FileTrace dans la zone de notification à l’ouverture de session
es.AutoStart=Iniciar FileTrace en el área de notificación al iniciar sesión
pt.AutoStart=Iniciar o FileTrace na área de notificação ao entrar
ru.AutoStart=Запускать FileTrace в области уведомлений при входе в систему
de.Launch=FileTrace jetzt öffnen
fr.Launch=Ouvrir FileTrace maintenant
es.Launch=Abrir FileTrace ahora
pt.Launch=Abrir o FileTrace agora
ru.Launch=Открыть FileTrace сейчас
de.DeleteData=Auch den von FileTrace aufgezeichneten Dateiverlauf und die Einstellungen löschen?%n%nBei „Nein“ bleiben die Daten erhalten und werden bei einer Neuinstallation verwendet.
fr.DeleteData=Supprimer aussi l’historique des fichiers et les paramètres enregistrés par FileTrace ?%n%nSi vous choisissez Non, les données sont conservées et réutilisées en cas de réinstallation.
es.DeleteData=¿Eliminar también el historial de archivos y la configuración registrados por FileTrace?%n%nSi elige No, los datos se conservan y se usan si vuelve a instalarlo.
pt.DeleteData=Excluir também o histórico de arquivos e as configurações registrados pelo FileTrace?%n%nSe escolher Não, os dados serão mantidos e usados se você reinstalar.
ru.DeleteData=Удалить также историю файлов и настройки, записанные FileTrace?%n%nЕсли выбрать «Нет», данные сохранятся и будут использованы при повторной установке.
de.ServiceDesc=Zeichnet Datei- und Ordnerbewegungen aus dem NTFS-Änderungsjournal auf. Die Daten bleiben auf diesem Computer.
fr.ServiceDesc=Enregistre les déplacements de fichiers et de dossiers à partir du journal des modifications NTFS. Les données restent sur cet ordinateur.
es.ServiceDesc=Registra los movimientos de archivos y carpetas a partir del diario de cambios NTFS. Los datos permanecen en este equipo.
pt.ServiceDesc=Registra a movimentação de arquivos e pastas a partir do diário de alterações NTFS. Os dados ficam neste computador.
ru.ServiceDesc=Записывает перемещения файлов и папок из журнала изменений NTFS. Данные остаются на этом компьютере.
de.InstallingService=FileTrace-Dienst wird installiert...
fr.InstallingService=Installation du service FileTrace...
es.InstallingService=Instalando el servicio FileTrace...
pt.InstallingService=Instalando o serviço FileTrace...
ru.InstallingService=Установка службы FileTrace...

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
; Background service (LocalSystem) that reads the NTFS change journal. Registered through the SCM API.
Filename: "{app}\FileTrace.Service.exe"; Parameters: "--install --description ""{cm:ServiceDesc}"""; StatusMsg: "{cm:InstallingService}"; Flags: runhidden waituntilterminated
Filename: "{app}\FileTrace.exe"; Parameters: "--enable-autostart"; Tasks: autostart; Flags: runasoriginaluser runhidden waituntilterminated
; Unticked: record the choice so the app does not turn autostart on by itself at its first start.
Filename: "{app}\FileTrace.exe"; Parameters: "--disable-autostart"; Tasks: not autostart; Flags: runasoriginaluser runhidden waituntilterminated
Filename: "{app}\FileTrace.exe"; Description: "{cm:Launch}"; Flags: postinstall nowait skipifsilent runasoriginaluser

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM FileTrace.exe"; Flags: runhidden; RunOnceId: "KillApp"
Filename: "{app}\FileTrace.exe"; Parameters: "--disable-autostart"; Flags: runhidden waituntilterminated; RunOnceId: "Autostart"
Filename: "{app}\FileTrace.Service.exe"; Parameters: "--uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveService"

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
