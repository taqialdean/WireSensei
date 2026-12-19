@echo off
setlocal
cd /d "%~dp0"
if not defined RHINO9 set "RHINO9=G:\Program Files\Rhino 9"
if not exist "%RHINO9%\System\RhinoCommon.dll" set "RHINO9=%ProgramFiles%\Rhino 9"
set "GH=%RHINO9%\Plug-ins\Grasshopper"
if not exist "%GH%\Grasshopper.dll" (
 echo Set RHINO9 to your Rhino 9 folder.
 exit /b 1
)
if not defined CSC set "CSC=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
if not exist "%CSC%" (
 echo Set CSC to the path of Visual Studio's Roslyn csc.exe.
 exit /b 1
)
if not exist bin mkdir bin
"%CSC%" /nologo /target:exe /out:bin\Tests.exe /r:System.Drawing.dll Search.cs SocketSuggestions.cs Preferences.cs LearningProfile.cs Tests.cs || exit /b 1
bin\Tests.exe || exit /b 1
"%CSC%" /nologo /target:library /optimize+ /out:bin\WireSensei.gha /r:"%GH%\Grasshopper.dll" /r:"%GH%\GH_IO.dll" /r:"%RHINO9%\System\RhinoCommon.dll" /r:"%RHINO9%\System\Eto.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll Search.cs SocketSuggestions.cs Preferences.cs Options.cs LearningMenu.cs LearningProfile.cs Training.cs GroupTemplate.cs Plugin.cs Palette.cs || exit /b 1
bin\Tests.exe --check-plugin bin\WireSensei.gha || exit /b 1
echo Built bin\WireSensei.gha



