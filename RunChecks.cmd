@echo off
setlocal
cd /d "%~dp0"
call Build.cmd || exit /b 1
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /platform:x64 /out:CompatibilityTests.exe CompatibilityTests.cs || exit /b 1
CompatibilityTests.exe SoundFlip.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /out:Tests.exe /resource:Brand.png,Brand.png /r:System.Drawing.dll /r:System.Windows.Forms.dll Tests.cs Audio.cs Detection.cs Design.cs HomeDesign.cs Support.cs Tray.cs SharedSettings.cs SharedDesign.cs SharedSession.cs AutoShare.cs MicConsent.cs ReturnFilter.cs NativeMix.cs NativePump.cs SpeechDucking.cs SpeechDetector.cs NativeTools.cs NativeDefaults.cs Stability.cs ReportHistory.cs ReportDialog.cs ProcessAudio.cs Wasapi.cs GuestCapture.cs MirrorFormat.cs NativeDefaultsTests.cs AutoShareTests.cs StabilityTests.cs MicConsentTests.cs ReturnFilterTests.cs NativeToolsTests.cs NativeMixTests.cs NativePumpTests.cs SpeechDuckingTests.cs GuestCaptureTests.cs MirrorFormatTests.cs SharedSettingsTests.cs || exit /b 1
Tests.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /out:DetectionTests.exe DetectionTests.cs Detection.cs || exit /b 1
DetectionTests.exe || exit /b 1
"%CSC%" /nologo /codepage:65001 /out:Preview.exe /resource:Brand.png,Brand.png /r:System.Drawing.dll Preview.cs Design.cs HomeDesign.cs Audio.cs Detection.cs SharedSettings.cs SharedDesign.cs || exit /b 1
Preview.exe
