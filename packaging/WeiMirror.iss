#ifndef SourceRoot
  #error SourceRoot must identify the compiled application directory
#endif
#ifndef PackageArch
  #define PackageArch "x64"
#endif
#ifndef OutputRoot
  #define OutputRoot "..\..\outputs"
#endif
#define Version "2.0.0"
[Setup]
AppId={{84AF564B-F272-46B9-9F6A-D71BCD74705E}
AppName=WeiMirror
AppVersion={#Version}
AppVerName=WeiMirror {#Version}
VersionInfoVersion={#Version}
VersionInfoProductVersion={#Version}
AppPublisher=WeiMirror Project
AppPublisherURL=https://github.com/TripleNova/WeiMirror
AppSupportURL=https://github.com/TripleNova/WeiMirror/issues
DefaultDirName={localappdata}\Programs\WeiMirror
DefaultGroupName=WeiMirror
PrivilegesRequired=lowest
OutputDir={#OutputRoot}
OutputBaseFilename=WeiMirror_setup_{#PackageArch}
SetupIconFile=..\WeiMirror.ico
UninstallDisplayIcon={app}\WeiMirror.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
#if PackageArch == "arm"
MinVersion=10.0.22000
SetupArchitecture=x86
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#elif PackageArch == "x64"
MinVersion=10.0
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
MinVersion=10.0
SetupArchitecture=x86
ArchitecturesAllowed=x86compatible
#endif
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "User-Agreement.en.txt"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"; LicenseFile: "User-Agreement.zh-CN.txt"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
[Files]
Source: "{#SourceRoot}\*"; DestDir: "{app}"; Excludes: "portable.flag"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\WeiMirror"; Filename: "{app}\WeiMirror.exe"
Name: "{autodesktop}\WeiMirror"; Filename: "{app}\WeiMirror.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\WeiMirror"; ValueType: string; ValueName: "InstallLanguage"; ValueData: "{language}"; Flags: uninsdeletevalue
[Run]
Filename: "{app}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "{cm:InstallWebView2}"; Check: WebView2Missing; Flags: waituntilterminated runhidden
Filename: "{app}\WeiMirror.exe"; Description: "{cm:LaunchProgram,WeiMirror}"; Flags: nowait postinstall skipifsilent
[CustomMessages]
english.InstallWebView2=Preparing Microsoft Edge WebView2 Runtime...
chinesesimplified.InstallWebView2=正在准备 Microsoft Edge WebView2 运行时…
english.RuntimeRequired=This package requires .NET Framework 4.8 (ARM64: 4.8.1). Install it from Microsoft, then run setup again.
chinesesimplified.RuntimeRequired=本软件需要 .NET Framework 4.8（ARM64 需要 4.8.1）。请从微软安装后再运行此安装包。
[Code]
function WebView2Missing: Boolean;
var Version: String;
begin
  Result := True;
  if RegQueryStringValue(HKCU, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) then
    if (Version <> '') and (Version <> '0.0.0.0') then Result := False;
  if Result and RegQueryStringValue(HKLM32, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version) then
    if (Version <> '') and (Version <> '0.0.0.0') then Result := False;
end;
function InitializeSetup: Boolean;
var Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release);
#if PackageArch == "arm"
  Result := Result and (Release >= 533320);
#else
  Result := Result and (Release >= 528040);
#endif
  if not Result then SuppressibleMsgBox(CustomMessage('RuntimeRequired'), mbInformation, MB_OK, IDOK);
end;
