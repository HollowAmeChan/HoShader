param(
    [Parameter(Mandatory=$true)][string]$Source,
    [Parameter(Mandatory=$true)][string]$Destination,
    [string]$SceneSource=''
)
$ErrorActionPreference='Stop'
$document=Get-Content -LiteralPath $Source -Raw|ConvertFrom-Json
if([string]::IsNullOrWhiteSpace($SceneSource)){$SceneSource=Join-Path (Split-Path $Source -Parent) 'charinfo_scene_globals.json'}
$scene=Get-Content -LiteralPath $SceneSource -Raw|ConvertFrom-Json
if($scene.schema -ne 'endfield-charinfo-scene-globals-static-v1' -or $scene.gameAssemblySha256 -ne $document.gameAssemblySha256){
    throw 'Scene globals do not match the source CP profile.'
}
if($document.gameAssemblySha256 -ne '66DA2B09485A86875DE1165F16847CB98446C90CD6D42637496DB59A20141BDD'){
    throw 'Unrecognized source profile build; review the producer contract before publication.'
}
$slots=@();$evidence=@()
for($slot=0;$slot -lt 17;$slot++){
    $vector=[ordered]@{}
    foreach($component in 'x','y','z','w'){
        $channel="CP$slot.$component"
        $entry=@($document.characterParams|Where-Object {$_.slot -eq $channel})
        if($entry.Count -ne 1){throw "Expected exactly one source entry for $channel"}
        $entry=$entry[0]
        # Missing values remain explicitly unresolved. Zero storage is never
        # promoted to SourceStatic; the runtime validates every used channel.
        $vector[$component]=if($null -eq $entry.staticStackCandidateValue){0.0}else{[float]$entry.staticStackCandidateValue}
        $status=switch($entry.status){'source'{1};'provisional'{2};'not_resolved'{0};default{throw "Unknown status for $channel"}}
        $origins=@($entry.sourceInputs.PSObject.Properties|ForEach-Object{"$($_.Name):$($_.Value.origin)"}) -join '; '
        $evidence+=@{channel=$channel;status=$status;source=$origins}
    }
    $slots+=@{value=$vector}
}
$result=[ordered]@{
    schema='endfield-isolated-illumination-inputs-v1'
    source=[IO.Path]::GetFullPath($Source)
    sha256=(Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash
    frameCaptured=$false
    slots=$slots
    evidence=$evidence
    cameraBias=@{x=[float]$document.cameraFollow.sourceOverviewBias[0];y=[float]$document.cameraFollow.sourceOverviewBias[1]}
    environment=@{x=[float]$scene.environmentGlobalParams0.value[0];y=[float]$scene.environmentGlobalParams0.value[1];z=[float]$scene.environmentGlobalParams0.value[2];w=[float]$scene.environmentGlobalParams0.value[3]}
    exposure=@{x=[float]$scene.exposureWithMiscParams.xyStaticSettledCandidate[0];y=[float]$scene.exposureWithMiscParams.xyStaticSettledCandidate[1];z=0.0;w=0.0}
    directionalCustomData1=@{x=[float]$scene.directionalLightCustomData1.value[0];y=[float]$scene.directionalLightCustomData1.value[1];z=[float]$scene.directionalLightCustomData1.value[2];w=[float]$scene.directionalLightCustomData1.value[3]}
    sceneSource=[IO.Path]::GetFullPath($SceneSource)
    sceneSha256=(Get-FileHash -LiteralPath $SceneSource -Algorithm SHA256).Hash
    sceneEvidence=($scene.scope+' Environment0: '+$scene.environmentGlobalParams0.status+'; Exposure: '+$scene.exposureWithMiscParams.status+'; CustomData1: '+$scene.directionalLightCustomData1.status+'. CP11 uses final preview camera. Unused native scene direction uses URP adapter. Screen R uses URP shadow; screen G neutral without original RG producer. Native palette identity and imported-coordinate binding are recorded separately in source-palette-bindings.json.')
}
$result|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $Destination -Encoding utf8
