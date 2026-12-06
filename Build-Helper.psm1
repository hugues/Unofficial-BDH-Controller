# Function to build and package after commit
# Add this to your PowerShell profile or use it manually

function Build-BDHExternalControls {
    param(
        [string]$ProjectPath = "C:\Users\Grruzh\Documents\BDH-Active RevEng"
    )
    
    Push-Location $ProjectPath
    
    Write-Host "Building BDH External Controls..." -ForegroundColor Cyan
    
    # Build the project
    dotnet build --configuration Release --nologo
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host ""
        Write-Host "Generating binaries package..." -ForegroundColor Cyan
        
        # Run the packaging script
        & powershell -ExecutionPolicy Bypass -NoProfile -File "build-and-package.ps1"
    } else {
        Write-Host "Build failed!" -ForegroundColor Red
    }
    
    Pop-Location
}

# Usage: Build-BDHExternalControls
# Or: Build-BDHExternalControls -ProjectPath "C:\path\to\project"

Export-ModuleMember -Function Build-BDHExternalControls
