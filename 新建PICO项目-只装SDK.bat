@echo off
chcp 65001 >nul
title New PICO Project - SDK only
color 0B
echo.
echo  ==========================================================
echo    New PICO Project  -  SDK only
echo    (PICO SDK + Live Preview + MCP)
echo  ==========================================================
echo.
echo      1. Close Unity first.
echo      2. Drag your Unity project FOLDER onto this file.
echo         (the folder containing Assets / Packages / ProjectSettings)
echo.
echo      Or just press Enter below and type the path.
echo.

set "P=%~1"
if not defined P set /p "P=Project path: "
if not defined P (
    echo.
    echo  Cancelled.
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "D:\PICO_Kit\PicoProjectInit.ps1" -ProjectPath "%P%"

echo.
echo  ----------------------------------------------------------
pause
