@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /out:PilGostergesi.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll PilGostergesi.cs || exit /b 1
rem sembolleri ikonlar\kaynak\ PNGlerinden (yoksa sistem yazi tipinden) uret
if not exist ikonlar\mouse.png goto ikon
if not exist ikonlar\kulaklik.png goto ikon
if not exist ikonlar\kumanda.png goto ikon
if exist ikonlar\kaynak\*.png goto ikon
goto :eof
:ikon
(
  "%CSC%" /nologo /out:ikon-uret.exe /r:System.Drawing.dll ikon-uret.cs || exit /b 1
  .\ikon-uret.exe ikonlar
)
