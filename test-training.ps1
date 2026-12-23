$ErrorActionPreference='Stop'
$rhino=if($env:RHINO8){$env:RHINO8}elseif(Test-Path 'G:\Program Files\Rhino 8'){'G:\Program Files\Rhino 8'}else{"$env:ProgramFiles\Rhino 8"}
[void][Reflection.Assembly]::LoadFrom("$rhino\Plug-ins\Grasshopper\GH_IO.dll")
$ws=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\WireSensei.gha")
$type=$ws.GetType("WireSensei.Training",$true)
$read=$type.GetMethod('Read',[Reflection.BindingFlags]'Static,NonPublic')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$folder=Join-Path $PSScriptRoot 'bin\test-archives'
[void][IO.Directory]::CreateDirectory($folder)
$from=[guid]::NewGuid()
$to=[guid]::NewGuid()
$paramA=[guid]::NewGuid()
$paramB=[guid]::NewGuid()
foreach($format in 'gh','ghx'){
    $a=[GH_IO.Serialization.GH_Archive]::new()
    $a.CreateNewRoot($true)
    $def=$a.CreateTopLevelNode('Definition')
    $def.CreateChunk('DocumentHeader').SetGuid('DocumentID',[guid]::NewGuid())
    $objects=$def.CreateChunk('DefinitionObjects')
    foreach($i in 0,1){
        $socket=[guid]::NewGuid()
        $src=$objects.CreateChunk('Object',2*$i)
        $src.SetGuid('GUID',$from)
        $dst=$objects.CreateChunk('Object',2*$i+1)
        $dst.SetGuid('GUID',$to)
        $s=$src.CreateChunk('Container')
        $d=$dst.CreateChunk('Container')
        if($format -eq 'gh'){
            $s.CreateChunk('param_output',2).SetGuid('InstanceGuid',$socket)
            $d.CreateChunk('param_input',1).SetGuid('Source',0,$socket)
        }else{
            $s.CreateChunk('ParameterData').CreateChunk('OutputParam',2).SetGuid('InstanceGuid',$socket)
            $d.CreateChunk('ParameterData').CreateChunk('InputParam',1).SetGuid('Source',0,$socket)
        }
    }
    $src=$objects.CreateChunk('Object',4)
    $src.SetGuid('GUID',$paramA)
    $wire=[guid]::NewGuid()
    $src.CreateChunk('Container').SetGuid('InstanceGuid',$wire)
    $dst=$objects.CreateChunk('Object',5)
    $dst.SetGuid('GUID',$paramB)
    $standalone=$dst.CreateChunk('Container')
    $standalone.SetGuid('InstanceGuid',[guid]::NewGuid())
    $standalone.SetGuid('Source',0,$wire)
    if($format -eq 'gh'){[IO.File]::WriteAllBytes("$folder\example.gh",$a.Serialize_Binary())}
    else{[IO.File]::WriteAllText("$folder\example.ghx",$a.Serialize_Xml())}
}
$batch=[object[]]::new(1)
$batch[0]=[string[]]@("$folder\example.gh","$folder\example.gh","$folder\example.ghx","$folder\missing.gh")
$result=$read.Invoke($null,$batch)
$rules=$type.GetMethod('Summarize',$flags).Invoke($result,$null)
if($rules.Count -ne 4 -or $type.GetField('Skipped',$flags).GetValue($result) -ne 1 -or
    $type.GetField('Duplicates',$flags).GetValue($result) -ne 1){throw "Unexpected file counts"}
foreach($rule in $rules){
    if($rule.Files -ne 2){throw 'Duplicate votes'}
    if($rule.Port -eq 0){
        if($rule.Reverse){
            if($rule.Owner -ne $paramB -or $rule.Target -ne $paramA){throw 'Parameter reverse'}
        }elseif($rule.Owner -ne $paramA -or $rule.Target -ne $paramB){throw 'Parameter forward'}
        continue
    }
    if($rule.Reverse){
        if($rule.Owner -ne $to -or $rule.Port -ne 1 -or $rule.Target -ne $from){throw 'Reverse rule'}
    }elseif($rule.Owner -ne $from -or $rule.Port -ne 2 -or $rule.Target -ne $to){throw 'Forward rule'}
}
'Binary and XML training, both wire directions, duplicate votes and missing files passed'
