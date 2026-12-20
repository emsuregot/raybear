@echo off
setlocal
cd /d "%~dp0"
title raybear startup check
echo Starting raybear...
if not exist "raybear.exe" (
 echo raybear.exe is missing. Extract the entire ZIP to a folder first.
 pause
 exit /b 1
)
powershell.exe -NoProfile -Command "try { $p=Start-Process -FilePath (Join-Path (Get-Location) 'raybear.exe') -PassThru -ErrorAction Stop; Start-Sleep -Seconds 3; if ($p.HasExited) { Write-Host 'Exit code' $p.ExitCode; if ($p.ExitCode -eq 0) { Write-Host 'Check the existing raybear window.' } } else { $p.Refresh(); Write-Host 'Process ID' $p.Id; if ($p.MainWindowHandle -ne 0) {Write-Host 'Window detected. Press Alt+Tab to find raybear.'} else {Write-Host 'No visible main window detected yet.'} } } catch {Write-Host $_.Exception.Message}"
echo.
echo Latest startup log if available
if exist "%TEMP%\raybear-startup.log" (type "%TEMP%\raybear-startup.log") else (echo No log found. Windows may not have started the program.)
echo.
echo If the panel did not open, share the last few lines, hiding personal paths.
pause
