@echo off
setlocal
cd /d "%~dp0.."
if not "%~1"=="" set "GODOT_PATH=%~1"
if not defined GODOT_PATH (
    echo Usage: Tools\Export.cmd "C:\path\Godot_mono_console.exe"
    exit /b 1
)
if not exist Builds\Windows mkdir Builds\Windows
"%GODOT_PATH%" --headless --editor --path "%CD%" --export-release "Windows Desktop" "Builds/Windows/SpaceFleetRTS.exe"
if errorlevel 1 exit /b 1
if not exist Builds\Windows\data_SpaceFleetRTS_windows_x86_64\SpaceFleetRTS.dll (
    echo Export is missing the C# assembly. Check the Godot export log.
    exit /b 1
)
copy /Y Tools\Windows-Readme.txt Builds\Windows\START_HERE.txt >nul
copy /Y Tools\Start-Server.cmd Builds\Windows\Start-Server.cmd >nul
copy /Y Tools\Playit-Readme.txt Builds\Windows\PLAYIT.txt >nul
