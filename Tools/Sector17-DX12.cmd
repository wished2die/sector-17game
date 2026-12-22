@echo off
setlocal
rem Optional DX12 mode. For the usual, safer DX11 startup use Sector17.exe.
if not exist "%~dp0Sector17.exe" goto missing
if /I "%~1"=="--verify" goto verify
start "" /D "%~dp0." "%~dp0Sector17.exe" -force-d3d12
exit /b %errorlevel%

:verify
rem An isolated diagnostic, not a gameplay save. Its log lives in the user's TEMP.
start "" /WAIT /D "%~dp0." "%~dp0Sector17.exe" -force-d3d12 -batchmode -sector17-check -sector17-dxr-only -screen-fullscreen 0 -screen-width 800 -screen-height 500 -logFile "%TEMP%\Sector17-DX12-verify.log"
exit /b %errorlevel%

:missing
echo Sector17.exe is missing. Keep this launcher next to the game.
exit /b 2
