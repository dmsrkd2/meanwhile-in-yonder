@echo off
rem Rebuilds Meanwhile.exe with the C# compiler that ships with Windows.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
"%FW%\csc.exe" /nologo /optimize+ /target:winexe /win32icon:src\Win\app.ico /r:"%FW%\Accessibility.dll" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:Meanwhile.exe src\Core\*.cs src\Win\*.cs
pause
