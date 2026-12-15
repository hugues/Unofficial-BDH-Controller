#ifndef PluginVersion
  #error PluginVersion must be supplied by build-and-package.ps1
#endif
#ifndef OutputDir
  #error OutputDir must be supplied by build-and-package.ps1
#endif

[Setup]
AppId={{E811B47A-44B2-4E9D-9612-2E2357FA4C8E}
AppName=BDH Active Shifter – Enhanced Controls
AppVersion={#PluginVersion}
DefaultDirName={autopf32}\SimHub
DisableProgramGroupPage=yes
UsePreviousAppDir=no
Uninstallable=no
PrivilegesRequired=admin
OutputDir={#OutputDir}
OutputBaseFilename=BDH-ActiveShifter-EnhancedControls-{#PluginVersion}-Setup
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Files]
Source: "bin\Release\net481\User.BDHEnhancedControls.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Release\net481\User.BDHEnhancedControls.pdb"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Release\net481\fr\User.BDHEnhancedControls.resources.dll"; DestDir: "{app}\fr"; Flags: ignoreversion
Source: "Languages\User.BDHEnhancedControls.resx"; DestDir: "{app}\Languages"; Flags: ignoreversion
Source: "Languages\User.BDHEnhancedControls.fr.resx"; DestDir: "{app}\Languages"; Flags: ignoreversion

[Run]
Filename: "{app}\SimHubWPF.exe"; Flags: nowait runasoriginaluser

[Code]
function SimHubRunning(ExecutablePath: String): Boolean;
var
  Locator, Services, Processes: Variant;
begin
  StringChangeEx(ExecutablePath, '\', '\\', True);
  StringChangeEx(ExecutablePath, '''', '\''', True);
  Locator := CreateOleObject('WbemScripting.SWbemLocator');
  Services := Locator.ConnectServer('.', 'root\CIMV2');
  Processes := Services.ExecQuery(
    'SELECT ProcessId FROM Win32_Process WHERE ExecutablePath = ''' +
    ExecutablePath + '''');
  Result := Processes.Count > 0;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Exe: String;
  ResultCode, Attempts: Integer;
begin
  Result := '';
  Exe := AddBackslash(WizardDirValue) + 'SimHubWPF.exe';
  if not FileExists(Exe) then
  begin
    Result := 'SimHubWPF.exe was not found. Select the SimHub installation folder.';
    Exit;
  end;

  try
    if SimHubRunning(Exe) then
    begin
      if not ExecAsOriginalUser(Exe, '-exit', '', SW_HIDE, ewNoWait, ResultCode) then
      begin
        Result := 'Could not request SimHub to close. Close it and retry.';
        Exit;
      end;
      Attempts := 0;
      while SimHubRunning(Exe) and (Attempts < 120) do
      begin
        Sleep(250);
        Attempts := Attempts + 1;
      end;
      if SimHubRunning(Exe) then
        Result := 'SimHub did not close. Close it and retry.';
    end;
  except
    Result := 'Could not verify whether SimHub is running: ' + GetExceptionMessage;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  LegacyDll: String;
begin
  if CurStep = ssPostInstall then
  begin
    LegacyDll := ExpandConstant('{app}\User.BDHExternalControls.dll');
    if FileExists(LegacyDll) and not DeleteFile(LegacyDll) then
      RaiseException('Could not remove the old BDH External Controls plugin DLL: ' + LegacyDll);
    LegacyDll := ExpandConstant('{app}\fr\User.BDHExternalControls.resources.dll');
    if FileExists(LegacyDll) and not DeleteFile(LegacyDll) then
      RaiseException('Could not remove the old BDH External Controls resource DLL: ' + LegacyDll);
  end;
end;
