@echo off
setlocal
cd /d "%~dp0"
echo TileWorldFantasy - http://127.0.0.1:5274
powershell.exe -NoProfile -Command "try { $s = Invoke-RestMethod 'http://127.0.0.1:5274/api/defaults' -TimeoutSec 2; if ($s.continentKm -and $s.catchmentKm2) { exit 0 } } catch {}; exit 1"
if not errorlevel 1 (
    start "" "http://127.0.0.1:5274"
    exit /b 0
)
dotnet run --project WorldLab\Web -c Release --no-launch-profile -- --open
if errorlevel 1 pause
