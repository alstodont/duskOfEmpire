@echo off
setlocal
cd /d "%~dp0"
dotnet publish src\DuskOfEmpire.Client\DuskOfEmpire.Client.csproj -c Release -r win-x64 --self-contained true -o dist\win-x64
if errorlevel 1 (
  echo Publish failed.
  pause
  exit /b 1
)
echo Published dist\win-x64\DuskOfEmpire.Client.exe
echo The show machine does not need the .NET SDK.
