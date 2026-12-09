# Build and Package Script for BDH External Controls

param(
    [string]$OutputDir = "releases"
)

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$binDir = Join-Path $projectRoot "bin/Release/net481"
$releaseDir = Join-Path $projectRoot $OutputDir
$ErrorActionPreference = "Stop"

# Create release directory if it doesn't exist
if (-not (Test-Path $releaseDir)) {
    New-Item -ItemType Directory -Path $releaseDir | Out-Null
}

# Get the latest commit hash for naming
$commitHash = & git rev-parse --short HEAD
$timestamp = Get-Date -Format "yyyy-MM-dd_HH-mm-ss"
$packageName = "User.BDHExternalControls_${commitHash}_${timestamp}.zip"
$packagePath = Join-Path $releaseDir $packageName

Write-Host "Building project..." -ForegroundColor Cyan
dotnet build --configuration Release --nologo

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!" -ForegroundColor Red
    exit 1
}

Write-Host "Build successful!" -ForegroundColor Green
Write-Host ""

# Create zip package
Write-Host "Creating package: $packageName" -ForegroundColor Cyan

# Remove old zip if exists
if (Test-Path $packagePath) {
    Remove-Item $packagePath
}

# Create zip with the DLL and resources
$filesToZip = @(
    @{ Path = Join-Path $binDir "User.BDHExternalControls.dll"; ZipPath = "User.BDHExternalControls.dll" },
    @{ Path = Join-Path $binDir "User.BDHExternalControls.pdb"; ZipPath = "User.BDHExternalControls.pdb" },
    @{ Path = Join-Path $binDir "fr"; ZipPath = "fr" },
    @{ Path = Join-Path $projectRoot "Languages"; ZipPath = "Languages" },
    @{ Path = Join-Path $projectRoot "Installation-BDHExternalControls.txt"; ZipPath = "Installation-BDHExternalControls.txt" }
)

$compress = @{
    Path = @()
    CompressionLevel = "Optimal"
    DestinationPath = $packagePath
}

foreach ($file in $filesToZip) {
    if (Test-Path $file.Path) {
        $compress.Path += $file.Path
    }
}

Compress-Archive @compress -Force

Write-Host "Package created: $packagePath" -ForegroundColor Green
Write-Host ""

# Display package info
$packageInfo = Get-Item $packagePath
Write-Host "Package Details:" -ForegroundColor Yellow
Write-Host "  Name: $($packageInfo.Name)"
Write-Host "  Size: $([math]::Round($packageInfo.Length / 1KB, 2)) KB"
Write-Host "  Path: $($packageInfo.FullName)"
Write-Host "  Modified: $($packageInfo.LastWriteTime)"
Write-Host ""

# List files in zip
Write-Host "Contents:" -ForegroundColor Yellow
$zip = [System.IO.Compression.ZipFile]::OpenRead($packagePath)
foreach ($entry in $zip.Entries) {
    if ($entry.Length -gt 0) {
        Write-Host "  - $($entry.FullName) ($([math]::Round($entry.Length / 1KB, 2)) KB)"
    }
}
$zip.Dispose()

Write-Host ""
Write-Host "Building installer with Inno Setup 6..." -ForegroundColor Cyan
$iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if ($iscc) {
    $isccPath = $iscc.Source
} else {
    $isccPath = Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"
}
if (-not (Test-Path $isccPath)) {
    throw "Inno Setup 6 compiler not found. Install Inno Setup 6 or add ISCC.exe to PATH."
}
$version = ([xml](Get-Content (Join-Path $projectRoot "BdhExternalControls.csproj") -Raw)).Project.PropertyGroup.Version
& $isccPath "/DPluginVersion=$version" "/DOutputDir=$releaseDir" (Join-Path $projectRoot "installer.iss")
if ($LASTEXITCODE -ne 0) {
    throw "Installer compilation failed."
}

Write-Host ""
Write-Host "Build and package complete!" -ForegroundColor Green
Write-Host "Output: $packagePath"
Write-Host "Installer: $(Join-Path $releaseDir 'BDHEnhancedControls-Setup.exe')"
