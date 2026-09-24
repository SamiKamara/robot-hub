$ErrorActionPreference = 'Stop'
$hubRoot = Split-Path -Parent $PSScriptRoot
$hubExe = Join-Path $hubRoot 'builds/windows/RobotHub.exe'
if (-not (Test-Path -LiteralPath $hubExe)) { throw 'Build first: python tools/task.py build windows' }
Write-Host 'Robot Hub: OpenAI live text with simulated robots. Submitted text goes to OpenAI.'
Write-Host 'The key is used only in the launched process environment; it is not saved to a file.'
$hubModel = Read-Host 'Model ID (Enter = gpt-4o-mini)'
if ([string]::IsNullOrWhiteSpace($hubModel)) { $hubModel = 'gpt-4o-mini' }
$hubSecret = Read-Host 'Paste the OpenAI API key here (hidden)' -AsSecureString
$hubPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($hubSecret)
$hubOldKey = $env:OPENAI_API_KEY
$hubOldModel = $env:ROBOT_HUB_MODEL
try {
    $env:OPENAI_API_KEY = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($hubPointer)
    $env:ROBOT_HUB_MODEL = $hubModel
    if ([string]::IsNullOrWhiteSpace($env:OPENAI_API_KEY)) { throw 'No key provided.' }
    Start-Process -FilePath $hubExe -ArgumentList '--live-provider' -WorkingDirectory (Split-Path -Parent $hubExe) | Out-Null
    Write-Host 'Robot Hub launched. Select a robot and start its simulation.'
} finally {
    $env:OPENAI_API_KEY = $hubOldKey
    $env:ROBOT_HUB_MODEL = $hubOldModel
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($hubPointer)
    $hubSecret.Dispose()
}
