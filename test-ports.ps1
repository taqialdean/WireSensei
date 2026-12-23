# Inspect declared socket types only. Do not construct components or start Rhino.
$ErrorActionPreference='Stop'
$rhino=if($env:RHINO8){$env:RHINO8}elseif(Test-Path 'G:\Program Files\Rhino 8'){'G:\Program Files\Rhino 8'}else{"$env:ProgramFiles\Rhino 8"}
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
Assert-PortFit Boolean Integer 2
Assert-PortFit Number Integer 0
Assert-PortFit Circle GenericObject 1
Assert-PortFit GenericObject Curve 0
Assert-PortFit Surface Brep 2
Assert-PortFit Brep Surface 2
Assert-PortFit Mesh Mesh 3
Assert-PortFit Plane Plane 3
Assert-PortFit Plane Mesh 0
Assert-PortFit Mesh Plane 0
Assert-PortFit Colour OGLShader 2
Assert-PortFit OGLShader Colour 0
Assert-PortFit Mesh Surface 0
Assert-PortFit Rectangle Surface 0
$role=$plugin.GetType('WireSensei.Listener',$true).GetMethod('Role',[Reflection.BindingFlags]'Static,NonPublic')
foreach($name in 'Mesh','Plane','Surface','Brep','Rectangle','Shader'){
    $expected=if($name -eq 'Shader'){'OGLShader'}else{$name}
    $inferred=$role.Invoke($null,@($name,'Generic Data',(Get-PortDataType 'GenericObject')))
    if($inferred -ne (Get-PortDataType $expected)){throw "Incorrect fallback for $name"}
    if($role.Invoke($null,@($name,'Generic Data',(Get-PortDataType 'Number'))) -ne (Get-PortDataType 'Number')){throw "Label overrode numeric type"}
}
Write-Output 'Loose role inference and concrete type precedence passed'
