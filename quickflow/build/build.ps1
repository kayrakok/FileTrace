# Builds QuickFlow release packages on Windows. Requires the .NET 10 SDK; the installer needs NSIS (makensis in PATH
# or in "C:\Program Files (x86)\NSIS"). Usage: pwsh build/build.ps1 [-SkipTests] [-NoInstaller] [-Version 1.2.3]
param([switch]$SkipTests, [switch]$NoInstaller, [string]$Version)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$root = (Get-Location).Path
if (-not $Version) { $Version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version }
$Version = $Version.TrimStart('v')
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid version '$Version'" }
$dist = Join-Path $root 'dist'
$name = "QuickFlow-$Version-win-x64"
$app = Join-Path $dist $name
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory $dist | Out-Null

if (-not $SkipTests) {
  dotnet test --project tests/QuickFlow.Tests -c Release; if ($LASTEXITCODE) { throw 'Tests failed' }
  dotnet test --project tests/QuickFlow.WindowsTests -c Release; if ($LASTEXITCODE) { throw 'Windows tests failed' }
}

dotnet publish src/QuickFlow.App/QuickFlow.App.csproj -c Release -r win-x64 --self-contained true `
  -p:Version=$Version -p:AssemblyVersion="$Version.0" -p:FileVersion="$Version.0" `
  -p:PublishReadyToRun=true -p:DebugType=none -o $app
if ($LASTEXITCODE) { throw 'Publish failed' }

Copy-Item LICENSE (Join-Path $app 'LICENSE.txt')
Copy-Item src/QuickFlow.App/Assets/QuickFlow.ico $app
New-Item -ItemType Directory (Join-Path $app 'docs') -Force | Out-Null
Copy-Item docs/KULLANIM.md, docs/USER_GUIDE.md (Join-Path $app 'docs')
Copy-Item README.md, README.en.md, CHANGELOG.md $app

# Portable ZIP
$port = Join-Path $dist 'portable\QuickFlow'
New-Item -ItemType Directory $port -Force | Out-Null
Copy-Item "$app\*" $port -Recurse
@"
Bu dosya varsa QuickFlow taşınabilir modda çalışır: tüm veriler bu klasördeki "Data" klasöründe tutulur.
When this file exists QuickFlow runs in portable mode: all data is kept in the "Data" folder next to it.
"@ | Set-Content (Join-Path $port 'portable.txt') -Encoding utf8
Compress-Archive -Path $port -DestinationPath (Join-Path $dist "$name-portable.zip") -CompressionLevel Optimal
Remove-Item (Join-Path $dist 'portable') -Recurse -Force

if (-not $NoInstaller) {
  $makensis = (Get-Command makensis -ErrorAction SilentlyContinue).Source
  if (-not $makensis) { $makensis = 'C:\Program Files (x86)\NSIS\makensis.exe' }
  if (-not (Test-Path $makensis)) { throw 'makensis not found; install NSIS or pass -NoInstaller' }
  & $makensis -V2 "-DVERSION=$Version" "-DSOURCE_DIR=$app" "-DOUT_FILE=$(Join-Path $dist "QuickFlow-$Version-Setup-x64.exe")" installer/QuickFlow.nsi
  if ($LASTEXITCODE) { throw 'makensis failed' }
}

Get-ChildItem $dist -File | Where-Object { $_.Extension -in '.zip', '.exe' } | ForEach-Object {
  "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.Name)"
} | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
Get-Content (Join-Path $dist 'SHA256SUMS.txt')
"Done: $dist"
