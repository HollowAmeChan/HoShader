param(
    [Parameter(Mandatory=$true)][string]$Source,
    [Parameter(Mandatory=$true)][string]$Colors,
    [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference='Stop'
$lights=Get-Content -LiteralPath $Source -Raw|ConvertFrom-Json
$colorDoc=Get-Content -LiteralPath $Colors -Raw|ConvertFrom-Json
$sourceHash=(Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash
if($lights.schema -ne 'endfield-endmin-overview-lights-source-route-v1' -or $lights.lightCount -ne 12 -or $lights.lights.Count -ne 12){throw 'Unexpected original Overview light source.'}
if($colorDoc.sourceIdentitySha256 -ne $sourceHash -or $colorDoc.lights.Count -ne 12){throw 'Native color results do not belong to the same twelve source lamps.'}
$colorById=@{}
foreach($color in $colorDoc.lights){if($colorById.ContainsKey($color.lightPathId)){throw 'Duplicate source color identity.'};$colorById[$color.lightPathId]=$color}
function V3($v){if($v.Count -ne 3){throw 'Expected float3.'};return @{x=[float]$v[0];y=[float]$v[1];z=[float]$v[2]}}
function V4($v){if($v.Count -ne 4){throw 'Expected float4.'};return @{x=[float]$v[0];y=[float]$v[1];z=[float]$v[2];w=[float]$v[3]}}
$entries=@($lights.lights|ForEach-Object{
    $light=$_;$color=$colorById[$light.lightPathId]
    if($null -eq $color -or $color.name -ne $light.name){throw 'Missing or mismatched native color identity.'}
    if($light.nativeLightType -ne 0 -and $light.nativeLightType -ne 2){throw 'Unsupported original emitter kind.'}
    if($light.cullingSource.m_EnableOBBCullingBox -or $light.cullingSource.m_ShadowOnly -or $light.cullingSource.m_UseCullingDistance -or $light.NPR.type -lt 0 -or $light.NPR.type -gt 4){throw 'Unsupported original light feature; extend producer explicitly.'}
    $follow=0;$offset=@(0,0,0)
    if($light.follow.enabled){
        if($light.follow.targetScaleUsed){throw 'Scaled follower is unsupported by this recovered route.'}
        if($light.follow.followType -eq 0){$follow=1;$offset=$light.follow.positionOffsetWorld}
        elseif($light.follow.followType -eq 1){$follow=2;$offset=$light.follow.localPositionRotatedByTargetQuaternion}
        else{throw 'Unknown source follower mode.'}
    }
    # The angle producer is an explicitly recorded float32 formula replay, not
    # claimed native-libm bit parity. No shader/cache index is synthesized here.
    [float]$outer=[float][Math]::Cos([float]([float]($light.spotAngleDegrees/360.0)*[float][Math]::PI))
    [float]$inner=[float][Math]::Cos([float]([float]($light.innerSpotAngleDegrees/360.0)*[float][Math]::PI))
    [float]$inverseGap=if($light.nativeLightType -eq 0){[float](1.0/[float]($inner-$outer))}else{1}
    @{name=$light.name;sourceCab=$light.sourceAsset;
      referenceName=$light.follow.targetNodeName;referencePathId=$light.follow.targetSourceTransformPathId;
      parentEuler=(V3 $(if($follow -eq 2){$light.follow.localRotationEulerDegrees}else{@(0,0,0)}));
      settings=@{sourceId=$light.lightPathId;enabled=$true;kind=$(if($light.nativeLightType -eq 0){0}else{1});nprKind=[int]$light.NPR.type;
        priority=[int]$light.cullingSource.m_LightPriority;publishedRGB=(V3 $color.publishedRGBAtSourceSteadyAlpha1);
        range=[float]$light.range;falloffExponent=[float]$light.NPR.falloffExponent;specularMultiplier=[float]$light.sourceSpecularIntensity;
        npr=(V4 $light.NPR.packedFloat4AtSteadyGroupAlpha1);characterOnly=[bool]$light.NPR.characterOnly;
        cosineOuter=$outer;inverseCosineGap=$inverseGap;requiresShadow=($light.shadowSource.m_PlatformSpecificType.defaultParam -ne 0);
        shadowVisibilitySlice=[int]$light.index;follow=$follow;positionOffset=(V3 $offset);
        authoredSourcePosition=(V3 $light.sourceTransform.prefabRootRelativePosition);authoredSourceForward=(V3 $light.sourceTransform.authoredForwardPlusZ);
        parentRotationOffset=(V4 @(0,0,0,1))}}
})
@{schema='endfield-isolated-punctual-inputs-v1';source=[IO.Path]::GetFullPath($Source);sha256=$sourceHash;
  colorsSource=[IO.Path]::GetFullPath($Colors);colorsSha256=(Get-FileHash -LiteralPath $Colors -Algorithm SHA256).Hash;
  qualification='Source steady Overview group alpha 1, configured Linear intensity/color. Dynamic imported-animation followers, decoded full enumeration, native priority/distance sort. Native cluster/visibility not claimed.';
  entries=$entries}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $Destination -Encoding utf8
