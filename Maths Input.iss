; Inno Setup 7. Keep the Maths Input release directory beside this script.
#define ProductName "Maths Input"
#define AppExe "Maths Input.exe"
#define ReleaseDir "Maths Input"
#define ProductVersion "1.1.0"

[Setup]
AppId={{A22D0109-74DB-4AB4-9CB4-5830D374A27C}
AppName={#ProductName}
AppVersion={#ProductVersion}
VersionInfoVersion={#ProductVersion}.0
DefaultDirName=D:\MathsInput
#ifdef UpdateOnly
VersionInfoDescription={#ProductName} Update
OutputBaseFilename=Maths Input Update
UsePreviousAppDir=yes
DisableDirPage=yes
AppVerName=Maths Input 1.1.0 更新
#else
VersionInfoDescription={#ProductName} Setup
OutputBaseFilename=Maths Input Setup
UsePreviousAppDir=no
DisableDirPage=no
#endif
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern dynamic
SetupIconFile={#ReleaseDir}\MathsInput.ico
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=.
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
#ifdef UpdateOnly
Source: "{#ReleaseDir}\Maths Input.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Maths Input.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\Maths Input.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\MainWindow.xbf"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ReleaseDir}\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion
#else
Source: "{#ReleaseDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#ProductName}\{#ProductName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
#endif

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#ProductName}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
function OpenExclusive(Path: String; Access, Share: LongWord; Attr: THandle;
  Creation, Flags: LongWord; Template: THandle): THandle;
  external 'CreateFileW@kernel32.dll stdcall';
function ReleaseFile(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Exe, Version: String;
  Handle: THandle;
begin
  Result := '';
  Exe := ExpandConstant('{app}\{#AppExe}');
#ifdef UpdateOnly
  if not FileExists(Exe) or not FileExists(ExpandConstant('{app}\unins000.dat')) or
     not FileExists(ExpandConstant('{app}\Maths Input.dll')) or
     not FileExists(ExpandConstant('{app}\Microsoft.UI.Xaml.dll')) or
     not FileExists(ExpandConstant('{app}\coreclr.dll')) then begin
    Result := '没有找到完整的 Maths Input 安装。请使用完整安装程序。';
    Exit;
  end;
  if not GetVersionNumbersString(Exe, Version) then begin
    Result := '无法确认当前版本，请使用完整安装程序。';
    Exit;
  end;
  if Version = '1.1.0.0' then begin
    Result := '已安装 Maths Input 1.1.0，无需重复更新。';
    Exit;
  end;
  if (Version <> '1.0.0.0') or
    (CompareText(GetSHA256OfFile(ExpandConstant('{app}\Maths Input.dll')),
    'FDE0F8D008621382DD5CE87C3D42102231658D845A87CC5F2BE3C4798D289B3F') <> 0) then begin
    Result := '此更新仅适用于 Maths Input 1.0.0 原版。未修改当前安装。';
    Exit;
  end;
#endif
  if FileExists(Exe) then begin
    Handle := OpenExclusive(Exe, $40000000, 0, 0, 3, 0, 0);
    if Handle = THandle(-1) then begin
      Result := '无法更新程序文件。请先保留需要的公式，关闭 Maths Input 后重试，并确认安装目录可写。';
      Exit;
    end;
    ReleaseFile(Handle);
  end;
end;
