@echo off
cd /d "%~dp0"
call build.cmd
if errorlevel 1 (
 echo Build failed. Keep your previous EXE and send the compiler output.
 pause
 exit /b 1
)
echo Build complete. raybear.exe is ready.
pause
