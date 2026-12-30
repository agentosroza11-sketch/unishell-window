; UniShell Windows Installer Script (x64 & ARM64)
; Copyright © by agentech — Developed by agentos

#ifndef MyAppArch
  #define MyAppArch "x64"
#endif

#ifndef PublishDir
  #define PublishDir "..\dist\publish\win-x64"
#endif

#define MyAppName "UniShell"
#ifndef MyAppVersion
  #define MyAppVersion "1.3.0"
#endif
#define MyAppPublisher "agentech (developed by agentos)"
#define MyAppExeName "UniShell.App.exe"

[Setup]
AppId={{7E8C1A24-6B39-4E5F-9A1D-2C4B8F0E5D12}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion} ({#MyAppArch})
AppPublisher={#MyAppPublisher}
AppCopyright=Copyright © by agentech — Developed by agentos
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=admin
OutputDir=..\dist
OutputBaseFilename=UniShell-Setup-{#MyAppVersion}-win-{#MyAppArch}
SetupIconFile=..\src\UniShell.App\Assets\UniShell.ico
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
#if MyAppArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "contextmenu"; Description: "Add 'Open in UniShell' to classic File Explorer right-click menu"; GroupDescription: "File Explorer Integration:"
Name: "win11ext"; Description: "Register Windows 11 App Extension (Settings -> App extensions & modern menu)"; GroupDescription: "File Explorer Integration:"
Name: "installfonts"; Description: "Install bundled Khmer & JetBrainsMono Nerd Fonts (Assets\Fonts\*.ttf)"; GroupDescription: "Fonts & Prerequisites:"
Name: "installpwsh"; Description: "Install PowerShell 7 (pwsh) via winget if not installed"; GroupDescription: "Fonts & Prerequisites:"
Name: "installomp"; Description: "Install Oh My Posh via winget if not installed"; GroupDescription: "Fonts & Prerequisites:"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PublishDir}\Assets\Fonts\UniShellMono-Khmer.ttf"; DestDir: "{userfonts}"; FontInstall: "UniShell Mono Khmer (TrueType)"; Flags: onlyifdoesntexist uninsneveruninstall; Tasks: installfonts

[Registry]
; Classic File Explorer Context Menu (all users; works on Windows 10 and Windows 11 "Show more options")
Root: HKLM; Subkey: "Software\Classes\Directory\Background\shell\UniShell"; ValueType: string; ValueName: ""; ValueData: "Open in UniShell"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Directory\Background\shell\UniShell"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\Assets\UniShell.ico"; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Directory\Background\shell\UniShell\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --cwd ""%V"""; Tasks: contextmenu

Root: HKLM; Subkey: "Software\Classes\Directory\shell\UniShell"; ValueType: string; ValueName: ""; ValueData: "Open in UniShell"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Directory\shell\UniShell"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\Assets\UniShell.ico"; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Directory\shell\UniShell\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --cwd ""%1"""; Tasks: contextmenu

Root: HKLM; Subkey: "Software\Classes\Drive\shell\UniShell"; ValueType: string; ValueName: ""; ValueData: "Open in UniShell"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Drive\shell\UniShell"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\Assets\UniShell.ico"; Tasks: contextmenu
Root: HKLM; Subkey: "Software\Classes\Drive\shell\UniShell\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" --cwd ""%1"""; Tasks: contextmenu

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-prerequisites.ps1"" -InstallFonts"; StatusMsg: "Installing bundled UniShell Khmer & Nerd Fonts..."; Flags: runhidden waituntilterminated; Tasks: installfonts
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-prerequisites.ps1"" -InstallPwsh"; StatusMsg: "Checking / Installing PowerShell 7 (pwsh)..."; Flags: runhidden waituntilterminated; Tasks: installpwsh
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-prerequisites.ps1"" -InstallOhMyPosh"; StatusMsg: "Checking / Installing Oh My Posh..."; Flags: runhidden waituntilterminated; Tasks: installomp
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-shell-extension.ps1"" -TrustCertOnly"; StatusMsg: "Trusting UniShell Windows 11 App Extension certificate..."; Flags: runhidden waituntilterminated; Tasks: win11ext
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-shell-extension.ps1"" -RegisterOnly"; StatusMsg: "Registering Windows 11 App Extension..."; Flags: runhidden waituntilterminated runasoriginaluser; Tasks: win11ext
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\register-shell-extension.ps1"" -Unregister"; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterUniShellExt"
