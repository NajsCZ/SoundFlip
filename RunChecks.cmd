@echo off
setlocal
cd /d "%~dp0"
call Build.cmd || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /out:Tests.exe /resource:Brand.png,Brand.png /r:System.Drawing.dll /r:System.Windows.Forms.dll Tests.cs Audio.cs Design.cs Support.cs Tray.cs || exit /b 1
Tests.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /out:DetectionTests.exe DetectionTests.cs Detection.cs || exit /b 1
DetectionTests.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /out:Preview.exe /resource:Brand.png,Brand.png /r:System.Drawing.dll Preview.cs Design.cs Audio.cs || exit /b 1
Preview.exe
