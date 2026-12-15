@echo off
setlocal
cd /d "%~dp0"
if not exist "SpaceFleetRTS.exe" (
    echo Extract the entire ZIP first.
    pause
    exit /b 1
)
echo Space Fleet RTS - dedicated server for a local Playit agent
echo Local endpoint: 127.0.0.1:24731 UDP
echo Keep this window open. Close it to stop this server.
echo In the game choose the dedicated server option and enter 127.0.0.1:24731.
"SpaceFleetRTS.exe" --headless --log-file user://logs/dedicated.log -- --dedicated=24731 --loopback
if errorlevel 1 (
    echo Server failed to start. Check whether port 24731 is already in use.
    pause
    exit /b 1
)
