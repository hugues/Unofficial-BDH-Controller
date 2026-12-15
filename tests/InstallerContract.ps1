$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$installer = Get-Content -LiteralPath (Join-Path $root 'installer.iss') -Raw
if ($installer -notmatch '(?m)^OutputBaseFilename=([^\r\n]+)\s*$') {
    throw 'Installer output name was not found.'
}
$installerName = $Matches[1].Trim()
if ($installerName -cne 'BDH-ActiveShifter-EnhancedControls-{#PluginVersion}-Setup') {
    throw "Unexpected versioned installer output name: $installerName."
}
foreach ($legacy in @('User.BDHExternalControls.dll', 'User.BDHExternalControls.resources.dll')) {
    if (-not $installer.Contains($legacy)) {
        throw "Installer does not remove legacy DLL $legacy."
    }
}
Write-Output 'Installer name contract passed.'
