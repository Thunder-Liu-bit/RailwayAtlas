@echo off
cd /d "%~dp0"
if not exist "dist\sw.js" (
    echo Build RailwayWeb first. See README.md.
    pause
    exit /b 1
)
echo RailwayAtlas - http://127.0.0.1:4173/
echo Press Ctrl+C or close this window to stop the local preview.
call npm.cmd run preview -- --host 127.0.0.1 --port 4173 --strictPort --open
if errorlevel 1 pause
