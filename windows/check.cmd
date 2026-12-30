@echo off
rem What GitHub runs for Windows: compiles both programs and runs every *.test.cjs here. A new .cs file goes in the lists below and in build.cmd.
setlocal
cd /d "%~dp0"
set "PATH=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319;%PATH%"
csc /nologo /target:winexe /codepage:65001 /lib:%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Core.dll /r:System.IO.Compression.dll /win32manifest:app.manifest /win32icon:MOV3D.ico /out:"%TEMP%\MOV3D-check.exe" App.cs Text.cs Theme.cs Engine.cs Preview.cs Objects.cs Jobs.cs People.cs Depth.cs Range.cs Manual.cs Project.cs Instance.cs Timeline.cs Shell.cs Side.cs Home.cs History.cs View.cs Scene.cs Surfaces.cs || exit /b 1
csc /nologo /target:winexe /codepage:65001 /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /win32icon:MOV3D.ico /out:"%TEMP%\MOV3D-Setup-check.exe" Setup.cs || exit /b 1
csc /nologo /target:winexe /codepage:65001 /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll /r:System.Core.dll /win32icon:MOV3D.ico /out:"%TEMP%\MOV3D-Uninstall-check.exe" Uninstall.cs || exit /b 1
rem The project file, a second start and the .mov3d type. Test builds keep their data away from the user's.
csc /nologo /target:exe /codepage:65001 /define:TEST /main:ProjectTest /lib:%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Core.dll /r:System.IO.Compression.dll /out:"%TEMP%\MOV3D-test-check.exe" App.cs Text.cs Theme.cs Engine.cs Preview.cs Objects.cs Jobs.cs People.cs Depth.cs Range.cs Manual.cs Project.cs Instance.cs Timeline.cs Shell.cs Side.cs Home.cs History.cs View.cs Scene.cs Surfaces.cs project.test.cs || exit /b 1
set "MOV3D_TEST_DATA=%TEMP%\MOV3D-check-data\MOV3D"
"%TEMP%\MOV3D-test-check.exe" "%TEMP%\MOV3D-Setup-check.exe" "%TEMP%\MOV3D-Uninstall-check.exe" || exit /b 1
node --test
