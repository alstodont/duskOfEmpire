@echo off
setlocal
cd /d "%~dp0"
if exist "%~dp0dist\win-x64\DuskOfEmpire.Client.exe" (
  start "" "%~dp0dist\win-x64\DuskOfEmpire.Client.exe"
  exit /b 0
)
if exist "%~dp0DuskOfEmpire.Client.exe" (
  start "" "%~dp0DuskOfEmpire.Client.exe"
  exit /b 0
)
echo Autonomous Windows x64 build was not found.
echo Run publish-win-x64.bat on a machine with the .NET 8 SDK, then start this script again.
pause
exit /b 1
