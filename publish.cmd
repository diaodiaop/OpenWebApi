@echo off
setlocal
cd /d "%~dp0"

set "PROJECT=%~dp0OpenWebApi.csproj"
set "OUTPUT=%~dp0publish"

echo ========================================
echo  OpenWebApi - IIS Publish
echo ========================================
echo.
echo Output directory:
echo   %OUTPUT%
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERROR] .NET 10 SDK was not found. Please install the .NET 10 SDK.
    pause
    exit /b 1
)

if exist "%OUTPUT%" (
    echo Cleaning previous publish output...
    rmdir /s /q "%OUTPUT%"
    if exist "%OUTPUT%" (
        echo [ERROR] Could not clean publish directory. Close files using it and retry.
        pause
        exit /b 1
    )
)

echo Publishing...
dotnet publish "%PROJECT%" --configuration Release --output "%OUTPUT%" --self-contained false
if errorlevel 1 (
    echo.
    echo [ERROR] Publish failed.
    pause
    exit /b 1
)

echo.
echo ========================================
echo  Publish completed successfully!
echo ========================================
echo.
echo Copy the contents of this folder to your IIS website directory:
echo   %OUTPUT%
echo.
echo Ensure the IIS server has the .NET 10 Hosting Bundle installed.
echo Configure the SQL Server connection string in appsettings.json.
echo.
pause
