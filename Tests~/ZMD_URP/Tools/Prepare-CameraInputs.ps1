param(
    [Parameter(Mandatory=$true)][string]$Source,
    [Parameter(Mandatory=$true)][string]$Destination
)
$ErrorActionPreference='Stop'
$sourcePath=(Resolve-Path -LiteralPath $Source).Path
$d=Get-Content -LiteralPath $sourcePath -Raw -Encoding utf8|ConvertFrom-Json
if($d.schema -ne 'endfield-endminf-source-overview-camera-v1' -or $d.characterId -ne 'chr_0003_endminf' -or
   $d.status -ne 'STATIC_SOURCE_ROUTE_CLOSED_DYNAMIC_PIPELINE_NOT_SAMPLED') {throw 'Unsupported original camera contract.'}
if($d.characterDisplayConfig.charInfoCameraGroup -ne 'CameraTracks/track_chr_0003_endmin' -or
   $d.characterDisplayConfig.charInfoLightGroup -ne 'AdditionalLights/light_chr_0003_endmin') {throw 'Camera/actor route mismatch.'}
foreach($report in $d.sourceReports){
    if(!(Test-Path -LiteralPath $report.path) -or (Get-FileHash -LiteralPath $report.path -Algorithm SHA256).Hash -ne $report.sha256){throw "Camera source report drift: $($report.path)"}
}
$lens=$d.overviewVirtualCamera.values.m_Lens
$composer=$d.composer.values
$dolly=$d.trackedDolly.values
if($lens.Dutch -ne 0 -or $lens.ModeOverride -ne 0 -or $lens.LensShift.x -ne 0 -or $lens.LensShift.y -ne 0 -or
   $composer.m_Enabled -ne 1 -or $composer.m_ScreenX -ne .5 -or $composer.m_ScreenY -ne .5 -or
   $composer.m_TrackedObjectOffset.x -ne 0 -or $composer.m_TrackedObjectOffset.y -ne 0 -or $composer.m_TrackedObjectOffset.z -ne 0 -or
   $composer.m_HorizontalDamping -ne 0 -or $composer.m_VerticalDamping -ne 0 -or $composer.m_LookaheadTime -ne 0 -or
   $composer.m_DeadZoneWidth -ne 0 -or $composer.m_DeadZoneHeight -ne 0 -or
   $dolly.m_Enabled -ne 1 -or $dolly.m_PathPosition -ne 1 -or $dolly.m_PositionUnits -ne 2){throw 'Camera requires an unimplemented dynamic/composition branch.'}
function Vector($values){
    if(@($values).Count -ne 3){throw 'Invalid source camera vector extent.'}
    foreach($v in $values){if([double]::IsNaN($v) -or [double]::IsInfinity($v)){throw 'Nonfinite source camera vector.'}}
    return [ordered]@{x=[double]$values[0];y=[double]$values[1];z=[double]$values[2]}
}
$f=$d.fovContract
if($f.referenceVerticalDegrees -ne $lens.FieldOfView -or $f.referenceAspect -ne $d.fitAspect.values.referenceAspect -or
   $f.nearClip -ne $lens.NearClipPlane -or $f.farClip -ne $lens.FarClipPlane -or
   $f.referenceVerticalDegrees -le 0 -or $f.maxVerticalDegreesFromLuaSceneConfig -le 0 -or $f.referenceAspect -le 0 -or
   $f.nearClip -le 0 -or $f.farClip -le $f.nearClip){throw 'Invalid or inconsistent source camera lens.'}
$position=Vector $d.settledDollyPositionRelativeToCharContainer
if(@($d.overviewIncomingPaths).Count -ne 8){throw 'Missing source Overview incoming paths.'}
foreach($path in $d.overviewIncomingPaths){
    $end=@($path.values.m_Waypoints)[-1].position
    if($end.x -ne $position.x -or $end.y -ne $position.y -or $end.z -ne $position.z){throw 'Source Overview path endpoint mismatch.'}
}
$out=[ordered]@{
    schema='endfield-isolated-source-camera-v1';source=$sourcePath;sha256=(Get-FileHash -LiteralPath $sourcePath -Algorithm SHA256).Hash
    qualification='Authored settled dolly endpoint and rest LookAtGroup; centered zero-damping Composer. Gyro is explicitly forced to zero as a preview override. No camera-track animation, transition, brain blend or live-input claim.'
    position=$position;lookAt=(Vector $d.restLookAtRelativeToCharContainer)
    verticalFov=[double]$f.referenceVerticalDegrees;referenceAspect=[double]$f.referenceAspect;maxVerticalFov=[double]$f.maxVerticalDegreesFromLuaSceneConfig
    nearClip=[double]$f.nearClip;farClip=[double]$f.farClip
    sourceCameraIdentity=($d.overviewVirtualCamera.sourceAsset+'/'+$d.overviewVirtualCamera.pathId)
    sourceLookAtIdentity=($d.lookAtTransformChain[0].sourceAsset+'/'+$d.lookAtTransformChain[0].pathId)
}
New-Item -ItemType Directory -Force -Path (Split-Path $Destination -Parent)|Out-Null
$out|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $Destination -Encoding utf8
