# Run once from Windows PowerShell on the publisher's PC.
param([Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$full = gh repo view $Repository --json nameWithOwner --jq .nameWithOwner
if ($LASTEXITCODE -ne 0 -or $full -ne $Repository) {throw 'Check gh auth login and repository name.'}
$folder = Join-Path $env:LOCALAPPDATA 'RaybearPublisher'
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$path = Join-Path $folder (($full.Replace('/','-')) + '.key')
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 3072
$rsa.PersistKeyInCsp = $false
try {
    if (Test-Path $path) {
        $encrypted = Get-Content -Raw $path | ConvertTo-SecureString
        $credential = New-Object System.Net.NetworkCredential('publisher',$encrypted)
        $rsa.FromXmlString($credential.Password)
    } else {
        if (Test-Path publisher.xml) {throw 'Existing public key found. Recover the original private key before continuing.'}
        $rsa.ToXmlString($true) | ConvertTo-SecureString -AsPlainText -Force | ConvertFrom-SecureString | Set-Content $path -Encoding ASCII
    }
    $pub = $rsa.ToXmlString($false)
    if ((Test-Path publisher.xml) -and ((Get-Content -Raw publisher.xml).Trim() -cne $pub)) {throw 'Public key mismatch.'}
    $pub | Set-Content publisher.xml -Encoding ASCII
    $rsa.ToXmlString($true) | gh secret set RAYBEAR_SIGNING_KEY --repo $full
    if ($LASTEXITCODE -ne 0) {throw 'Failed to configure repository secret. Retry on this PC.'}
    Write-Host "Ready. Commit publisher.xml. Encrypted publisher key stays at $path."
} finally { $rsa.Dispose() }
