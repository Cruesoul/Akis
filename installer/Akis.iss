[Setup]
AppId=Akis.DownloadManager
AppName=Akış
AppVersion=2.7.0
DefaultDirName={localappdata}\Programs\Akis
DefaultGroupName=Akış
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
AppMutex=Local\Akis.Queue.9C3AE09B
OutputDir=..
OutputBaseFilename=Akis-Setup
SetupIconFile=..\opera\icons\app.ico
UninstallDisplayIcon={app}\Akis.exe
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
[Files]
Source: "build\Akis.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\FFmpeg-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\opera\*"; DestDir: "{app}\extension"; Flags: ignoreversion recursesubdirs
Source: "GPL-3.0.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\youtube-tools\*"; DestDir: "{app}\youtube-tools"; Flags: ignoreversion
[Icons]
Name: "{group}\Akış"; Filename: "{app}\Akis.exe"
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Akis"; ValueData: """{app}\Akis.exe"" --background"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Google\Chrome\NativeMessagingHosts\com.akis.downloads"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Chromium\NativeMessagingHosts\com.akis.downloads"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Opera Software\NativeMessagingHosts\com.akis.downloads"; Flags: uninsdeletekey
[Run]
Filename: "{app}\Akis.exe"; Parameters: "--register"; Flags: runhidden waituntilterminated
Filename: "{app}\Akis.exe"; Description: "Akış’ı aç"; Flags: postinstall nowait skipifsilent
[UninstallDelete]
Type: files; Name: "{localappdata}\AkisIndirme\com.akis.downloads.json"


