<#
.SYNOPSIS
  Builds the self-contained win-x64 release of FileTrace: app folder, portable ZIP and installer EXE.
.EXAMPLE
  ./build/publish.ps1                 # version from Directory.Build.props
  ./build/publish.ps1 -Version 1.0.1  # override version
  ./build/publish.ps1 -SkipInstaller  # no Inno Setup needed
#>
param(
    [string]$Version,
    [string]$Configuration = "Release",
    [switch]$SkipInstaller
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Version) {
    $Version = ([xml](Get-Content "$root/Directory.Build.props")).Project.PropertyGroup.Version | Select-Object -First 1
}
$Version = $Version.TrimStart('v')
$dist = Join-Path $root "dist"
$app = Join-Path $dist "FileTrace-$Version-win-x64"
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $app | Out-Null

$common = @("-c", $Configuration, "-r", "win-x64", "--self-contained", "true",
    "-p:Version=$Version", "-p:PublishReadyToRun=true", "-p:DebugType=none", "-p:GenerateDocumentationFile=false", "-o", $app)

Write-Host "==> Publishing service" -ForegroundColor Cyan
dotnet publish src/FileTrace.Service/FileTrace.Service.csproj @common
if ($LASTEXITCODE -ne 0) { throw "service publish failed" }

Write-Host "==> Publishing app" -ForegroundColor Cyan
dotnet publish src/FileTrace.App/FileTrace.App.csproj @common
if ($LASTEXITCODE -ne 0) { throw "app publish failed" }

Copy-Item LICENSE "$app/LICENSE.txt"
Copy-Item build/installer/BENIOKU.txt "$app/BENIOKU.txt"

foreach ($exe in "FileTrace.exe", "FileTrace.Service.exe") {
    if (-not (Test-Path "$app/$exe")) { throw "$exe missing from publish output" }
}

Write-Host "==> Portable ZIP" -ForegroundColor Cyan
$portableDir = Join-Path $dist "portable/FileTrace"
New-Item -ItemType Directory -Force $portableDir | Out-Null
Copy-Item "$app/*" $portableDir -Recurse
Set-Content "$portableDir/portable.txt" -Encoding UTF8 -Value @(
    "Bu dosya FileTrace'i taşınabilir modda çalıştırır.",
    "Veriler bu klasördeki 'Data' alt klasöründe saklanır.",
    "Silerseniz FileTrace kullanıcı profilindeki veri klasörünü kullanır."
)
$zip = Join-Path $dist "FileTrace-$Version-win-x64-portable.zip"
Compress-Archive -Path $portableDir -DestinationPath $zip -CompressionLevel Optimal
Remove-Item (Join-Path $dist "portable") -Recurse -Force

if (-not $SkipInstaller) {
    Write-Host "==> Installer" -ForegroundColor Cyan
    $iscc = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { $iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source }
    if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) not found. Install it or use -SkipInstaller." }
    & $iscc "/DAppVersion=$Version" "/DSourceDir=$app" "/DOutputDir=$dist" build/installer/FileTrace.iss
    if ($LASTEXITCODE -ne 0) { throw "installer build failed" }
}

Write-Host "==> SHA-256" -ForegroundColor Cyan
Get-ChildItem $dist -File | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
} | Set-Content (Join-Path $dist "SHA256SUMS.txt") -Encoding ASCII

Get-ChildItem $dist | Format-Table Name, Length
