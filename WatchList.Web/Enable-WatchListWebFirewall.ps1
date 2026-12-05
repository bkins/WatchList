#Requires -RunAsAdministrator
[CmdletBinding()]
param([string] $InterfaceAlias = 'Wi-Fi')

$ErrorActionPreference = 'Stop'
$program = Join-Path $PSScriptRoot 'WatchList.Web.exe'
if (!(Test-Path -LiteralPath $program -PathType Leaf)) {
    throw 'Run this script from the published WatchList Web folder.'
}
if (!(Get-NetConnectionProfile -InterfaceAlias $InterfaceAlias |
        Where-Object NetworkCategory -eq 'Private')) {
    throw 'Connect the selected adapter to your private home network before running this script.'
}

$rules = @(
    @{ Name = 'WatchListWeb-Rc2-Http'; DisplayName = 'WatchList Web HTTP (home network)'; Protocol = 'TCP'; LocalPort = 48123 }
    @{ Name = 'WatchListWeb-Rc2-Discovery'; DisplayName = 'WatchList Web discovery (home network)'; Protocol = 'UDP'; LocalPort = 5353 }
)
foreach ($rule in $rules) {
    if (!(Get-NetFirewallRule -Name $rule.Name -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule @rule -Program $program -InterfaceAlias $InterfaceAlias `
            -Profile Private -RemoteAddress LocalSubnet -Direction Inbound -Action Allow | Out-Null
    } else {
        Set-NetFirewallRule -Name $rule.Name -Protocol $rule.Protocol -LocalPort $rule.LocalPort `
            -Program $program -InterfaceAlias $InterfaceAlias `
            -Profile Private -RemoteAddress LocalSubnet -Direction Inbound -Action Allow -Enabled True
    }
}

Get-NetFirewallRule -Name $rules.Name | Select-Object DisplayName, Profile, Enabled
