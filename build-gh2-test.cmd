@echo off
setlocal
cd /d "%~dp0"
call check-gh2.cmd || exit /b 1
if not defined RHINO9 if exist "%ProgramFiles%\Rhino 9\Plug-ins\Grasshopper2\net48\Grasshopper2.dll" set "RHINO9=%ProgramFiles%\Rhino 9"
if not defined RHINO9 set "RHINO9=G:\Program Files\Rhino 9"
if not defined CSC set "CSC=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
set "GH=%RHINO9%\Plug-ins\Grasshopper2\net48"
if not defined WS_FACADES set WS_FACADES=/r:"%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\netstandard.dll"
"%CSC%" /nologo /target:library /out:bin\WindowsGH2.dll /r:System.Windows.Forms.dll /r:"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" /r:"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" /r:"%GH%\Grasshopper2.dll" /r:"%GH%\GrasshopperIO.dll" /r:"%RHINO9%\System\RhinoCommon.dll" /r:"%RHINO9%\System\Eto.dll" %WS_FACADES% tests\WindowsGH2.cs || exit /b 1
copy /y tests\WindowsGH2.py bin\WindowsGH2.py >nul || exit /b 1
echo Run bin\WindowsGH2.py in a dedicated Rhino 9 test scheme after GH2 has opened.

