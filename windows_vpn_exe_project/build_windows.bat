@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK not found. Install the .NET 8 SDK for Windows, then run this again.
  pause
  exit /b 1
)
if exist "VpnDialer.exe" del /q "VpnDialer.exe"
if exist "bin" rmdir /s /q "bin"
if exist "obj" rmdir /s /q "obj"
dotnet publish VpnDialer.csproj -c Release --no-self-contained -p:PublishSingleFile=true -p:DebugType=None
if errorlevel 1 (
  echo Build failed.
  pause
  exit /b 1
)
copy /y "bin\Release\net8.0-windows\publish\VpnDialer.exe" "%~dp0VpnDialer.exe" >nul
echo Built: %~dp0VpnDialer.exe
pause
