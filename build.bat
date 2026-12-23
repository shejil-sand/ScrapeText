@echo off
rem Builds ScrapeText.exe with the C# compiler that ships with Windows (.NET Framework 4.8).
rem Nothing needs to be installed. Close a running ScrapeText (tray icon > Exit) before rebuilding.
setlocal
cd /d "%~dp0"

set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
set "GAC=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL"
set "WINMD=%WINDIR%\System32\WinMetadata"

if not exist app.ico (
    powershell -NoProfile -ExecutionPolicy Bypass -File make-icon.ps1 || exit /b 1
)

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /platform:anycpu /out:ScrapeText.exe ^
  /win32icon:app.ico /win32manifest:app.manifest /resource:app.ico,app.ico ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:"%FW%\System.Runtime.WindowsRuntime.dll" ^
  /r:"%GAC%\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll" ^
  /r:"%WINMD%\Windows.Foundation.winmd" ^
  /r:"%WINMD%\Windows.Globalization.winmd" ^
  /r:"%WINMD%\Windows.Graphics.winmd" ^
  /r:"%WINMD%\Windows.Media.winmd" ^
  /r:"%WINMD%\Windows.Storage.winmd" ^
  src\*.cs
if errorlevel 1 exit /b 1

echo Built ScrapeText.exe
