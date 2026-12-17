[CmdletBinding()]
param(
    [switch]$InstallMissing,
    [string]$SimHubPath = "C:\Program Files (x86)\SimHub"
)

$ErrorActionPreference = "Stop"
$problems = 0

function Test-CommandAvailable {
    param([string]$Name)

    return $null -ne (Get-Command $Name -ErrorAction SilentlyContinue)
}

function Show-Result {
    param(
        [bool]$Ok,
        [string]$Name,
        [string]$Detail,
        [string]$Action = ""
    )

    if ($Ok) {
        Write-Host "[OK]       $Name" -ForegroundColor Green
        if ($Detail) { Write-Host "           $Detail" }
    }
    else {
        $script:problems++
        Write-Host "[MANQUANT] $Name" -ForegroundColor Red
        if ($Detail) { Write-Host "           $Detail" }
        if ($Action) { Write-Host "           Action: $Action" -ForegroundColor Yellow }
    }
}

Write-Host "Verification des composants de compilation - BDH Enhanced Controls" -ForegroundColor Cyan
Write-Host ""

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnet) {
    $dotnetInfo = & dotnet --info 2>&1
    $sdkLines = $dotnetInfo | Where-Object { $_ -match '^  ([0-9]+\.[0-9]+\.[0-9]+)' }

    $sdkVersion = $null
    foreach ($line in $sdkLines) {
        if ($line -match '^  ([0-9]+\.[0-9]+\.[0-9]+)') {
            $candidate = [version]$Matches[1]
            if ($null -eq $sdkVersion -or $candidate -gt $sdkVersion) {
                $sdkVersion = $candidate
            }
        }
    }

    $sdkOk = $null -ne $sdkVersion -and $sdkVersion.Major -ge 8
    Show-Result -Ok $sdkOk -Name "SDK .NET 8+" `
        -Detail $(if ($sdkVersion) { "SDK detecte: $sdkVersion" } else { "dotnet est present, mais aucun SDK n'est installe" }) `
        -Action "winget install --id Microsoft.DotNet.SDK.8 --exact"

    if (-not $sdkOk -and $InstallMissing) {
        Write-Host "Installation du SDK .NET 8..." -ForegroundColor Cyan
        winget install --id Microsoft.DotNet.SDK.8 --exact --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw "L'installation du SDK .NET 8 a echoue." }
        $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
    }
}
else {
    Show-Result -Ok $false -Name "SDK .NET 8+" `
        -Detail "dotnet.exe est absent du PATH" `
        -Action "winget install --id Microsoft.DotNet.SDK.8 --exact"

    if ($InstallMissing) {
        Write-Host "Installation du SDK .NET 8..." -ForegroundColor Cyan
        winget install --id Microsoft.DotNet.SDK.8 --exact --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw "L'installation du SDK .NET 8 a echoue." }
        $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
    }
}

$frameworkPackPaths = @(
    "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1",
    "${env:ProgramFiles}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1"
)
$frameworkPack = $frameworkPackPaths | Where-Object { Test-Path $_ } | Select-Object -First 1
Show-Result -Ok ($null -ne $frameworkPack) -Name "Reference .NET Framework 4.8.1" `
    -Detail $(if ($frameworkPack) { $frameworkPack } else { "Le Developer Pack .NET Framework 4.8.1 est introuvable" }) `
    -Action "Installer le Developer Pack hors ligne de .NET Framework 4.8.1 depuis Microsoft"

if (Test-Path $SimHubPath) {
    Write-Host "[OK]       Installation SimHub" -ForegroundColor Green
    Write-Host "           $SimHubPath"
}
else {
    Show-Result -Ok $false -Name "Installation SimHub" `
        -Detail "Le dossier $SimHubPath est introuvable" `
        -Action "Installer ou deplacer SimHub, puis relancer avec -SimHubPath 'C:\chemin\SimHub'"
}

$requiredSimHubDlls = @(
    "GameReaderCommon.dll",
    "SimHub.Plugins.dll",
    "SimHub.Logging.dll",
    "WoteverLocalization.dll",
    "log4net.dll",
    "User.ActiveShifter.dll",
    "Newtonsoft.Json.dll",
    "OxyPlot.dll",
    "MahApps.Metro.IconPacks.Material.dll",
    "MahApps.Metro.dll"
)

if (Test-Path $SimHubPath) {
    foreach ($dll in $requiredSimHubDlls) {
        Show-Result -Ok (Test-Path (Join-Path $SimHubPath $dll)) -Name $dll `
            -Detail $(if (Test-Path (Join-Path $SimHubPath $dll)) { Join-Path $SimHubPath $dll } else { "DLL absente dans le dossier SimHub" }) `
            -Action "Installer SimHub et le plugin officiel BDH Active Shifter"
    }
}

$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $isccPath = Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"
    if (Test-Path $isccPath) {
        $iscc = @{ Source = $isccPath }
    }
}

if ($iscc) {
    Show-Result -Ok $true -Name "Inno Setup 6" -Detail $iscc.Source
}
else {
    Show-Result -Ok $false -Name "Inno Setup 6" `
        -Detail "ISCC.exe est introuvable" `
        -Action "winget install --id JRSoftware.InnoSetup --exact"

    if ($InstallMissing) {
        Write-Host "Installation d'Inno Setup 6..." -ForegroundColor Cyan
        winget install --id JRSoftware.InnoSetup --exact --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw "L'installation d'Inno Setup 6 a echoue." }
    }
}

Write-Host ""
if ($problems -eq 0) {
    Write-Host "Tous les composants controles sont disponibles." -ForegroundColor Green
    exit 0
}

Write-Host "$problems verification(s) necessitent une action." -ForegroundColor Yellow
Write-Host "Relancez ensuite: powershell -ExecutionPolicy Bypass -File .\Check-BuildPrerequisites.ps1"
exit 1
