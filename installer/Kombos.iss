; Κόμβος (Kombos) - Inno Setup installer script.
; ΣΗΜΕΙΩΣΗ: το #define MyAppVersion παρακάτω πρέπει να ενημερώνεται χειροκίνητα ώστε να ταιριάζει με το
; Kombos.Localization.L.AppVersion σε κάθε νέα έκδοση - δεν διαβάζεται αυτόματα από τον πηγαίο κώδικα.
;
; Πώς χτίζεται:
;   1. dotnet publish ..\Kombos.csproj -c Release -r win-x64 --self-contained false -o ..\publish
;      (framework-dependent - χρειάζεται .NET 11 Desktop Runtime εγκατεστημένο στον υπολογιστή-στόχο)
;   2. Άνοιξε αυτό το αρχείο με τον Inno Setup Compiler (ISCC.exe Kombos.iss) ή πάτησε Compile.
;   3. Το KombosSetup-<version>.exe βγαίνει στο installer\output\.

; Inno Setup 7 (ή νεότερο) είναι υποχρεωτικό: το script χρησιμοποιεί τις ρυθμίσεις του 7 και χτίζεται με το ίδιο εργαλείο τοπικά και στο CI.
#if Ver < EncodeVer(7, 0, 0)
  #error This script needs Inno Setup 7 or later (see tools\ci-install-inno.ps1).
#endif

#define MyAppName "Κόμβος"
#define MyAppNameAscii "Kombos"
#define MyAppVersion "5.0.0"
#define MyAppPublisher "gs-applabs"
#define MyAppURL "https://github.com/gs-applabs/Kombos"
#define MyAppExeName "Kombos.exe"
#define MyPublishDir "..\publish"

[Setup]
AppId={{B3D8F2A1-6C4E-4A9F-9D2B-1E7F5C8A3B60}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Kombos Setup
VersionInfoProductName=Kombos
VersionInfoCopyright=Copyright (c) 2026 gs-applabs
DefaultDirName={autopf}\{#MyAppNameAscii}
DefaultGroupName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
OutputDir=output
OutputBaseFilename=KombosSetup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dynamic
; Εικονίδιο του ίδιου του installer + εικόνες των σελίδων του οδηγού (100/150/200 % DPI) με το εικονίδιο του Κόμβου.
SetupIconFile=..\kombos.ico
; Ο οδηγός ακολουθεί το ανοιχτό/σκούρο θέμα των Windows (dynamic, ελέγχεται μία φορά στην εκκίνηση του Setup). Οι εικόνες φτιάχνονται από
; tools\make-wizard-art.py: ψηλή εικόνα ανοιχτή + βαθύτερη σκούρα, μικρή εικόνα PNG με ΔΙΑΦΑΝΕΣ φόντο (κανένα λευκό τετράγωνο σε σκούρη σελίδα).
WizardImageFile=wizard-product-light.png
WizardImageFileDynamicDark=wizard-product-dark.png
WizardImageBackColor=#FBF8F3
WizardImageBackColorDynamicDark=#1B1713
WizardSmallImageFile=wizard\small-100.png,wizard\small-125.png,wizard\small-150.png,wizard\small-200.png
WizardSmallImageFileDynamicDark=wizard\small-100.png,wizard\small-125.png,wizard\small-150.png,wizard\small-200.png
DisableProgramGroupPage=yes
DisableWelcomePage=no
; v4.9.4: εγκατάσταση για όλους τους χρήστες στο Program Files (το εκτελέσιμο δεν είναι εγγράψιμο από απλό χρήστη). Οι ρυθμίσεις
; μένουν στο %AppData%\Kombos. Παλιά per-user εγκατάσταση απαιτεί χειροκίνητη απεγκατάσταση, βλ. RemovePerUserInstall.
PrivilegesRequired=admin
; Άδεια MIT (αρχείο LICENSE στη ρίζα του repo): εμφανίζεται ως σελίδα στον οδηγό εγκατάστασης.
LicenseFile=..\LICENSE
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
UninstallDisplayName={#MyAppName}
; Ο κώδικας διαβάζει/καθαρίζει ΣΚΟΠΙΜΑ τα per-user (HKCU) στοιχεία μιας παλιάς per-user εγκατάστασης.
UsedUserAreasWarning=no
; Σύντομη περιγραφή εφαρμογής - βλ. README.md για την πλήρη λίστα λειτουργιών.
AppComments=Τοπικός hub 39+ εργαλείων AI με τον Claude ως κεντρικό agent.

; Το Greek.isl ΔΕΝ είναι από τις "επίσημες" γλώσσες που έρχονται προεγκατεστημένες με το Inno Setup -
; είναι το unofficial community translation από το ίδιο το επίσημο repo του Inno Setup
; (jrsoftware/issrc, Files/Languages/Unofficial/Greek.isl). Μπαίνει ΠΡΩΤΟ ώστε να είναι η προεπιλογή -
; η ίδια η εφαρμογή είναι ούτως ή άλλως πλήρως ελληνική στο πρώτο άνοιγμά της, οπότε το βήμα
; εγκατάστασης έπρεπε να ταιριάζει. Το αρχείο είναι αντιγραμμένο εδώ (Languages\Greek.isl) ώστε το
; script να μεταγλωττίζεται ίδιο σε οποιοδήποτε μηχάνημα, χωρίς να χρειάζεται να υπάρχει ήδη
; εγκατεστημένο στο τοπικό Inno Setup.
[Languages]
Name: "greek"; MessagesFile: "Languages\Greek.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
greek.PlayIntro=Προβολή εισαγωγής Κόμβου (15 δευτ.)
english.PlayIntro=Watch the Kombos introduction (15 s)
french.PlayIntro=Voir l’introduction Kombos (15 s)
german.PlayIntro=Kombos-Einführung ansehen (15 s)
greek.RepairTitle=Επιδιόρθωση εγκατάστασης Κόμβου
english.RepairTitle=Repair Kombos installation
french.RepairTitle=Réparer l’installation de Kombos
german.RepairTitle=Kombos-Installation reparieren
greek.RepairDetails=Επαναφορά των αρχείων της ίδιας έκδοσης χωρίς διαγραφή ρυθμίσεων, συζητήσεων ή αλλαγή εκκίνησης.
english.RepairDetails=Restore files of the same version without deleting settings, conversations or changing startup preferences.
french.RepairDetails=Restaurer les fichiers de la même version sans supprimer les paramètres ou conversations ni modifier le démarrage.
german.RepairDetails=Dateien derselben Version wiederherstellen, ohne Einstellungen, Unterhaltungen oder Autostart zu ändern.
greek.RepairUnavailable=Απαιτείται εγκατεστημένη ίδια έκδοση του Κόμβου. Η επιδιόρθωση ακυρώθηκε.
english.RepairUnavailable=Repair requires the same installed version of Kombos. Repair cancelled.
french.RepairUnavailable=La réparation nécessite la même version installée de Kombos. Réparation annulée.
german.RepairUnavailable=Die Reparatur erfordert dieselbe installierte Kombos-Version. Reparatur abgebrochen.
greek.StartWithWindowsTask=Εκκίνηση του %1 μαζί με τα Windows
english.StartWithWindowsTask=Start %1 with Windows
french.StartWithWindowsTask=Démarrer %1 avec Windows
german.StartWithWindowsTask=%1 mit Windows starten
greek.OldInstallRemains=Εντοπίστηκε παλαιότερη εγκατάσταση του Κόμβου ανά χρήστη. Κλείστε τον Κόμβο, απεγκαταστήστε τον από τις Ρυθμίσεις των Windows με τον αρχικό λογαριασμό, επιλέξτε διατήρηση δεδομένων και εκτελέστε ξανά το Setup. Αν επιθυμείτε εκκίνηση με τα Windows, επιλέξτε ξανά τη σχετική εργασία.
english.OldInstallRemains=An earlier per-user Kombos installation was detected. Exit Kombos, uninstall it in Windows Settings under its original user account, keep settings and conversations, then run Setup again. If desired, select Start with Windows again.
french.OldInstallRemains=Une ancienne installation de Kombos par utilisateur a été détectée. Quittez Kombos, désinstallez-le dans les paramètres Windows avec le compte d’origine, conservez les données et relancez le programme d’installation. Si souhaité, sélectionnez à nouveau le démarrage avec Windows.
german.OldInstallRemains=Eine ältere benutzerspezifische Kombos-Installation wurde erkannt. Beenden Sie Kombos, deinstallieren Sie es in den Windows-Einstellungen unter dem ursprünglichen Konto, behalten Sie die Daten und starten Sie Setup erneut. Wählen Sie bei Bedarf den Windows-Autostart erneut.
greek.DeleteSettings=Να διαγραφούν και οι ρυθμίσεις και οι συζητήσεις του Κόμβου (%AppData%\Kombos);
english.DeleteSettings=Also delete the Kombos settings and conversations (%AppData%\Kombos)?
french.DeleteSettings=Supprimer aussi les paramètres et les conversations de Kombos (%AppData%\Kombos) ?
german.DeleteSettings=Auch die Kombos-Einstellungen und -Unterhaltungen (%AppData%\Kombos) löschen?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startupicon"; Description: "{cm:StartWithWindowsTask,{#MyAppName}}"; Flags: unchecked

[Files]
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; "Εκκίνηση με τα Windows": ίδια τιμή Run του χρήστη που γράφει και η ίδια η εφαρμογή (Ρυθμίσεις), όχι συντόμευση στον φάκελο Startup
; (στην εγκατάσταση admin αυτός θα ήταν του λογαριασμού που ανέβηκε με UAC). Σβήνεται στην απεγκατάσταση.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppNameAscii}"; ValueData: """{app}\{#MyAppExeName}"""; Tasks: startupicon; Flags: uninsdeletevalue; Check: IsNormalInstall

; Also clean an autostart entry enabled later in the app.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#MyAppNameAscii}"; Flags: dontcreatekey uninsdeletevalue; Check: IsNormalInstall

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--installer-intro {language}"; Description: "{cm:PlayIntro}"; Flags: unchecked waituntilterminated postinstall skipifsilent runasoriginaluser; Check: IsNormalInstall
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent; Check: IsNormalInstall

[Code]
// Legacy per-user migration requires explicit manual uninstall under the original user.
// Never run a user-controlled registry command or delete its selected directory elevated.
const
  // ΜΙΑ αγκύλη: ένα string της Pascal δεν είναι τιμή του [Setup] - το "{{" θα έμενε δύο αγκύλες και δεν θα ταίριαζε ποτέ.
  OldUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{B3D8F2A1-6C4E-4A9F-9D2B-1E7F5C8A3B60}_is1';
  RunKeyPath = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  HadAutostart: Boolean;
  RepairMode: Boolean;
  RepairDir: String;

function IsNormalInstall: Boolean;
begin
  Result := not RepairMode;
end;

function ReadRepairTarget(var Dir: String): Boolean;
var
  Version: String;
begin
  Dir := '';
  Result := RegQueryStringValue(HKLM64, OldUninstallKey, 'DisplayVersion', Version) and
    (Version = '{#MyAppVersion}') and
    RegQueryStringValue(HKLM64, OldUninstallKey, 'InstallLocation', Dir) and (Dir <> '');
  if Result then Dir := RemoveBackslashUnlessRoot(Dir);
end;

function InitializeSetup: Boolean;
var
  I: Integer;
  ExplicitRepair: Boolean;
begin
  ExplicitRepair := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/REPAIR') = 0 then ExplicitRepair := True;
  RepairMode := ReadRepairTarget(RepairDir);
  Result := not ExplicitRepair or RepairMode;
  if not Result then
  begin
    Log('Repair refused: matching installed version and scope required.');
    SuppressibleMsgBox(CustomMessage('RepairUnavailable'), mbError, MB_OK, IDOK);
  end;
end;

procedure InitializeWizard();
begin
  if RepairMode then
  begin
    WizardForm.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel1.Caption := CustomMessage('RepairTitle');
    WizardForm.WelcomeLabel2.Caption := CustomMessage('RepairDetails');
    WizardForm.DirEdit.Text := RepairDir;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := RepairMode and ((PageID = wpSelectDir) or (PageID = wpSelectTasks));
end;

function StartupShortcut: String;
begin
  Result := ExpandConstant('{userstartup}\{#MyAppName}.lnk');
end;

function RunValueSet(Root: Integer; Name: String): Boolean;
var
  Value: String;
begin
  Result := RegQueryStringValue(Root, RunKeyPath, Name, Value) and (Value <> '');
end;

// Read-only admission: no registry-selected command, process or directory is used.
function RemovePerUserInstall: String;
begin
  Result := '';
  HadAutostart := RunValueSet(HKCU, '{#MyAppNameAscii}') or RunValueSet(HKLM, '{#MyAppNameAscii}') or FileExists(StartupShortcut);
  if RegKeyExists(HKCU, OldUninstallKey) or
     FileExists(ExpandConstant('{localappdata}\Programs\Kombos\{#MyAppExeName}')) then
  begin
    Log('KOMBOS_LEGACY_PER_USER_MANUAL_MIGRATION_REQUIRED');
    Result := OldUninstallKey;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Left: String;
begin
  Result := '';
  if RepairMode then
  begin
    if not ReadRepairTarget(Left) then Result := CustomMessage('RepairUnavailable')
    else if (CompareText(Left, RepairDir) <> 0) or
      (CompareText(RemoveBackslashUnlessRoot(WizardDirValue), RepairDir) <> 0) then
      Result := CustomMessage('RepairUnavailable');
    // No per-user migration, task or autostart rewrite on same-version repair.
    Exit;
  end;
  Left := RemovePerUserInstall;
  if Left <> '' then
    Result := CustomMessage('OldInstallRemains');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  // το παλιό αντίγραφο ξεκινούσε με τα Windows: η ίδια επιθυμία προεπιλέγεται για το νέο
  if not RepairMode and (CurPageID = wpSelectTasks) and HadAutostart then
    WizardSelectTasks('startupicon');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // σιωπηλή αναβάθμιση από per-user με εκκίνηση Windows: δεν υπάρχει σελίδα επιλογών, η επιθυμία μεταφέρεται ρητά
  if not RepairMode and (CurStep = ssPostInstall) and WizardSilent and HadAutostart and not WizardIsTaskSelected('startupicon') then
    RegWriteStringValue(HKCU, RunKeyPath, '{#MyAppNameAscii}', '"' + ExpandConstant('{app}\{#MyAppExeName}') + '"');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Ό,τι δείχνει στο αφαιρούμενο πρόγραμμα φεύγει (η εφαρμογή γράφει η ίδια τιμή Run όταν ο χρήστης ζητήσει "Εκκίνηση με τα Windows").
    RegDeleteValue(HKCU, RunKeyPath, '{#MyAppNameAscii}');
    RegDeleteValue(HKLM, RunKeyPath, '{#MyAppNameAscii}');
    DataDir := ExpandConstant('{userappdata}\{#MyAppNameAscii}');
    // Οι ρυθμίσεις διαγράφονται ΜΟΝΟ αν το πει ο χρήστης (ποτέ σε σιωπηλή απεγκατάσταση)
    if DirExists(DataDir) and (not UninstallSilent) then
      if MsgBox(CustomMessage('DeleteSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
