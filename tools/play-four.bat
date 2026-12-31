@echo off
setlocal
rem Keep this file in UTF-8, so that names in other alphabets arrive intact.
chcp 65001 >nul

rem Nicknames. Change the text after = (no quotation marks inside). Empty: use the config file.
set "NICK1=Maxicus"
set "NICK2=NotMaxicus"
set "NICK3=Player Three"
set "NICK4=Player Four"

set "SBIE=%ProgramFiles%\Sandboxie-Plus\Start.exe"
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

set "NAME1="
if defined NICK1 set "NAME1=-coopnick "%NICK1%""

echo Starting the game on this PC...
start "" "%STEAM%" -applaunch %APPID% %NAME1%
call :box CoopTest "%NICK2%"
call :box CoopTest2 "%NICK3%"
call :box CoopTest3 "%NICK4%"
exit /b 0

:box
set "NAME="
if not "%~2"=="" set "NAME=-coopnick "%~2""
echo Starting the game in the box %1...
"%SBIE%" /box:%1 "%STEAM%" -applaunch %APPID% %NAME%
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
