# Removes JamaatHush. Your settings (and event log) stay in %LOCALAPPDATA%\JamaatHush
# unless you pass -RemoveSettings, so a reinstall keeps them.
param([switch]$RemoveSettings)
$appDir  = Join-Path $env:LOCALAPPDATA 'Programs\JamaatHush'
$dataDir = Join-Path $env:LOCALAPPDATA 'JamaatHush'
$exe     = Join-Path $appDir 'JamaatHush.exe'

# Stop the widget. If it is silencing the PC right now, put the sound back first.
if (Get-Process JamaatHush -ErrorAction SilentlyContinue) {
    Get-Process JamaatHush -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 600
    if (Test-Path $exe) { Start-Process -FilePath $exe -ArgumentList '--restore-volume' -Wait }
}

Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name JamaatHush -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'JamaatHush.lnk') -ErrorAction SilentlyContinue
Remove-Item $appDir -Recurse -Force -ErrorAction SilentlyContinue
if ($RemoveSettings) {
    Remove-Item $dataDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host 'JamaatHush removed, including its settings.'
} else {
    Write-Host "JamaatHush removed. Settings and logs were kept in $dataDir (delete that folder to remove them too)."
}
