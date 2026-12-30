@echo off
setlocal
cd /d "%~dp0"
if not exist "LunarArena.exe" (
  echo Missing LunarArena.exe. Extract the entire archive into one folder.
  pause
  exit /b 1
)
if "%~1"=="2" (
  set "count=2"
  goto launch
)
echo Lunar Arena - Test LAN play on one PC
echo Host a room in the first window.
echo In the other windows, use Direct connection to 127.0.0.1 on port 7777.
choice /C 12345678 /N /M "How many windows? [1-8] "
set "count=%errorlevel%"
if %count% GTR 8 exit /b 1
if %count% LSS 1 exit /b 1
:launch
for /L %%i in (1,1,%count%) do (
  start "" "%~dp0LunarArena.exe" -lanWindow -lanPlayer%%i -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "%TEMP%\LunarArena-%%i.log"
)
endlocal
