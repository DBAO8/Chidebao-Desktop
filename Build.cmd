@echo off
pushd "%~dp0"
where pwsh.exe >nul 2>nul
if errorlevel 1 (
    powershell.exe -NoProfile -NonInteractive -File ".\Build.ps1"
) else (
    pwsh.exe -NoProfile -NonInteractive -File ".\Build.ps1"
)
set "result=%ERRORLEVEL%"
popd
exit /b %result%
