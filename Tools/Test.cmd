@echo off
setlocal
cd /d "%~dp0.."
if not "%~1"=="" set "GODOT_PATH=%~1"
if not defined GODOT_PATH (
    echo Usage: Tools\Test.cmd "C:\path\Godot_mono_console.exe" [--smoke-test, --feature-test, --systems-test, --blueprint-test or --playability-test]
    exit /b 1
)
set "TEST_MODE=--self-test"
if not "%~2"=="" set "TEST_MODE=%~2"
dotnet build SpaceFleetRTS.csproj
if errorlevel 1 exit /b 1
if not exist TestResults mkdir TestResults
"%GODOT_PATH%" --headless --path "%CD%" --log-file "%CD%\TestResults\simulation.log" -- %TEST_MODE%
exit /b %ERRORLEVEL%
