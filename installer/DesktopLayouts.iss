#define AppVersion "1.0.0"
#define AppExe "DesktopLayouts.exe"
#ifndef ProductId
  #define ProductId "6E6A8159-CA68-46FD-A25C-661D37F52419"
#endif
#ifndef PackageName
  #define PackageName "DesktopLayouts-Setup"
#endif
#ifndef StartupEntry
  #define StartupEntry "DesktopLayouts"
#endif
#ifndef ProductMutex
  #define ProductMutex "DesktopLayouts.LayoutStore"
#endif

[Setup]
AppId={{{#ProductId}}
AppName={cm:ProductName}
AppVersion={#AppVersion}
AppPublisher=Desktop Layouts contributors
AppPublisherURL=https://github.com/logrosTK/desktop-layouts
AppSupportURL=https://github.com/logrosTK/desktop-layouts/issues
AppUpdatesURL=https://github.com/logrosTK/desktop-layouts/releases
DefaultDirName={localappdata}\Programs\Desktop Layouts
DefaultGroupName={cm:ProductName}
DisableDirPage=no
DisableProgramGroupPage=auto
AllowNoIcons=yes
PrivilegesRequired=lowest
MinVersion=10.0
AppMutex=Local\{#ProductMutex}
UsePreviousAppDir=yes
ShowLanguageDialog=yes
WizardStyle=modern
SetupIconFile=..\assets\desktop-layouts.ico
UninstallDisplayIcon={app}\{#AppExe}
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Desktop Layouts
VersionInfoDescription=Desktop Layouts Installer
OutputDir=..\dist
OutputBaseFilename={#PackageName}
Compression=lzma2
SolidCompression=yes

[Languages]
Name: en; MessagesFile: "compiler:Default.isl"
Name: zh; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[CustomMessages]
en.ProductName=Desktop Layouts
zh.ProductName=桌面布局助手
en.DesktopShortcut=Create a desktop shortcut
zh.DesktopShortcut=创建桌面快捷方式
en.LaunchApp=Open Desktop Layouts
zh.LaunchApp=打开桌面布局助手

[Tasks]
Name: desktopicon; Description: "{cm:DesktopShortcut}"; Flags: unchecked

[Files]
Source: "..\dist\app\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{cm:ProductName}"; Filename: "{app}\{#AppExe}"; Parameters: "--language={language}"; WorkingDir: "{app}"
Name: "{autodesktop}\{cm:ProductName}"; Filename: "{app}\{#AppExe}"; Parameters: "--language={language}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--language={language}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

[Code]
const
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupValue = '{#StartupEntry}';

function StartupCommandPrefix: String;
begin
  Result := '"' + ExpandConstant('{app}\{#AppExe}') + '" --background';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Command: String;
begin
  if (CurStep = ssPostInstall) and
     RegQueryStringValue(HKCU, StartupKey, StartupValue, Command) then
    RegWriteStringValue(HKCU, StartupKey, StartupValue,
      StartupCommandPrefix + ' --language=' + ActiveLanguage);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
  Prefix: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    Prefix := StartupCommandPrefix;
    if RegQueryStringValue(HKCU, StartupKey, StartupValue, Command) and
       (CompareText(Copy(Command, 1, Length(Prefix)), Prefix) = 0) then
      RegDeleteValue(HKCU, StartupKey, StartupValue);
  end;
end;
