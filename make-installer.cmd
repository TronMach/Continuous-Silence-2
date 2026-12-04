@echo off
rem Builds dist\ContinuousSilence2-Setup-<version>.exe and dist\app\Continuous Silence 2.exe.
rem Needs Inno Setup 6 (https://jrsoftware.org/isinfo.php).
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" set ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" set ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" (
  echo Inno Setup 6 was not found. Install it from https://jrsoftware.org/isinfo.php
  exit /b 1
)
if not exist dist\app mkdir dist\app
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:app.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:"dist\app\Continuous Silence 2.exe" src\*.cs || exit /b 1
"%ISCC%" /Q installer\ContinuousSilence2.iss || exit /b 1
echo Built:
dir /b dist\*.exe dist\app\*.exe
