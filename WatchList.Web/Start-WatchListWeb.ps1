[CmdletBinding()]
param(
    [string] $InterfaceAlias
  , [string] $DatabasePath = (Join-Path $env:LOCALAPPDATA 'User Name\com.companyname.watchlists\Data\watchlist.db')
  , [string] $FullClientCertificateThumbprint
)

$ErrorActionPreference = 'Stop'

$profiles = @(Get-NetConnectionProfile | Where-Object {
    $_.NetworkCategory -eq 'Private' -and
    (!$InterfaceAlias -or $_.InterfaceAlias -eq $InterfaceAlias)
})
$addresses = @(foreach ($profile in $profiles) {
    Get-NetIPAddress -InterfaceIndex $profile.InterfaceIndex -AddressFamily IPv4 -AddressState Preferred |
        Where-Object { $_.IPAddress -notlike '169.254.*' -and -not $_.SkipAsSource }
})
if ($addresses.Count -ne 1) {
    throw 'Connect to one private home network or run this script with -InterfaceAlias for the home adapter.'
}
if (!$FullClientCertificateThumbprint -and !(Test-Path -LiteralPath $DatabasePath -PathType Leaf)) {
    throw 'The Windows WatchList database was not found. Open WatchList first or pass the existing database path using -DatabasePath.'
}

$server = Join-Path $PSScriptRoot 'WatchList.Web.exe'
if (!(Test-Path -LiteralPath $server -PathType Leaf)) {
    throw 'Run this launcher from the published WatchList Web folder.'
}

$address = $addresses[0].IPAddress
$interfaceIndex = $addresses[0].InterfaceIndex
$options = @()
if ($FullClientCertificateThumbprint) {
    $options = @('--FullClientCertificateThumbprint', $FullClientCertificateThumbprint)
    Write-Host "Open https://watchlist.local:48123/ in Safari on your home Wi-Fi."
} else {
    Write-Host "Open http://watchlist.local:48123/ in Safari on your home Wi-Fi."
    Write-Host "IP fallback: http://${address}:48123/. Close this window to stop WatchList Web."
}
& $server --ListenAddress $address --DatabasePath $DatabasePath --DiscoveryInterface $interfaceIndex @options
exit $LASTEXITCODE
