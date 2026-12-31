param([ValidateSet('Build','Sign')][string]$Phase='Build')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$repo=$env:GITHUB_REPOSITORY
$tag=if($env:RAYBEAR_TAG){$env:RAYBEAR_TAG}else{$env:GITHUB_REF_NAME}
if ($repo -notmatch '^[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+$' -or $tag -cnotmatch '^v(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})$') {throw 'Use a stable tag such as v0.20.0.'}
$version=$tag.Substring(1)
$public=(Get-Content -Raw publisher.xml).Trim()
if ($public -cnotmatch '^<RSAKeyValue><Modulus>[A-Za-z0-9+/=]+</Modulus><Exponent>[A-Za-z0-9+/=]+</Exponent></RSAKeyValue>$') {throw 'Invalid publisher.xml'}
if ($Phase -eq 'Build') {
    @"
internal static class ReleaseInfo {
    internal static readonly string Version="$version", Repository="$repo", PublicKey="$public";
}
"@ | Set-Content ReleaseInfo.cs -Encoding ASCII
    & .\build.cmd test
    if ($LASTEXITCODE -ne 0) {throw 'Build or tests failed.'}
    $compiler = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
    if (!(Test-Path $compiler)) { $compiler=(Get-Command makensis.exe -ErrorAction Stop).Source }
    & $compiler "/DVERSION=$version" Setup.nsi
    if ($LASTEXITCODE -ne 0 -or !(Test-Path Raybear-Setup.exe)) {throw 'Installer build failed.'}
    Get-FileHash raybear.exe -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant() + '  raybear.exe' } | Set-Content SHA256.txt -Encoding ASCII
    Get-FileHash Raybear-Setup.exe -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLowerInvariant() + '  Raybear-Setup.exe' } | Add-Content SHA256.txt -Encoding ASCII
    Compress-Archive -Force -Path raybear.exe,Start.cmd,FONT-LICENSE.txt,INSTALL.md,README.md,SHARING.md,PUBLISH.md,Raybear-Keybinds.md,Extensions.md,Google-Calendar-Setup.md,YASB.md,YASB-Active-Window.yaml,samples,HESTIA.md,raybear-hestia,SHA256.txt -DestinationPath Raybear-Windows.zip
} else {
    $rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
    $rsa.PersistKeyInCsp=$false
    try {
        $rsa.FromXmlString($env:RAYBEAR_SIGNING_KEY.Trim())
        if ($rsa.ToXmlString($false) -cne $public) {throw 'Signing key mismatch.'}
        $hash=(Get-FileHash raybear.exe -Algorithm SHA256).Hash.ToLowerInvariant()
        $payload=[Text.Encoding]::UTF8.GetBytes("raybear|$repo|$version|$hash")
        $sig=[Convert]::ToBase64String($rsa.SignData($payload,'SHA256'))
        @{ version=$version; hash=$hash; signature=$sig } | ConvertTo-Json -Compress | Set-Content raybear-update.json -Encoding ASCII
    } finally { $rsa.Dispose() }
    & .\tests\VerifyRelease.exe raybear-update.json raybear.exe $version
    if ($LASTEXITCODE -ne 0) {throw 'Manifest did not match the published EXE.'}
}
