@echo off
setlocal
rem Separate save-free survivor range. Normal Expedition executable and settings are unchanged.
if not exist "%~dp0Sector17.exe" goto missing
set "API=-force-d3d12"
set "VERIFY=0"
:parse
if "%~1"=="" goto launch
if /I "%~1"=="--dx11" goto dx11
if /I "%~1"=="--verify" goto verify
if /I "%~1"=="--help" goto help
echo Unknown option: use --dx11 or --verify.
exit /b 2
:dx11
set "API=-force-d3d11"
shift
goto parse
:verify
set "VERIFY=1"
shift
goto parse
:launch
if "%VERIFY%"=="1" goto check
start "" /D "%~dp0." "%~dp0Sector17.exe" %API% -sector17-rust-player -screen-fullscreen 0 -screen-width 1600 -screen-height 900
exit /b %errorlevel%
:check
rem Visible player test: actual camera, physics, screenshots and recorded audio bank.
start "" /WAIT /D "%~dp0." "%~dp0Sector17.exe" %API% -sector17-rust-player-check -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "%TEMP%\Sector17-RustPlayer%API%.log"
exit /b %errorlevel%
:help
echo Dedicated Rust player range: DX12 by default, --dx11 for compatibility, --verify for a visible self-test.
exit /b 0
:missing
echo Sector17.exe is missing. Keep this launcher next to the game.
exit /b 2
