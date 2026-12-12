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
; PrepareToInstall requests targeted graceful shutdown only for the installed app.
; Unrelated or inaccessible locks still fail before copying.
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
english.CloseBeforeUpdate=Michel's Life could not be closed safely or its executable is locked by another process. Save your work, close the app from the system tray (Exit, not X), then retry. No process was forcibly closed.
english.ClosingForUpdate=Saving and closing Michel's Life for the update...
spanish.CloseBeforeUpdate=No se pudo cerrar Michel's Life de forma segura o su ejecutable está bloqueado por otro proceso. Guarda tus cambios, selecciona Salir desde la bandeja (no la X) y vuelve a intentarlo. No se ha forzado el cierre de ningún proceso.
spanish.ClosingForUpdate=Guardando y cerrando Michel's Life para actualizar...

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
  QueryAndSynchronize = $101000;
  EventModifyState = 2;
  WaitObject0 = 0;
  SharingViolation = 32;
  LockViolation = 33;
  AccessDenied = 5;
  ReleaseProbeAttempts = 80;
  ReleaseProbeIntervalMs = 100;

type
  TMlvFileTime = record
    Low, High: LongWord;
  end;
  TMlvUniqueProcess = record
    Pid: LongWord;
    Started: TMlvFileTime;
  end;

function TargetAttributes(FileName: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';
function OpenTarget(FileName: String; DesiredAccess, ShareMode: LongWord;
  SecurityAttributes: Integer; CreationDisposition, FlagsAndAttributes: LongWord;
  TemplateFile: Integer): Integer;
  external 'CreateFileW@kernel32.dll stdcall';
function CloseTarget(Handle: Integer): Integer;
  external 'CloseHandle@kernel32.dll stdcall';

function OpenAppProcess(Access: LongWord; Inherit: Integer; Pid: LongWord): Integer;
  external 'OpenProcess@kernel32.dll stdcall';
function AppImagePath(Handle: Integer; Flags: LongWord; Buffer: String; var Size: LongWord): Integer;
  external 'QueryFullProcessImageNameW@kernel32.dll stdcall';
function AppProcessTimes(Handle: Integer; var Created, Exited, Kernel, User: TMlvFileTime): Integer;
  external 'GetProcessTimes@kernel32.dll stdcall';
function WaitApp(Handle: Integer; Milliseconds: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function OpenAppEvent(Access: LongWord; Inherit: Integer; Name: String): Integer;
  external 'OpenEventW@kernel32.dll stdcall';
function SignalAppEvent(Handle: Integer): Integer;
  external 'SetEvent@kernel32.dll stdcall';
function StartRm(var Session: LongWord; Flags: LongWord; Key: String): LongWord;
  external 'RmStartSession@rstrtmgr.dll stdcall';
function RegisterRmProcess(Session, FileCount: LongWord; Files: Integer; AppCount: LongWord;
  var App: TMlvUniqueProcess; ServiceCount: LongWord; Services: Integer): LongWord;
  external 'RmRegisterResources@rstrtmgr.dll stdcall';
function ShutdownRm(Session, Flags: LongWord; Callback: Integer): LongWord;
  external 'RmShutdown@rstrtmgr.dll stdcall';
function EndRm(Session: LongWord): LongWord;
  external 'RmEndSession@rstrtmgr.dll stdcall';

function TryCloseInstalledApp(Target: String): Boolean;
var
  Locator, Services, Processes, Entry: Variant;
  I, Handle, MatchHandle, EventHandle: Integer;
  Pid, Size, Session, Code, VersionMS, VersionLS: LongWord;
  Image, Key: String;
  App: TMlvUniqueProcess;
  Exited, Kernel, User: TMlvFileTime;
begin
  Result := False;
  MatchHandle := 0;
  try
    try
    { Enumerate only by product image name, then independently check the
      kernel-reported full path using a retained process handle. Never
      send shutdown to a name-only match, a portable copy, or a file locker. }
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Services := Locator.ConnectServer('.', 'root\cimv2');
    Processes := Services.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = ''MichelsLife.exe''');
    for I := 0 to Processes.Count - 1 do
    begin
      Entry := Processes.ItemIndex(I);
      Pid := Entry.ProcessId;
      Handle := OpenAppProcess(QueryAndSynchronize, 0, Pid);
      if Handle <> 0 then
      begin
        try
          Size := 32768;
          Image := StringOfChar(#0, Size);
          if AppImagePath(Handle, 0, Image, Size) <> 0 then
          begin
            SetLength(Image, Size);
            if CompareText(Image, Target) = 0 then
            begin
              if MatchHandle <> 0 then Exit;
              if AppProcessTimes(Handle, App.Started, Exited, Kernel, User) = 0 then Exit;
              App.Pid := Pid;
              MatchHandle := Handle;
              Handle := 0;
            end;
          end;
        finally
          if Handle <> 0 then CloseTarget(Handle);
        end;
      end;
    end;
    if MatchHandle = 0 then Exit;
    if WaitApp(MatchHandle, 0) = WaitObject0 then
    begin
      Result := True;
      Exit;
    end;
    if not GetVersionNumbers(Target, VersionMS, VersionLS) then Exit;
    if VersionMS <> $00030000 then Exit;
    WizardForm.StatusLabel.Caption := CustomMessage('ClosingForUpdate');
    WizardForm.Update;
    { New versions use the application's own verified durable exit route.
      A missing/refused endpoint must never fall back to legacy shutdown. }
    if VersionLS >= $00F20000 then
    begin
      EventHandle := OpenAppEvent(EventModifyState, 0,
        'Local\MichelsLab.MichelsLife.UpdateClose.' + IntToStr(App.Pid));
      if EventHandle = 0 then
      begin
        Log('MLV_PREPARE_CLOSE_ENDPOINT_UNAVAILABLE');
        Exit;
      end;
      try
        if SignalAppEvent(EventHandle) = 0 then Exit;
        Log('MLV_PREPARE_CLOSE_REQUESTED_VERIFIED');
      finally
        CloseTarget(EventHandle);
      end;
    end
    else
    begin
      { Legacy versions do not have the cooperative endpoint. Restore the
        old Windows Restart Manager behavior only for this exact PID and
        creation time, not all users of the file. Flags=0: never force. }
      Key := StringOfChar(#0, 33);
      Code := StartRm(Session, 0, Key);
      if Code <> 0 then Exit;
      try
        Code := RegisterRmProcess(Session, 0, 0, 1, App, 0, 0);
        if Code <> 0 then Exit;
        Log('MLV_PREPARE_CLOSE_REQUESTED_LEGACY');
        Code := ShutdownRm(Session, 0, 0);
        if Code <> 0 then
        begin
          Log('MLV_PREPARE_CLOSE_REFUSED code=' + IntToStr(Code));
          Exit;
        end;
      finally
        EndRm(Session);
      end;
    end;
    Result := WaitApp(MatchHandle, 25000) = WaitObject0;
    if Result then Log('MLV_PREPARE_CLOSE_COMPLETED')
    else Log('MLV_PREPARE_CLOSE_TIMEOUT');
  except
    Log('MLV_PREPARE_CLOSE_DISCOVERY_FAILED');
    Result := False;
    end;
  finally
    if MatchHandle <> 0 then CloseTarget(MatchHandle);
  end;
end;

{ Process termination and image/file-handle release are separate Windows
  boundaries. Only AFTER exact-process shutdown has been observed, tolerate
  transient sharing/lock/access-denied errors for at most eight seconds.
  Never re-signal or kill another locker; require a real exclusive handle. }
function OpenReleasedTarget(Target: String; var Code: Integer): Integer;
var
  Attempt: Integer;
begin
  Result := OpenTarget(Target, GenericWrite, 0, 0, OpenExisting, FileAttributeNormal, 0);
  if Result <> InvalidHandleValue then Exit;
  Code := DLLGetLastError;
  if (Code <> SharingViolation) and (Code <> LockViolation) and (Code <> AccessDenied) then Exit;
  Log('MLV_PREPARE_CLOSE_RELEASE_WAIT');
  Log('MLV_RELEASE_FIRST_ERROR code=' + IntToStr(Code));
  for Attempt := 1 to ReleaseProbeAttempts do
  begin
    Sleep(ReleaseProbeIntervalMs);
    Result := OpenTarget(Target, GenericWrite, 0, 0, OpenExisting, FileAttributeNormal, 0);
    if Result <> InvalidHandleValue then Exit;
    Code := DLLGetLastError;
    if (Code <> SharingViolation) and (Code <> LockViolation) and (Code <> AccessDenied) then Exit;
  end;
  Log('MLV_RELEASE_TIMEOUT code=' + IntToStr(Code));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Target: String;
  Attr: LongWord;
  Handle, Code: Integer;
begin
  Result := '';
  NeedsRestart := False;
  Log('MLV_PREPARE_BEGIN');
  Target := ExpandConstant('{app}\MichelsLife.exe');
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
    if ((Code = SharingViolation) or (Code = LockViolation)) and TryCloseInstalledApp(Target) then
    begin
      Handle := OpenReleasedTarget(Target, Code);
    end;
    if Handle = InvalidHandleValue then
    begin
      Log('MLV_PREPARE_BLOCKED_LOCK code=' + IntToStr(Code));
      Result := CustomMessage('CloseBeforeUpdate');
      Exit;
    end;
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
