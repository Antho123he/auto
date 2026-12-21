@echo off
title Gorilla Tag Animation Studio
echo ===================================================
echo   Starting Gorilla Tag Animation Studio Server...
echo ===================================================
echo.
cd /d "%~dp0AnimationStudio"
echo Opening http://localhost:5277 in your default browser...
start http://localhost:5277
dotnet run --launch-profile http
pause
