@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:SoundFlip.exe /win32icon:SoundFlip.ico /resource:SoundFlip.ico,SoundFlip.ico /resource:Brand.png,Brand.png /r:System.Drawing.dll /r:System.Windows.Forms.dll Audio.cs Detection.cs Design.cs HomeDesign.cs Support.cs Tray.cs Startup.cs SoundFlip.cs HomeUI.cs SharedUI.cs SharedSettings.cs SharedDesign.cs SharedSession.cs AutoShare.cs MicConsent.cs ReturnFilter.cs NativeMix.cs NativePump.cs SpeechDucking.cs SpeechDetector.cs NativeTools.cs NativeDefaults.cs Stability.cs ReportHistory.cs ReportDialog.cs ProcessAudio.cs Wasapi.cs GuestCapture.cs MirrorFormat.cs
if errorlevel 1 exit /b 1
if not exist "HeadsetControl.exe" if exist "..\HeadsetControl.exe" copy /y "..\HeadsetControl.exe" "HeadsetControl.exe" >nul
if not exist "HeadsetControl.exe" echo Build complete. See README.md for the required HeadsetControl 4.4.0 helper.
