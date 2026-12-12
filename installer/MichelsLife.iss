#ifndef MyAppVersion
  #define MyAppVersion "3.0.218"
#endif
#ifndef PublishDir
  #define PublishDir "..\\artifacts\\publish"
#endif

[Setup]
AppId={{7F89006A-96B6-4B55-9151-46CB7D5953E1}
AppName=Michel's Life
AppVersion={#MyAppVersion}
VersionInfoVersion={#MyAppVersion}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoProductName=Michel's Life
VersionInfoCompany=Michel's Lab
AppPublisher=Michel's Lab
DefaultDirName={autopf}\MichelsLife
DefaultGroupName=Michel's Life
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=MichelsLife-Setup-v{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
; Only one app executable is replaced. Avoid Restart Manager's global scan.
; PrepareToInstall below rejects an inaccessible/locked target before copying.
CloseApplications=no
RestartApplications=no
SetupLogging=yes
WizardStyle=modern
DisableWelcomePage=no
LicenseFile=..\LICENSE.txt
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\MichelsLife.exe
SetupIconFile=..\src\MichelsLife\Assets\michels_life_icon.ico
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
english.DesktopShortcut=Create a desktop shortcut
spanish.DesktopShortcut=Crear un acceso directo en el escritorio
english.AdditionalIcons=Additional icons:
spanish.AdditionalIcons=Iconos adicionales:
english.LaunchApp=Launch Michel's Life
spanish.LaunchApp=Abrir Michel's Life
english.PinTaskbarHelp=Show how to pin Michel's Life to the taskbar
spanish.PinTaskbarHelp=Ver cómo anclar Michel's Life a la barra de tareas
english.CloseBeforeUpdate=Michel's Life cannot be updated while its installed executable is in use or inaccessible. Save your work, choose Exit from the system tray (not the X), then retry. No process was forcibly closed.
spanish.CloseBeforeUpdate=No se puede actualizar Michel's Life mientras su ejecutable instalado esté en uso o no sea accesible. Guarda tus cambios, selecciona Salir desde la bandeja del sistema (no la X) y vuelve a intentarlo. No se ha forzado el cierre de ningún proceso.

[Files]
Source: "TaskbarPinning.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\MichelsLife.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Michel's Life"; Filename: "{app}\MichelsLife.exe"
Name: "{autodesktop}\Michel's Life"; Filename: "{app}\MichelsLife.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopShortcut}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Registry]
Root: HKCU; Subkey: "Software\Michel's Life"; ValueType: string; ValueName: "Language"; ValueData: "{language}"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\MichelsLife.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
Filename: "{sys}\notepad.exe"; Parameters: """{app}\TaskbarPinning.txt"""; Description: "{cm:PinTaskbarHelp}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
const
  InvalidHandleValue = -1;
  InvalidFileAttributes = $FFFFFFFF;
  GenericWrite = $40000000;
  OpenExisting = 3;
  FileAttributeNormal = $80;

function TargetAttributes(FileName: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';
function OpenTarget(FileName: String; DesiredAccess, ShareMode: LongWord;
  SecurityAttributes: Integer; CreationDisposition, FlagsAndAttributes: LongWord;
  TemplateFile: Integer): Integer;
  external 'CreateFileW@kernel32.dll stdcall';
function CloseTarget(Handle: Integer): Integer;
  external 'CloseHandle@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Target: String;
  Attr: LongWord;
  Handle, Code: Integer;
begin
  Result := '';
  NeedsRestart := False;
  Log('MLV_PREPARE_BEGIN');
  Target := ExpandConstant('{app}\\MichelsLife.exe');
  Attr := TargetAttributes(Target);
  if Attr = InvalidFileAttributes then
  begin
    Code := DLLGetLastError;
    { Only an actually absent file/path is a clean install. Access denied
      or any other I/O error must not be treated as permission to overwrite. }
    if (Code = 2) or (Code = 3) then
    begin
      Log('MLV_PREPARE_CLEAR_ABSENT');
      Exit;
    end;
    Log('MLV_PREPARE_BLOCKED_ATTRIBUTES code=' + IntToStr(Code));
    Result := CustomMessage('CloseBeforeUpdate');
    Exit;
  end;
  { An existing executable must be exclusively writable. OPEN_EXISTING
    never truncates it; no bytes are written and no process is terminated. }
  Handle := OpenTarget(Target, GenericWrite, 0, 0, OpenExisting, FileAttributeNormal, 0);
  if Handle = InvalidHandleValue then
  begin
    Code := DLLGetLastError;
    Log('MLV_PREPARE_BLOCKED_LOCK code=' + IntToStr(Code));
    Result := CustomMessage('CloseBeforeUpdate');
    Exit;
  end;
  if CloseTarget(Handle) = 0 then
  begin
    Log('MLV_PREPARE_BLOCKED_CLOSE');
    Result := CustomMessage('CloseBeforeUpdate');
    Exit;
  end;
  { Inno's normal file replacement remains fail-closed if a race locks the
    target after this probe. No restartreplace flag or forced-close path. }
  Log('MLV_PREPARE_CLEAR_EXISTING');
end;
