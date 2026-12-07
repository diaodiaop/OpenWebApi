@echo off
setlocal
cd /d "%~dp0"

echo ========================================
echo  OpenWebApi - Local Development
echo ========================================
echo.
echo Development URLs:
echo   HTTP : http://localhost:5101
echo   HTTPS: https://localhost:7101
echo.
echo Press Ctrl+C to stop.
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERROR] .NET 10 SDK was not found. Please install the .NET 10 SDK.
    pause
    exit /b 1
)

dotnet watch run --project "%~dp0OpenWebApi.csproj" --launch-profile OpenWebApi

echo.
echo Application stopped.
pause
