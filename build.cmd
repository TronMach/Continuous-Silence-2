@echo off
rem Builds Continuous Silence 2 with the C# compiler that ships with Windows (.NET Framework 4.8).
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"bin\Continuous Silence 2.exe" src\*.cs
