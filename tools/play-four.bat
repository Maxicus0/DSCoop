@echo off
setlocal
set "SBIE=%ProgramFiles%\Sandboxie-Plus\Start.exe"
set "BOXES=CoopTest CoopTest2 CoopTest3"
set "GAME=D:\SteamLibrary\steamapps\common\DUNGEON SLASHER"
if not "%~1"=="" set "GAME=%~1"

if not exist "%SBIE%" goto :nosandbox

set "STEAM="
for /f "tokens=2,*" %%a in ('reg query "HKCU\Software\Valve\Steam" /v SteamExe 2^>nul') do set "STEAM=%%b"
if not defined STEAM goto :nosteam
set "STEAM=%STEAM:/=\%"

set "APPID="
for %%f in ("%GAME%\..\..\appmanifest_*.acf") do findstr /m /i /c:"DUNGEON SLASHER" "%%f" >nul && for /f "tokens=2 delims=_" %%i in ("%%~nf") do set "APPID=%%i"
if not defined APPID goto :noapp

echo Starting the game on this PC...
start "" "%STEAM%" -applaunch %APPID%
for %%b in (%BOXES%) do (
    echo Starting the game in the box %%b...
    "%SBIE%" /box:%%b "%STEAM%" -applaunch %APPID%
)
exit /b 0

:nosandbox
echo Sandboxie-Plus was not found. Install it from https://sandboxie-plus.com
goto :fail
:nosteam
echo Steam was not found.
goto :fail
:noapp
echo The game was not found. Run: play-four.bat "path to the DUNGEON SLASHER folder"
:fail
pause
exit /b 1
