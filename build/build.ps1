<#
.SYNOPSIS
  Builds the solution and runs the unit tests. Pass -Integration to also run the real-disk
  integration tests (requires an elevated PowerShell; creates and removes temporary VHDX files).
#>
param([switch]$Integration, [string]$Configuration = "Release")
$ErrorActionPreference = "Stop"
Set-Location (Split-Path -Parent $PSScriptRoot)

dotnet build FileTrace.slnx -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "build failed" }

dotnet test --project tests/FileTrace.Tests -c $Configuration --no-build
if ($LASTEXITCODE -ne 0) { throw "unit tests failed" }

if ($Integration) {
    $env:FILETRACE_IT = "1"
    dotnet test --project tests/FileTrace.IntegrationTests -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw "integration tests failed" }
}
