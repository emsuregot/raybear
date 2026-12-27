@echo off
setlocal
cd /d "%~dp0"
call build.cmd
if errorlevel 1 goto failed
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /r:System.Core.dll /r:System.Web.Extensions.dll /out:tests\DictionaryChecks.exe WordLookup.cs tests\DictionaryChecks.cs
if errorlevel 1 goto failed
tests\DictionaryChecks.exe
if errorlevel 1 goto failed
start "" "%~dp0raybear.exe"
exit /b 0
:failed
echo Build or dictionary checks failed. See the error above.
pause
exit /b 1
