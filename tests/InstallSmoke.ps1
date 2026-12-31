# Disposable GitHub-hosted Windows runner only.
$ErrorActionPreference='Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RB_RUNNER -ne 'github-hosted') { throw 'Use a hosted Windows runner.' }
$dir = Join-Path $env:LOCALAPPDATA 'Programs\Raybear'
$settings = Join-Path $env:LOCALAPPDATA 'raybear\settings.json'
if ((Test-Path $dir) -or (Test-Path $settings)) { throw 'Clean profile required' }
function Invoke-SetupTest($exe,$arguments) {
    $proc = Start-Process -FilePath $exe -ArgumentList $arguments -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw "Failed to run $exe" }
}
$installed = Join-Path $dir 'raybear.exe'
$arp = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Raybear'
Invoke-SetupTest '.\Raybear-Setup.exe' '/S'
if ((Get-FileHash $installed).Hash -ne (Get-FileHash '.\raybear.exe').Hash) {throw 'Payload mismatch'}
if (!(Test-Path $arp) -or !(Get-Content $settings -Raw | ConvertFrom-Json).AutoUpdates) {throw 'Default setup failed'}
Invoke-SetupTest $installed '--setup-config 0 0 1 0'
Invoke-SetupTest '.\Raybear-Setup.exe' '/S'
if ((Get-Content $settings -Raw | ConvertFrom-Json).AutoUpdates) {throw 'Lost update preference'}
Invoke-SetupTest (Join-Path $dir 'Uninstall.exe') "/S _?=$dir"
if ((Test-Path $installed) -or (Test-Path $arp) -or !(Test-Path $settings)) {throw 'Uninstall failed'}
