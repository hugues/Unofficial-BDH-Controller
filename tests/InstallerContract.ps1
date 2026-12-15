$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$installer = Get-Content -LiteralPath (Join-Path $root 'installer.iss') -Raw
$releaseInfo = Get-Content -LiteralPath (Join-Path $root 'ReleaseInfo.cs') -Raw
if ($installer -notmatch '(?m)^OutputBaseFilename=([^\r\n]+)\s*$') {
    throw 'Installer output name was not found.'
}
$installerName = $Matches[1].Trim() + '.exe'
if ($releaseInfo -notmatch 'InstallerName\s*=\s*"([^"]+)"') {
    throw 'Update installer name was not found.'
}
if ($installerName -cne $Matches[1]) {
    throw "Installer output $installerName does not match the update detector $($Matches[1])."
}
Write-Output 'Installer name contract passed.'
