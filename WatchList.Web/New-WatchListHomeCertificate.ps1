[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
$store = 'Cert:\CurrentUser\My'
$directory = New-Item -ItemType Directory -Path $OutputDirectory -Force
$rootPath = Join-Path $directory.FullName 'WatchList-Home-Root.cer'
if (Test-Path -LiteralPath $rootPath) {
    throw 'Choose an output directory without a WatchList home root certificate.'
}

$root = New-SelfSignedCertificate -Subject 'CN=WatchList Home Root' -CertStoreLocation $store `
    -Type Custom -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable `
    -KeyUsage CertSign, CRLSign -TextExtension @('2.5.29.19={critical}{text}ca=1&pathlength=0') `
    -NotAfter (Get-Date).AddYears(2)
try {
    $server = New-SelfSignedCertificate -DnsName 'watchlist.local' -CertStoreLocation $store `
        -Signer $root -Type SSLServerAuthentication -KeyAlgorithm RSA -KeyLength 2048 `
        -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddDays(365)
    Export-Certificate -Cert $root -FilePath $rootPath | Out-Null
    Write-Host "Install this public root certificate on the household iPhone: $rootPath"
    Write-Host "Verify its SHA-256 fingerprint: $((Get-FileHash -LiteralPath $rootPath).Hash)"
    Write-Host "Server certificate thumbprint: $($server.Thumbprint)"
} finally {
    Remove-Item -LiteralPath (Join-Path $store $root.Thumbprint) -DeleteKey
}
