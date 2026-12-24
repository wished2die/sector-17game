@echo off
setlocal
rem Explicit fallback for Windows drivers without a stable Direct3D12 device.
if not exist "%~dp0Sector17.exe" exit /b 2
start "" /D "%~dp0." "%~dp0Sector17.exe" -force-d3d11
exit /b %errorlevel%
