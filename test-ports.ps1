# Inspect declared socket types only. Do not construct components or start Rhino.
$ErrorActionPreference='Stop'
$rhino=if($env:RHINO9){$env:RHINO9}elseif(Test-Path 'G:\Program Files\Rhino 9'){'G:\Program Files\Rhino 9'}else{"$env:ProgramFiles\Rhino 9"}
$gh="$rhino\Plug-ins\Grasshopper"
foreach($dll in "$rhino\System\RhinoCommon.dll","$gh\GH_IO.dll"){
    [void][Reflection.Assembly]::LoadFrom($dll)
}
$grasshopper=[Reflection.Assembly]::LoadFrom("$gh\Grasshopper.dll")
$plugin=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\WireSensei.gha")
$fit=$plugin.GetType('WireSensei.Listener',$true).GetMethod('Fit',[Reflection.BindingFlags]'Static,NonPublic')
function Get-PortDataType([string]$name){
    $t=$grasshopper.GetType("Grasshopper.Kernel.Parameters.Param_$name",$true)
    while($t -and !($t.IsGenericType -and $t.Name -eq 'GH_Param`1')){$t=$t.BaseType}
    if(!$t){throw "Missing parameter base for $name"}
    return $t.GetGenericArguments()[0]
}
function Assert-PortFit($outputName,$inputName,$expected){
    $from=Get-PortDataType $outputName
    $to=Get-PortDataType $inputName
    $actual=$fit.Invoke($null,@($from,$to))
    if($actual -ne $expected){throw "$from to $to scored $actual, expected $expected"}
    Write-Output "$outputName to $inputName passed ($actual)"
}
foreach($primitive in 'Circle','Arc','Rectangle','Line'){
    Assert-PortFit $primitive Curve 2
    Assert-PortFit Curve $primitive 0
}
Assert-PortFit Circle Circle 3
Assert-PortFit Circle Geometry 1
Assert-PortFit Curve Geometry 1
Assert-PortFit Circle Surface 0
Assert-PortFit Circle Number 0
Assert-PortFit Number Geometry 0
Assert-PortFit Integer Number 2
Assert-PortFit Number Integer 0
Assert-PortFit Circle GenericObject 1
Assert-PortFit GenericObject Curve 0
