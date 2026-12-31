@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework compiler unavailable. & exit /b 1)
set "FLAGS=/resource:obsidian.png,obsidian.png /resource:raybear-hestia\main.js,raybear-hestia.main.js /resource:raybear-hestia\manifest.json,raybear-hestia.manifest.json /nologo /codepage:65001 /optimize+ /platform:anycpu /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Management.dll /r:System.Web.dll /r:Microsoft.CSharp.dll"
set "FONT="
if exist FiraCode-Regular.ttf set "FONT=/resource:FiraCode-Regular.ttf,FiraCode-Regular.ttf"
"%CSC%" %FLAGS% %FONT% /resource:bear.gif,bear.gif /resource:reminder.wav,reminder.wav /resource:pomodoro-start.wav,pomodoro-start.wav /resource:pomodoro-end.wav,pomodoro-end.wav /resource:toggle-on.wav,toggle-on.wav /resource:toggle-off.wav,toggle-off.wav /target:winexe /win32icon:raybear.ico /out:raybear.exe *.cs || exit /b 1
if /i not "%1"=="test" exit /b 0
"%CSC%" %FLAGS% /out:tests\Checks.exe Core.cs Aliases.cs Quicklinks.cs Release.cs ReleaseInfo.cs Preferences.cs Theme.cs ThemeFonts.cs Panel.cs Cloud.cs LocalModel.cs ChatArt.cs Keybinds.cs Calendar.cs Agenda.cs SpotifySearch.cs Vault.cs LauncherSupport.cs Hestia.cs Bridge.cs tests\BridgeChecks.cs SearchIndex.cs AppWatch.cs SignIn.cs tests\Checks.cs || exit /b 1
tests\Checks.exe || exit /b 1
"%CSC%" %FLAGS% /out:tests\DictionaryChecks.exe WordLookup.cs tests\DictionaryChecks.cs || exit /b 1
tests\DictionaryChecks.exe || exit /b 1
"%CSC%" /nologo /out:tests\Routes.exe tests\Routes.cs || exit /b 1
tests\Routes.exe || exit /b 1
"%CSC%" %FLAGS% /out:tests\VerifyRelease.exe Release.cs ReleaseInfo.cs tests\VerifyRelease.cs || exit /b 1
"%CSC%" %FLAGS% /main:SetupChecks /out:tests\SetupChecks.exe *.cs tests\SetupChecks.cs || exit /b 1
tests\SetupChecks.exe || exit /b 1
exit /b 0
