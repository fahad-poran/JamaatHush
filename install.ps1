# JamaatHush installer - downloads the latest release, adds a Start Menu shortcut,
# starts it with Windows and launches it. No admin rights needed.
# Run the same command again to update.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$dir  = Join-Path $env:LOCALAPPDATA 'Programs\JamaatHush'
$exe  = Join-Path $dir 'JamaatHush.exe'
$base = 'https://github.com/fahad-poran/JamaatHush/releases/latest/download'

# Stop the old copy. If it was silencing the PC right now, undo that first so the
# speakers are never left muted. The new copy re-mutes if the window is still open.
$old = Get-Process JamaatHush -ErrorAction SilentlyContinue
if ($old) {
    $old | Stop-Process -Force
    Start-Sleep -Milliseconds 600
    if (Test-Path $exe) { Start-Process -FilePath $exe -ArgumentList '--restore-volume' -Wait }
}

New-Item -ItemType Directory -Force $dir | Out-Null

Write-Host 'Downloading JamaatHush...'
Invoke-WebRequest "$base/JamaatHush.exe"        -OutFile $exe -UseBasicParsing
Invoke-WebRequest "$base/JamaatHush.exe.config" -OutFile "$exe.config" -UseBasicParsing
Unblock-File $exe

$ws  = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'JamaatHush.lnk'))
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $dir
$lnk.Description = 'JamaatHush - silences this PC at Jamaat time'
$lnk.Save()

Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name JamaatHush -Value "`"$exe`""

Start-Process $exe
Write-Host "JamaatHush installed to $dir and set to start with Windows."
Write-Host 'The first time it opens, choose "Use on this PC only" or "Sync with another PC" and set a Settings PIN.'
