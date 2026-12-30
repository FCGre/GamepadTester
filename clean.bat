@echo off
setlocal
set ROOT=%~dp0

echo Cleaning build & intermediate artifacts...
if exist "%ROOT%dist\fonts_gz" rmdir /s /q "%ROOT%dist\fonts_gz"
if exist "%ROOT%dist\sources.rsp" del /f /q "%ROOT%dist\sources.rsp"
if exist "%ROOT%obj" rmdir /s /q "%ROOT%obj"
if exist "%ROOT%bin" rmdir /s /q "%ROOT%bin"
if exist "%ROOT%dist\*.tmp" del /f /q "%ROOT%dist\*.tmp"
if exist "%ROOT%dist\*.bak" del /f /q "%ROOT%dist\*.bak"
if exist "%ROOT%dist\GamepadTester.pdb" del /f /q "%ROOT%dist\GamepadTester.pdb"

echo Clean completed.
exit /b 0
