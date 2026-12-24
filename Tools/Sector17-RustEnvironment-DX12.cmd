@echo off
setlocal
rem Explicit isolated Rust HDRP range; normal Sector17.exe remains the original Expedition.
if not exist "%~dp0Sector17.exe" goto missing
if /I "%~1"=="--verify" goto verify
start "" /D "%~dp0." "%~dp0Sector17.exe" -force-d3d12 -sector17-rust-environment -screen-fullscreen 0 -screen-width 1600 -screen-height 900
exit /b %errorlevel%
:verify
rem Visible camera render required for hardware DXR and genuine Game screenshot.
start "" /WAIT /D "%~dp0." "%~dp0Sector17.exe" -force-d3d12 -sector17-rust-environment-check -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "%TEMP%\Sector17-RustEnvironment-DX12.log"
exit /b %errorlevel%
:missing
echo Sector17.exe is missing. Keep this launcher next to the game.
exit /b 2
