@echo off
setlocal
cd /d "%~dp0"
if not defined RHINO9 if exist "%ProgramFiles%\Rhino 9\Plug-ins\Grasshopper2\net48\Grasshopper2.dll" set "RHINO9=%ProgramFiles%\Rhino 9"
if not defined RHINO9 set "RHINO9=G:\Program Files\Rhino 9"
if not defined CSC set "CSC=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
set "GH=%RHINO9%\Plug-ins\Grasshopper2\net48"
if not exist bin mkdir bin
set "FACADE=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades\netstandard.dll"
if not exist "%GH%\Grasshopper2.dll" (
 echo Set RHINO9 to your Rhino 9 folder with Grasshopper 2.
 exit /b 1
)
if not exist "%CSC%" (
 echo Set CSC to the path of Visual Studio's Roslyn csc.exe.
 exit /b 1
)
if not exist "%FACADE%" set "FACADE=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\netstandard.dll"
if not defined WS_FACADES if exist "%FACADE%" set WS_FACADES=/r:"%FACADE%"
"%CSC%" /nologo /target:library /deterministic+ /out:bin\WireSensei-GH2.rhp /r:"%GH%\Grasshopper2.dll" /r:"%GH%\GrasshopperIO.dll" /r:"%RHINO9%\System\RhinoCommon.dll" /r:"%RHINO9%\System\Eto.dll" /resource:"%~dp0branding\App.ico",WireSensei.Branding.App.ico /resource:"%~dp0branding\Symbol-96.png",WireSensei.Branding.Symbol.png /resource:"%~dp0branding\Full-720.png",WireSensei.Branding.Full.png %WS_FACADES% Core\*.cs GH2\*.cs || exit /b 1
echo Built bin\WireSensei-GH2.rhp
