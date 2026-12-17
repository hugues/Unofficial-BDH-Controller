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

    $sdkOk = $null -ne $sdkVersion -and $sdkVersion.Major -ge 10
    Show-Result -Ok $sdkOk -Name "SDK .NET 10+" `
        -Detail $(if ($sdkVersion) { "SDK detecte: $sdkVersion" } else { "dotnet est present, mais aucun SDK n'est installe" }) `
        -Action "winget install --id Microsoft.DotNet.SDK.10 --exact"

    if (-not $sdkOk -and $InstallMissing) {
        Write-Host "Installation du SDK .NET 10..." -ForegroundColor Cyan
        winget install --id Microsoft.DotNet.SDK.10 --exact --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw "L'installation du SDK .NET 10 a echoue." }
        $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
    }
}
else {
    Show-Result -Ok $false -Name "SDK .NET 10+" `
        -Detail "dotnet.exe est absent du PATH" `
        -Action "winget install --id Microsoft.DotNet.SDK.10 --exact"

    if ($InstallMissing) {
        Write-Host "Installation du SDK .NET 10..." -ForegroundColor Cyan
        winget install --id Microsoft.DotNet.SDK.10 --exact --accept-package-agreements --accept-source-agreements
        if ($LASTEXITCODE -ne 0) { throw "L'installation du SDK .NET 10 a echoue." }
        $env:Path = [Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [Environment]::GetEnvironmentVariable("Path", "User")
    }
}

$frameworkPackPaths = @(
    "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1",
    "${env:ProgramFiles}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1"
)
$frameworkPack = $frameworkPackPaths | Where-Object { Test-Path $_ } | Select-Object -First 1
$nugetReferencePack = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.netframework.referenceassemblies.net481\1.0.3"
$frameworkReferenceAvailable = ($null -ne $frameworkPack) -or (Test-Path $nugetReferencePack)

Show-Result -Ok $frameworkReferenceAvailable -Name "Reference .NET Framework 4.8.1" `
    -Detail $(if ($frameworkPack) { $frameworkPack } elseif (Test-Path $nugetReferencePack) { "Assemblies NuGet deja restaurees: $nugetReferencePack" } else { "Ni le Developer Pack ni les assemblies de reference NuGet ne sont disponibles" }) `
    -Action "Executer dotnet restore .\BDHEnhancedControls.csproj"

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

function Find-InnoSetupCompiler {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $candidatePaths = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6.7.3\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6.7.3\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )

    foreach ($candidate in $candidatePaths) {
        if ($candidate -and (Test-Path $candidate)) {
            return (Resolve-Path $candidate).Path
        }
    }

    return $null
}

$isccPath = Find-InnoSetupCompiler

if ($isccPath) {
    Show-Result -Ok $true -Name "Inno Setup 6" -Detail $isccPath
}
else {
    Show-Result -Ok $false -Name "Inno Setup 6" `
        -Detail "ISCC.exe est introuvable" `
        -Action "winget install --id JRSoftware.InnoSetup --exact --scope machine --silent"

    if ($InstallMissing) {
        if (-not (Test-CommandAvailable "winget")) {
            throw "winget est introuvable. Installez App Installer depuis le Microsoft Store."
        }

        Write-Host "Installation d'Inno Setup 6..." -ForegroundColor Cyan
        winget install --id JRSoftware.InnoSetup --exact --scope machine --silent --force `
            --accept-package-agreements --accept-source-agreements

        if ($LASTEXITCODE -ne 0) {
            throw "L'installation d'Inno Setup 6 a echoue avec le code $LASTEXITCODE. Lancez winget dans un terminal administrateur pour voir l'erreur."
        }

        $isccPath = Find-InnoSetupCompiler
        if (-not $isccPath) {
            throw "Inno Setup a ete traite par winget, mais ISCC.exe reste introuvable. Fermez les applications Inno Setup ouvertes, redemarrez le terminal, puis relancez le script."
        }

        $script:problems--
        Write-Host "[OK]       Inno Setup 6" -ForegroundColor Green
        Write-Host "           $isccPath"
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
