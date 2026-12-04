@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo No se encuentra csc.exe de .NET Framework 4.
  pause
  exit /b 1
)
taskkill /im Brillo.exe /f >nul 2>&1
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:Brillo.exe /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Brillo.cs
if errorlevel 1 (
  echo.
  echo ERROR al compilar.
  pause
  exit /b 1
)
echo Compilado: Brillo.exe
start "" "%~dp0Brillo.exe"
