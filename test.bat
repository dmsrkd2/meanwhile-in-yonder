@echo off
rem Runs the rules of the village without a desktop. "test.bat month" also lets thirty days pass.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
"%FW%\csc.exe" /nologo /optimize+ /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /out:Checks.exe src\Core\*.cs tests\*.cs || exit /b 1
if "%1"=="" (Checks.exe fast) else (Checks.exe %1)
