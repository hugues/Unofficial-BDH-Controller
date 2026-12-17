# Build and Package Script for BDH External Controls

param(
    [string]$OutputDir = "releases"
)

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$releaseDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir } else { Join-Path $projectRoot $OutputDir }
$ErrorActionPreference = "Stop"

# Create release directory if it doesn't exist
if (-not (Test-Path $releaseDir)) {
    New-Item -ItemType Directory -Path $releaseDir | Out-Null
}

Write-Host "Building project..." -ForegroundColor Cyan
dotnet build (Join-Path $projectRoot "BDHEnhancedControls.csproj") --configuration Release --nologo

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "Build successful!" -ForegroundColor Green
Write-Host ""

Write-Host "Building installer with Inno Setup 6..." -ForegroundColor Cyan
$iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if ($iscc) {
    $isccPath = $iscc.Source
} else {
    $candidatePaths = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6.7.3\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6.7.3\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    )

    $isccPath = $candidatePaths | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if (-not $isccPath -or -not (Test-Path $isccPath)) {
    throw "Inno Setup 6 compiler not found. Install Inno Setup 6 or add ISCC.exe to PATH."
}
$version = ([xml](Get-Content (Join-Path $projectRoot "BDHEnhancedControls.csproj") -Raw)).Project.PropertyGroup.Version
& $isccPath "/DPluginVersion=$version" "/DOutputDir=$releaseDir" (Join-Path $projectRoot "installer.iss")
if ($LASTEXITCODE -ne 0) {
    throw "Installer compilation failed."
}

Write-Host ""
Write-Host "Build and installer complete!" -ForegroundColor Green
Write-Host "Installer: $(Join-Path $releaseDir "BDH-ActiveShifter-EnhancedControls-$version-Setup.exe")"
