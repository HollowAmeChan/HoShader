param(
    [ValidateSet('Build','Open','Player','CheckPlayer','MaterialChecks','Reference')][string]$Action='Build',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe',
    [string]$Source='D:\BaiduNetdiskDownload\女管42和伊冯解包动画\ENDMINF',
    [string]$Project='',
    [string]$StageExport='',
    [string]$OriginalAssets='D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\models\endminf_uimodel_original',
    [string]$OriginalModel='',
    [string]$IlluminationSource='D:\ZMD_unpack\work\cp_palette_recovery\endmin_overview_source_profile.json',
    [string]$CharacterCubemapSource='D:\ZMD_unpack\work\cp_palette_recovery\charmax_cubemap',
    [string]$ReferenceDirectory='D:\Unity_Fork\解包\FractalMiner_tmp\Assets\Project\EndField\HGRP'
)
$ErrorActionPreference='Stop'
$package=Split-Path $PSScriptRoot -Parent
$repository=Split-Path $package -Parent
$tests=Join-Path $repository 'Tests~\ZMD_URP'
if([string]::IsNullOrWhiteSpace($Project)){$Project=Join-Path $tests 'UnityProject'}
if(!(Test-Path -LiteralPath $Unity)){throw "Unity executable not found: $Unity"}
if($Action -eq 'CheckPlayer'){
    $exe=Join-Path $Project 'TestResults\Player\EndfieldPreview.exe'
    if(!(Test-Path -LiteralPath $exe)){throw 'Build the Player action first.'}
    $process=Start-Process -FilePath $exe -ArgumentList @('--endfield-check','-force-d3d11','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',(Join-Path $Project 'player-check.log')) -WorkingDirectory $Project -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Player validation failed: $($process.ExitCode)"}
    exit
}
if($Action -eq 'Open'){
    Start-Process -FilePath $Unity -ArgumentList @('-projectPath',$Project,'-scene','Assets/EndfieldPreview/EndministratorPreview.unity')
    exit
}
if($Action -eq 'Reference'){
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Assets\EndfieldPreview\EndministratorPreview.unity'))){throw 'Build the isolated preview first.'}
    $referenceDestination=Join-Path $Project 'Assets\EndfieldReference'
    New-Item -ItemType Directory -Force -Path $referenceDestination | Out-Null
    foreach($name in @('HGRP_CharacterNPR_Fix.shader','HGRP_CharacterNPR_Skin_Fix.shader','HGRP_CharacterNPR_Hair_Fix.shader','HGRP_CharacterNPR_Eye_Fix.shader','CustomAOSample.hlsl')){
        $referenceFile=Join-Path $ReferenceDirectory $name
        if(!(Test-Path -LiteralPath $referenceFile)){throw "Missing local reference: $referenceFile"}
        Copy-Item -LiteralPath $referenceFile -Destination (Join-Path $referenceDestination $name) -Force
    }
    Copy-Item "$tests\Editor\*.cs" "$Project\Assets\Editor" -Force
    $log=Join-Path $Project 'reference-comparison.log'
    $process=Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-projectPath',$Project,'-executeMethod','HoShader.ZMD.Tests.EndfieldReferenceCapture.Run','-logFile',$log) -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Reference comparison failed ($($process.ExitCode)); inspect $log"}
    Write-Output "Finished Reference. Captures: $(Join-Path $Project 'TestResults\ReferenceComparison')"
    exit
}
if($Action -eq 'MaterialChecks'){
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Packages\manifest.json'))){throw 'Build the isolated Unity project first.'}
    $log=Join-Path $Project 'material-checks.log'
    Copy-Item "$tests\Editor\*.cs" "$Project\Assets\Editor" -Force
    # EndfieldMaterialChecks advances through GPU frames from EditorApplication.update;
    # -quit would terminate batchmode before the queued checks finish.
    $arguments=@('-batchmode','-projectPath',$Project,'-executeMethod','HoShader.ZMD.Tests.EndfieldMaterialChecks.Run','-disableBurstCompilation','-logFile',$log)
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Unity material checks failed ($($process.ExitCode)); inspect $log"}
    Write-Output "Finished MaterialChecks. Report: $(Join-Path $Project 'TestResults\MaterialChecks\material-checks.json')"
    exit
}
if(!(Test-Path -LiteralPath $Source)){throw "Local source model folder not found: $Source"}
$Project=[IO.Path]::GetFullPath($Project)
$projectAssets=[IO.Path]::GetFullPath((Join-Path $Project 'Assets'))
if(-not $projectAssets.StartsWith($Project,[StringComparison]::OrdinalIgnoreCase)){
    throw "Project path is invalid: $Project"
}
New-Item -ItemType Directory -Force -Path "$Project\Assets\Editor","$Project\Packages","$Project\ProjectSettings","$Project\Assets\EndfieldLocal" | Out-Null
if(!(Test-Path -LiteralPath "$Project\Assets\EndfieldLocal\ENDMINF\endminf.fbx")){
    Copy-Item -LiteralPath $Source -Destination "$Project\Assets\EndfieldLocal\ENDMINF" -Recurse
}
if(-not [string]::IsNullOrWhiteSpace($OriginalAssets)){
    $inputs=Join-Path $OriginalAssets 'unity_material_inputs.json'
    $settings=Join-Path $OriginalAssets 'unity_resource_settings.json'
    if(!(Test-Path -LiteralPath $inputs) -or !(Test-Path -LiteralPath $settings)){
        throw "Original material inputs/settings missing in $OriginalAssets. Pass -OriginalAssets '' to explicitly retain the legacy study."
    }
    $originalDestination=Join-Path $Project 'Assets\EndfieldLocal\Original'
    New-Item -ItemType Directory -Force -Path (Join-Path $originalDestination 'Textures') | Out-Null
    Copy-Item -LiteralPath $inputs,$settings -Destination $originalDestination -Force
    $payloadManifest=Join-Path $OriginalAssets 'unity_texture_payloads.json'
    if(Test-Path -LiteralPath $payloadManifest){
        Copy-Item -LiteralPath $payloadManifest -Destination $originalDestination -Force
        $rawDestination=Join-Path $originalDestination 'RawTextures'
        New-Item -ItemType Directory -Force -Path $rawDestination | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $OriginalAssets 'RawTextures') -Filter '*.bytes' -File | ForEach-Object{
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $rawDestination $_.Name) -Force
        }
    }
    elseif(Test-Path -LiteralPath (Join-Path $originalDestination 'unity_texture_payloads.json')){
        # An explicitly selected source must never inherit a different source's payload manifest.
        Remove-Item -LiteralPath (Join-Path $originalDestination 'unity_texture_payloads.json') -Force
    }
    $models=if([string]::IsNullOrWhiteSpace($OriginalModel)) {@(Get-ChildItem -LiteralPath $OriginalAssets -Filter '*.fbx' -File)}
        else {@(Get-Item -LiteralPath $OriginalModel)}
    if($models.Count -eq 1){Copy-Item -LiteralPath $models[0].FullName -Destination (Join-Path $originalDestination 'endminf.fbx') -Force}
    else{throw "Expected exactly one original model; found $($models.Count) FBX files in $OriginalAssets"}
    [ordered]@{source=$models[0].FullName;sha256=(Get-FileHash -LiteralPath $models[0].FullName -Algorithm SHA256).Hash;length=$models[0].Length}|ConvertTo-Json|Set-Content -Encoding utf8 (Join-Path $originalDestination 'model-provenance.json')
    Get-ChildItem -LiteralPath $OriginalAssets -Filter '*.png' -File | ForEach-Object{
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $originalDestination 'Textures') -Force
    }
    Write-Output "Original HGRP material/texture evidence: $OriginalAssets"
    'Original'|Set-Content -Encoding utf8 (Join-Path $Project 'ProjectSettings\EndfieldSourceMode.txt')
}
else{'Legacy'|Set-Content -Encoding utf8 (Join-Path $Project 'ProjectSettings\EndfieldSourceMode.txt')}
$defaultStageExport=Join-Path $tests 'StageExport'
if([string]::IsNullOrWhiteSpace($StageExport)){$StageExport=$defaultStageExport}
$stageFile=Join-Path $StageExport 'EndfieldUIStage.fbx'
if(!(Test-Path -LiteralPath $stageFile)){
    throw "Endfield menu stage export not found: $stageFile. Export the supplied Blender stage with Tests~/ZMD_URP/Tools/export_xiyang_stage_blend.py or pass -StageExport."
}
if(Test-Path -LiteralPath $stageFile){
    $stageDestination=[IO.Path]::GetFullPath((Join-Path $Project 'Assets\EndfieldLocal\MenuStage'))
    if(-not $stageDestination.StartsWith($projectAssets,[StringComparison]::OrdinalIgnoreCase)){
        throw "Stage destination escaped the isolated Unity project: $stageDestination"
    }
    if(Test-Path -LiteralPath $stageDestination){Remove-Item -LiteralPath $stageDestination -Recurse -Force}
    Copy-Item -LiteralPath $StageExport -Destination $stageDestination -Recurse
}
Copy-Item "$tests\Editor\*.cs" "$Project\Assets\Editor" -Force
Copy-Item "$tests\Runtime\*.cs" "$Project\Assets" -Force
if(-not [string]::IsNullOrWhiteSpace($IlluminationSource)){
    & "$tests\Tools\Prepare-IlluminationInputs.ps1" -Source $IlluminationSource -Destination "$Project\ProjectSettings\EndfieldIlluminationInputs.json"
    if(-not [string]::IsNullOrWhiteSpace($CharacterCubemapSource)){
        $cubeDestination=Join-Path $Project 'Assets\EndfieldLocal\CharInfoCubemap'
        New-Item -ItemType Directory -Force -Path $cubeDestination|Out-Null
        Copy-Item -LiteralPath (Join-Path $CharacterCubemapSource 'cubemap_payloads.json') -Destination $cubeDestination -Force
        Get-ChildItem -LiteralPath $CharacterCubemapSource -Filter '*.bytes' -File|ForEach-Object{Copy-Item -LiteralPath $_.FullName -Destination $cubeDestination -Force}
    }
}
elseif(Test-Path -LiteralPath "$Project\ProjectSettings\EndfieldIlluminationInputs.json"){
    Remove-Item -LiteralPath "$Project\ProjectSettings\EndfieldIlluminationInputs.json" -Force
}
New-Item -ItemType Directory -Force -Path "$Project\Assets\Shaders" | Out-Null
Copy-Item "$tests\Shaders\*.shader" "$Project\Assets\Shaders" -Force
$dependencies=[ordered]@{
    'com.hoshader.zmd-urp'=('file:'+($package -replace '\\','/'))
    'com.unity.render-pipelines.universal'='17.3.0'
    'com.unity.modules.animation'='1.0.0'
    'com.unity.modules.imageconversion'='1.0.0'
    'com.unity.modules.imgui'='1.0.0'
    'com.unity.modules.jsonserialize'='1.0.0'
    'com.unity.modules.physics'='1.0.0'
    'com.unity.modules.ui'='1.0.0'
    'com.unity.modules.uielements'='1.0.0'
}
@{dependencies=$dependencies}|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 "$Project\Packages\manifest.json"
if(!(Test-Path "$Project\ProjectSettings\ProjectVersion.txt")){'m_EditorVersion: 6000.3.15f1'|Set-Content -Encoding utf8 "$Project\ProjectSettings\ProjectVersion.txt"}
$method=if($Action -eq 'Player'){'HoShader.ZMD.Tests.EndfieldPlayerBuild.Build'}else{'HoShader.ZMD.Tests.EndfieldPreviewBuilder.Build'}
$log=Join-Path $Project ('endfield-'+$Action.ToLower()+'.log')
$arguments=@('-batchmode','-projectPath',$Project,'-executeMethod',$method,'-logFile',$log)
if($Action -eq 'Player'){$arguments+='-quit'}
$process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if($process.ExitCode -ne 0){throw "Unity failed ($($process.ExitCode)); inspect $log"}
Write-Output "Finished $Action. Project: $Project. Log: $log"
