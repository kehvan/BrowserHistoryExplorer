#ifndef PublishDir
  #error PublishDir must point to a self-contained win-x64 publish directory.
#endif
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef InstallerOutputDir
  #define InstallerOutputDir SourcePath + "..\artifacts\installer"
#endif

[Setup]
AppId={{BAA5FD19-610F-4832-8432-32FBB15D7171}
AppName=Browser History Explorer
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=Browser History Explorer
DefaultDirName={localappdata}\Programs\BrowserHistoryExplorer
DefaultGroupName=Browser History Explorer
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#InstallerOutputDir}
OutputBaseFilename=BrowserHistoryExplorer-Setup-{#AppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\BrowserHistoryExplorer.exe
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Browser History Explorer"; Filename: "{app}\BrowserHistoryExplorer.exe"
Name: "{autodesktop}\Browser History Explorer"; Filename: "{app}\BrowserHistoryExplorer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\BrowserHistoryExplorer.exe"; Description: "Launch Browser History Explorer"; Flags: nowait postinstall skipifsilent
