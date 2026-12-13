@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /main:Testler /out:testler.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll PilGostergesi.cs Testler.cs || exit /b 1
.\testler.exe
