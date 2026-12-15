@echo off
setlocal
cd /d "%~dp0.."
if not "%~1"=="" set "GODOT_PATH=%~1"
if not defined GODOT_PATH (
    echo Usage: Tools\Run.cmd "C:\path\Godot_mono.exe"
    echo Alternatively set GODOT_PATH to the Godot .NET executable.
    exit /b 1
)
dotnet build SpaceFleetRTS.csproj
if errorlevel 1 exit /b 1
"%GODOT_PATH%" --path "%CD%"
