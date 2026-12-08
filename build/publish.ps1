<#
.SYNOPSIS
  Builds the win-x64 release of FileTrace: one self-contained FileTrace-<version>-win-x64.exe (the app, its own
  setup and the background service), a portable ZIP and SHA256SUMS.txt.
.DESCRIPTION
  FileTrace is published as a single file because Smart App Control judges every file on its own: with many unsigned
  DLLs and helper programs, one blocked file broke the whole app. The bundle is not compressed (compressed bundles
  look like packed executables to malware heuristics) and native libraries are extracted at run time.
  When CODE_SIGN_PFX_BASE64 and CODE_SIGN_PASSWORD are set, the exe is signed with that certificate.
.EXAMPLE
  ./build/publish.ps1                 # version from Directory.Build.props
  ./build/publish.ps1 -Version 1.1.0  # override version
#>
param(
    [string]$Version,
    [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Version) {
    $Version = ([xml](Get-Content "$root/Directory.Build.props")).Project.PropertyGroup.Version | Select-Object -First 1
}
$Version = $Version.TrimStart('v')
$dist = Join-Path $root "dist"
$out = Join-Path $root "artifacts/publish"
Remove-Item $dist, $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $dist, $out | Out-Null

Write-Host "==> Publishing FileTrace.exe (single file)" -ForegroundColor Cyan
dotnet publish src/FileTrace.App/FileTrace.App.csproj -c $Configuration -r win-x64 --self-contained true `
    "-p:Version=$Version" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=false -p:PublishReadyToRun=false -p:DebugType=none `
    -p:GenerateDocumentationFile=false -o $out
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

$exe = Join-Path $out "FileTrace.exe"
if (-not (Test-Path $exe)) { throw "FileTrace.exe missing from publish output" }
$loose = Get-ChildItem $out -File | Where-Object { $_.Name -ne "FileTrace.exe" }
if ($loose) { throw "single-file publish left loose files: $($loose.Name -join ', ')" }

if ($env:CODE_SIGN_PFX_BASE64) {
    Write-Host "==> Signing" -ForegroundColor Cyan
    $pfx = Join-Path ([IO.Path]::GetTempPath()) "filetrace-sign.pfx"
    [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:CODE_SIGN_PFX_BASE64))
    try {
        $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
        if (-not $signtool) { throw "signtool.exe not found" }
        & $signtool.FullName sign /fd SHA256 /f $pfx /p $env:CODE_SIGN_PASSWORD /tr http://timestamp.digicert.com /td SHA256 /d FileTrace $exe
        if ($LASTEXITCODE -ne 0) { throw "signing failed" }
    }
    finally { Remove-Item $pfx -Force -ErrorAction SilentlyContinue }
}

Copy-Item $exe (Join-Path $dist "FileTrace-$Version-win-x64.exe")

Write-Host "==> Portable ZIP" -ForegroundColor Cyan
$portableDir = Join-Path $out "portable/FileTrace"
New-Item -ItemType Directory -Force $portableDir | Out-Null
Copy-Item $exe $portableDir
Copy-Item LICENSE "$portableDir/LICENSE.txt"
Copy-Item build/BENIOKU.txt "$portableDir/BENIOKU.txt"
Set-Content "$portableDir/portable.txt" -Encoding UTF8 -Value @(
    "Bu dosya FileTrace'i taşınabilir modda çalıştırır.",
    "Veriler bu klasördeki 'Data' alt klasöründe saklanır.",
    "Silerseniz FileTrace.exe kendini bu bilgisayara kurmayı önerir."
)
$zip = Join-Path $dist "FileTrace-$Version-win-x64-portable.zip"
Compress-Archive -Path $portableDir -DestinationPath $zip -CompressionLevel Optimal
Remove-Item (Join-Path $out "portable") -Recurse -Force

Write-Host "==> SHA-256" -ForegroundColor Cyan
Get-ChildItem $dist -File | ForEach-Object {
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
} | Set-Content (Join-Path $dist "SHA256SUMS.txt") -Encoding ASCII

Get-ChildItem $dist | Format-Table Name, Length
