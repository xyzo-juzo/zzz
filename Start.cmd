@echo off
setlocal
cd /d "%~dp0"

set "APP=bin\Debug\net11.0-windows\HabitTracker.dll"

if not exist "%APP%" (
    echo Building HabitTracker...
    dotnet build HabitTracker.csproj
    if errorlevel 1 exit /b 1
)

powershell -NoProfile -Command "Start-Process -FilePath 'dotnet' -ArgumentList '%APP%' -WindowStyle Hidden"
