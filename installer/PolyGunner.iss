; PolyGunner installer (Inno Setup 6). Built by build\publish.ps1 (or publish.bat), which passes /DAppVersion from
; Directory.Build.props and compiles from the self-contained publish it has just made in artifacts\app\.
; Same routine as Hunches & Herrings. Per user, no admin rights.
;
;   Engine + default campaign:  %LocalAppData%\Programs\PolyGunner\ (fixed, so [InstallDelete] can safely start it clean)
;   Shortcuts:   Start menu "PolyGunner" (play) and "PolyGunner Editor"; desktop as an option, unticked
;   Files:       .pgcampaign (a shared campaign) opens in the editor; right-click > Play plays it
;   Kept:        Documents\PolyGunner (your campaigns, shared files and exported games' default folder) and
;                %LocalAppData%\PolyGunner (editor settings) are never removed by uninstall
;
; AppId never changes: it is how a newer setup finds and upgrades an older install.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#define AppName "PolyGunner"
#define AppExe "PolyGunner.exe"
#define AppBlurb "Retro polygon rail shooter"
#define EditorBlurb "Make, edit, share and export PolyGunner campaigns"
#define ProgId "PolyGunner.Campaign"

[Setup]
AppId={{3E6B1C7A-8F2D-4B59-A0C4-6D1E9F27B843}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Gavin Nicholls
AppCopyright=Copyright (c) 2026 Gavin Nicholls (MIT)
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} setup
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; MIT needs no acceptance: shown as an information page
InfoBeforeFile=..\LICENSE
SetupIconFile=..\src\PolyGunner\Assets\PolyGunner.ico
; Artwork drawn from the icon by tools\icon\make-installer-art.ps1; Inno picks the size that suits the screen scaling
WizardImageFile=WizardImage.bmp,WizardImage@2x.bmp
WizardSmallImageFile=WizardSmallImage.bmp,WizardSmallImage@2x.bmp
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName} {#AppVersion}
OutputBaseFilename=PolyGunner-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=no
UsePreviousTasks=yes
ChangesAssociations=yes
; The game running is checked in [Code]: it's never closed for the player
CloseApplications=no
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create &desktop shortcuts"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "association"; Description: "Open shared campaigns (.pgcampaign files) with PolyGunner"; GroupDescription: "Files:"

[InstallDelete]
; The folder holds nothing but the engine and the shipped campaigns: start clean (an older self-contained build may
; leave dlls a new one doesn't use). Your own campaigns are in Documents\PolyGunner and aren't touched.
Type: filesandordirs; Name: "{app}\*"

[Files]
Source: "..\artifacts\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--play"; Comment: "{#AppBlurb}"
Name: "{autoprograms}\{#AppName} Editor"; Filename: "{app}\{#AppExe}"; Comment: "{#EditorBlurb}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--play"; Comment: "{#AppBlurb}"; Tasks: desktopicon
Name: "{autodesktop}\{#AppName} Editor"; Filename: "{app}\{#AppExe}"; Comment: "{#EditorBlurb}"; Tasks: desktopicon

[Registry]
; .pgcampaign -> PolyGunner.Campaign: open (the default) imports it into the editor; Play plays it straight from the file.
; HKA is the current user's classes for a per-user install. Removed again on uninstall.
Root: HKA; Subkey: "Software\Classes\.pgcampaign"; ValueType: string; ValueName: ""; ValueData: "{#ProgId}"; Flags: uninsdeletevalue; Tasks: association
Root: HKA; Subkey: "Software\Classes\.pgcampaign\OpenWithProgids"; ValueType: string; ValueName: "{#ProgId}"; ValueData: ""; Flags: uninsdeletevalue; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}"; ValueType: string; ValueName: ""; ValueData: "PolyGunner campaign"; Flags: uninsdeletekey; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExe},0"; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell"; ValueType: string; ValueName: ""; ValueData: "open"; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell\open"; ValueType: string; ValueName: ""; ValueData: "Open in PolyGunner Editor"; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell\play"; ValueType: string; ValueName: ""; ValueData: "Play in PolyGunner"; Tasks: association
Root: HKA; Subkey: "Software\Classes\{#ProgId}\shell\play\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" --play ""%1"""; Tasks: association

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--play"; Description: "Play {#AppName}"; Flags: postinstall nowait skipifsilent unchecked
Filename: "{app}\{#AppExe}"; Description: "Open the {#AppName} Editor"; Flags: postinstall nowait skipifsilent unchecked

[UninstallDelete]
; Only the engine's folder. Your campaigns (Documents\PolyGunner) and editor settings are kept.
Type: filesandordirs; Name: "{app}"

[Code]
function IsProcessRunning(const FileName: String): Boolean;
var
  Locator, Service, Items: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery('SELECT ProcessId, ExecutablePath FROM Win32_Process WHERE Name = "' + FileName + '"');
    Result := Items.Count > 0;
  except
    Result := False; { can't tell: carry on (a locked file still makes setup ask) }
  end;
end;

{ The game holds the files this setup replaces: ask the player to close it (never closed for them) }
function GameClosed(const What: String): Boolean;
begin
  Result := True;
  while IsProcessRunning('{#AppExe}') do
  begin
    if MsgBox('Please close {#AppName} (and its editor) before ' + What + '. Save your campaign first with File > Save.' + #13#10#13#10 +
              'Then choose Retry.', mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

function InitializeSetup: Boolean;
begin
  if WizardSilent then
    Result := not IsProcessRunning('{#AppExe}')
  else
    Result := GameClosed('installing');
end;

function InitializeUninstall: Boolean;
begin
  if UninstallSilent then
    Result := not IsProcessRunning('{#AppExe}')
  else
    Result := GameClosed('removing it');
end;
