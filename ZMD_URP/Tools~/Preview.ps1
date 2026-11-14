param(
    [ValidateSet('Build','Open','Player','CheckPlayer','MaterialChecks')][string]$Action='Build',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe',
    [string]$Source='D:\BaiduNetdiskDownload\女管42和伊冯解包动画\ENDMINF',
    [string]$Project='',
    [string]$StageExport=''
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
if($Action -eq 'MaterialChecks'){
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Packages\manifest.json'))){throw 'Build the isolated Unity project first.'}
    $log=Join-Path $Project 'material-checks.log'
    $arguments=@('-batchmode','-projectPath',$Project,'-executeMethod','HoShader.ZMD.Tests.EndfieldMaterialChecks.Run','-disableBurstCompilation','-quit','-logFile',$log)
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
$defaultStageExport=Join-Path $tests 'StageExport'
if([string]::IsNullOrWhiteSpace($StageExport)){$StageExport=$defaultStageExport}
if(Test-Path -LiteralPath (Join-Path $StageExport 'EndfieldUIStage.fbx')){
    $stageDestination=[IO.Path]::GetFullPath((Join-Path $Project 'Assets\EndfieldLocal\MenuStage'))
    if(-not $stageDestination.StartsWith($projectAssets,[StringComparison]::OrdinalIgnoreCase)){
        throw "Stage destination escaped the isolated Unity project: $stageDestination"
    }
    if(Test-Path -LiteralPath $stageDestination){Remove-Item -LiteralPath $stageDestination -Recurse -Force}
    Copy-Item -LiteralPath $StageExport -Destination $stageDestination -Recurse
}
Copy-Item "$tests\Editor\*.cs" "$Project\Assets\Editor" -Force
Copy-Item "$tests\Runtime\*.cs" "$Project\Assets" -Force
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
