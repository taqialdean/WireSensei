$ErrorActionPreference="Stop"
$rhino=if($env:RHINO8){$env:RHINO8}elseif(Test-Path 'G:\Program Files\Rhino 8'){'G:\Program Files\Rhino 8'}else{"$env:ProgramFiles\Rhino 8"}
$compiler=if($env:CSC){$env:CSC}else{"${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"}
$gh="$rhino\Plug-ins\Grasshopper"
if(!(Test-Path bin)){New-Item -ItemType Directory bin | Out-Null}
& $compiler /nologo /target:library /out:bin\GroupSmoke.dll "/r:$gh\Grasshopper.dll" "/r:$gh\GH_IO.dll" "/r:$rhino\System\RhinoCommon.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll @(Get-ChildItem "$PSScriptRoot\Core\*.cs" | ForEach-Object { $_.FullName }) GH1\Preferences.cs GH1\GroupTemplate.cs tests\GroupSmoke.cs
if($LASTEXITCODE -ne 0){throw "Compilation failed"}
[void][Reflection.Assembly]::LoadFrom("$gh\GH_IO.dll")
[void][Reflection.Assembly]::LoadFrom("$rhino\System\RhinoCommon.dll")
[void][Reflection.Assembly]::LoadFrom("$gh\Grasshopper.dll")
$lib=[Reflection.Assembly]::LoadFrom("$gh\Components\SurfaceComponents.gha")
[void][Reflection.Assembly]::LoadFrom((Resolve-Path bin\GroupSmoke.dll).Path)
try{[GroupSmoke]::Run($lib.GetType('SurfaceComponents.SurfaceComponents.Component_LoftSurface',$true))}catch{Write-Output $_.Exception.ToString();exit 1}
