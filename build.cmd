@echo off
setlocal
cd /d "%~dp0"
if not defined RHINO8 set "RHINO8=G:\Program Files\Rhino 8"
if not exist "%RHINO8%\System\RhinoCommon.dll" set "RHINO8=%ProgramFiles%\Rhino 8"
set "GH=%RHINO8%\Plug-ins\Grasshopper"
if not exist "%GH%\Grasshopper.dll" (
 echo Set RHINO8 to your Rhino 8 folder.
 exit /b 1
)
if not defined CSC set "CSC=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
if not exist "%CSC%" (
 echo Set CSC to the path of Visual Studio's Roslyn csc.exe.
 exit /b 1
)
if not exist bin mkdir bin
"%CSC%" /nologo /resource:Presets.xml,WireSensei.Presets /target:exe /out:bin\Tests.exe /r:System.Drawing.dll Search.cs SocketSuggestions.cs Preferences.cs LearningProfile.cs Tests.cs || exit /b 1
bin\Tests.exe || exit /b 1
"%CSC%" /nologo /resource:Presets.xml,WireSensei.Presets /target:library /deterministic+ /optimize+ /out:bin\WireSensei.gha /r:"%GH%\Grasshopper.dll" /r:"%GH%\GH_IO.dll" /r:"%RHINO8%\System\RhinoCommon.dll" /r:"%RHINO8%\System\Eto.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll Search.cs SocketSuggestions.cs Preferences.cs Options.cs LearningMenu.cs LearningProfile.cs Training.cs GroupTemplate.cs Plugin.cs Palette.cs || exit /b 1
bin\Tests.exe --check-plugin bin\WireSensei.gha || exit /b 1
echo Built bin\WireSensei.gha



