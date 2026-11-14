param(
    [Parameter(Mandatory=$true)][string]$Source,
    [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference='Stop'
$document=Get-Content -LiteralPath $Source -Raw|ConvertFrom-Json
if($document.schema -ne 'endfield-endmin-native-palette-source-rest-frames-v2' -or $document.rendererCount -ne 12){
    throw 'Unexpected original palette-rest evidence; review source identity before importing.'
}
$sourceNodes=@{}
function Add-SourceNode($node){
    $key=$node.cab+':'+$node.pathId
    if([string]::IsNullOrWhiteSpace($node.pathId) -or [string]::IsNullOrWhiteSpace($node.cab)){throw 'Missing source Transform identity.'}
    if($sourceNodes.ContainsKey($key)){
        $previous=$sourceNodes[$key]
        if($previous.path -ne $node.path -or (@($previous.nativeWorldColumnX)+@($previous.nativeWorldColumnY)+@($previous.nativeWorldColumnZ)+@($previous.nativeWorldPosition) -join ',') -ne (@($node.nativeWorldColumnX)+@($node.nativeWorldColumnY)+@($node.nativeWorldColumnZ)+@($node.nativeWorldPosition) -join ',')){
            throw "Conflicting original Transform identity: $key"
        }
    }
    $sourceNodes[$key]=$node
}
foreach($renderer in $document.renderers){
    foreach($node in $renderer.rootBoneSourceAncestry){Add-SourceNode $node}
    Add-SourceNode $renderer.rootBoneSource
}
foreach($special in $document.specialNodes){
    foreach($node in $special.ancestry){Add-SourceNode $node}
    Add-SourceNode $special.source
}
foreach($node in $document.transforms){Add-SourceNode $node}
function Column($values,$w){
    if($values.Count -ne 3){throw 'Expected an exact source vector.'}
    foreach($value in $values){if([float]::IsNaN($value) -or [float]::IsInfinity($value)){throw 'Nonfinite source frame.'}}
    return @{x=[float]$values[0];y=[float]$values[1];z=[float]$values[2];w=[float]$w}
}
$nodes=@($sourceNodes.Values|Sort-Object path|ForEach-Object{
    @{path=$_.path;pathId=$_.pathId;cab=$_.cab;
      columnX=(Column $_.nativeWorldColumnX 0);columnY=(Column $_.nativeWorldColumnY 0);
      columnZ=(Column $_.nativeWorldColumnZ 0);origin=(Column $_.nativeWorldPosition 1)}
})
$renderers=@($document.renderers|ForEach-Object{@{name=$_.name;cab=$_.cab;pathId=$_.rendererPathId;rootBoneCab=$_.rootBoneSource.cab;rootBonePathId=$_.rootBoneSource.pathId}})
if(@($renderers|Select-Object -ExpandProperty name -Unique).Count -ne 12 -or @($renderers|ForEach-Object{$_.cab+':'+$_.pathId}|Select-Object -Unique).Count -ne 12){throw 'Original renderer identity must be one-to-one.'}
@{schema='endfield-isolated-skinning-frames-v1';source=[IO.Path]::GetFullPath($Source);
  sha256=(Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash;
  qualification='Serialized authored rest only. Native UnityPlayer producer separately proves rootBone.localToWorld header; not a captured animated frame.';
  nodes=$nodes;renderers=$renderers}|ConvertTo-Json -Depth 7|Set-Content -LiteralPath $Destination -Encoding utf8
