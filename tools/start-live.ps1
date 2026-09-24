$ErrorActionPreference = 'Stop'
$hubRoot = Split-Path -Parent $PSScriptRoot
$hubExe = Join-Path $hubRoot 'builds/latest/windows/RobotHub.exe'
if (-not (Test-Path -LiteralPath $hubExe)) { throw 'No tested build available. Build, test and promote Robot Hub first.' }
Write-Host 'Open Settings / AI provider in Robot Hub to save a key and choose a model.'
# Compatibility entry point only. No environment credentials are read or imported.
Start-Process -FilePath $hubExe -WorkingDirectory (Split-Path -Parent $hubExe) | Out-Null
