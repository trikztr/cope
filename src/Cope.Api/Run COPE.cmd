@echo off
setlocal
cd /d "%~dp0"

echo Starting COPE at http://localhost:5199 ...
start "" "%~dp0Cope.Api.exe"
timeout /t 2 /nobreak >nul
start "" "http://localhost:5199"

endlocal
