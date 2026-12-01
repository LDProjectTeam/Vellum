[CmdletBinding()]
param(
    [string]$EnginePath,
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'

# $PSScriptRoot is available in the body but not reliably in parameter defaults
# on Windows PowerShell 5.1, so resolve the sibling engine path here.
if ([string]::IsNullOrWhiteSpace($EnginePath)) {
    $EnginePath = Join-Path $PSScriptRoot 'Vellum.TorrentEngine.exe'
}

$currentRuleNames = @(
    'Vellum - Torrent Engine TCP',
    'Vellum - Torrent Engine UDP'
)

$legacyRuleNames = @(
    'Vellum - BitTorrent TCP 4240-4249',
    'Vellum - BitTorrent UDP 4240-4249',
    'Vellum - BitTorrent TCP 6881',
    'Vellum - BitTorrent UDP 6881',
    'Nexora - BitTorrent TCP 4240-4249',
    'Nexora - BitTorrent UDP 4240-4249',
    'Nexora - BitTorrent TCP 6881',
    'Nexora - BitTorrent UDP 6881'
)

foreach ($name in @($currentRuleNames + $legacyRuleNames)) {
    Remove-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue | Out-Null
}

if ($Remove) {
    exit 0
}

if (-not (Test-Path -LiteralPath $EnginePath -PathType Leaf)) {
    Write-Warning "Torrent engine not found: $EnginePath"
    exit 0
}

try {
    New-NetFirewallRule -DisplayName $currentRuleNames[0] `
        -Direction Inbound -Action Allow -Protocol TCP -Program $EnginePath -Profile Any | Out-Null
    New-NetFirewallRule -DisplayName $currentRuleNames[1] `
        -Direction Inbound -Action Allow -Protocol UDP -Program $EnginePath -Profile Any | Out-Null
}
catch {
    # Firewall setup is best effort: without rules the launcher still works in
    # outgoing-only mode, and the installer must not fail because of it.
    Write-Warning $_.Exception.Message
}

exit 0
