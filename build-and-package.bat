@echo off
REM Build and Package Script for BDH External Controls (Windows)

cd /d "%~dp0"

echo Building project...
dotnet build --configuration Release --nologo
if errorlevel 1 (
    echo Build failed!
    exit /b 1
)

echo.
echo Building and packaging binaries...
powershell -ExecutionPolicy Bypass -NoProfile -File "build-and-package.ps1"
if errorlevel 1 (
    echo Packaging failed!
    exit /b 1
)

echo.
echo All done!
pause
