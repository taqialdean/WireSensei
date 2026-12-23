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
"%CSC%" /nologo /target:exe /out:bin\FocusSmoke.exe /r:"%GH%\Grasshopper.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll Search.cs SocketSuggestions.cs Preferences.cs Palette.cs tests\FocusSmoke.cs || exit /b 1
bin\FocusSmoke.exe


