@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize /win32icon:TimerFokus.ico /out:TimerFokus.exe Timer.cs
if errorlevel 1 (echo Gagal, cek pesan error di atas.) else (echo Selesai: TimerFokus.exe)
pause
