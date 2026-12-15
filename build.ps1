# Builds JamaatHush.exe with the C# compiler that ships with Windows (no installs needed).
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Set-Location $PSScriptRoot

$core = Get-ChildItem -Path "src\Core\*.cs" | ForEach-Object { $_.FullName }
$widget = Get-ChildItem -Path "src\Widget\*.cs" | ForEach-Object { $_.FullName }
$outDir = Join-Path $PSScriptRoot "dist"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:"$outDir\JamaatHush.exe" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $core $widget
if ($LASTEXITCODE -eq 0) {
    Copy-Item -Force "JamaatHush.exe.config" "$outDir\JamaatHush.exe.config"
    Write-Host "Built $outDir\JamaatHush.exe"
}
