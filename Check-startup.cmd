@echo off
setlocal EnableExtensions DisableDelayedExpansion
echo SoundFlip 3.0.1 - Startup check
echo This check only reads local information. It does not start SoundFlip.
echo.
echo Files beside this check
if exist "%~dp0SoundFlip.exe" (echo   SoundFlip.exe       Found) else (echo   SoundFlip.exe       MISSING)
if exist "%~dp0HeadsetControl.exe" (echo   HeadsetControl.exe  Found) else (echo   HeadsetControl.exe  MISSING)
if not exist "%~dp0SoundFlip.exe" goto incomplete
if exist "%~dp0HeadsetControl.exe" goto process
:incomplete
echo Extract the complete Windows ZIP and open its main folder.
echo Keep both EXE files together. The Source folder is for developers.

:process
echo.
if not exist "%SystemRoot%\System32\tasklist.exe" goto unavailable
if not exist "%SystemRoot%\System32\findstr.exe" goto unavailable
"%SystemRoot%\System32\tasklist.exe" /FI "IMAGENAME eq SoundFlip.exe" /FO CSV /NH >nul 2>nul
if errorlevel 1 goto unavailable
"%SystemRoot%\System32\tasklist.exe" /FI "IMAGENAME eq SoundFlip.exe" /FO CSV /NH 2>nul | "%SystemRoot%\System32\findstr.exe" /I /L /C:"SoundFlip.exe" >nul 2>nul
if errorlevel 2 goto unavailable
if errorlevel 1 goto absent
echo SoundFlip.exe is running. It could be an older copy.
echo Look for its icon near the clock, including hidden icons.
goto logs
:absent
echo SoundFlip.exe is not running.
goto logs
:unavailable
echo Could not check whether SoundFlip.exe is running.

:logs
echo.
echo SoundFlip 3.0.1 startup log - check the time against your last launch.
set "entry="
if defined LOCALAPPDATA if exist "%LOCALAPPDATA%\G522Switch\Startup-3010.log" for %%F in ("%LOCALAPPDATA%\G522Switch\Startup-3010.log") do if not "%%~zF"=="0" (
  type "%LOCALAPPDATA%\G522Switch\Startup-3010.log" 2>nul
  if not errorlevel 1 set "entry=yes"
)
if defined TEMP if exist "%TEMP%\SoundFlip-Startup-3010.log" for %%F in ("%TEMP%\SoundFlip-Startup-3010.log") do if not "%%~zF"=="0" (
  echo.
  echo Backup startup log
  type "%TEMP%\SoundFlip-Startup-3010.log" 2>nul
  if not errorlevel 1 set "entry=yes"
)
if defined entry goto done
echo No startup entry found. SoundFlip may have stopped before logging,
echo or the log may be unavailable. This check cannot tell which.

:done
echo.
echo Take a screenshot of these results before closing this window.
echo Review it for private details before sharing it.
echo Press any key to close.
pause >nul
endlocal
