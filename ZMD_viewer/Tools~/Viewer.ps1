[CmdletBinding()]
param(
    [ValidateSet('Open','Configure','Motions','BuildPlayer','Validate','CheckPlayer','CheckActors','CheckEffects','InspectorAudit','SkinningAudit','SyncMotionControllers','Capabilities')]
    [string]$Action='Open',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe',
    [string]$Output='',
    [ValidateSet('chr_0011_seraph','chr_0003_endminf')]
    [string]$Character='chr_0011_seraph'
    ,[ValidateSet('overview03','overview04')]
    [string]$Variant='overview04'
)
$ErrorActionPreference='Stop'
$package=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$repo=Split-Path $package -Parent
$project=Join-Path $repo 'Tests~\ZMD_viewer\UnityProject'
$shaderTools=Join-Path $repo 'ZMD_URP\Tools~\Preview.ps1'
if(!(Test-Path -LiteralPath $Unity)){throw "Unity6000.3.15f1 is required: $Unity"}
if(!(Test-Path -LiteralPath (Join-Path $project 'Packages\manifest.json'))){throw "The sole original project is missing: $project. This command never creates a copy."}
$running=Get-CimInstance Win32_Process -Filter "Name='Unity.exe' OR Name='EndfieldPreview.exe'" | Where-Object {
    $_.Name -eq 'EndfieldPreview.exe' -or ($_.CommandLine -notmatch '(?i)-adb2\b' -and $_.CommandLine -match [regex]::Escape($project))
}
if($running){throw "Save and close the sole viewer/Player before running $Action. PIDs: $($running.ProcessId -join ', ')"}
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
if(!$Output){$Output=Join-Path $project ('TestResults\Viewer-'+$Action+'-'+$stamp)}
$Output=[IO.Path]::GetFullPath($Output)

function Invoke-Editor([string]$Method,[string]$Log,[string[]]$ExtraArguments=@()){
    $arguments=@('-batchmode','-projectPath',('"'+$project+'"'),'-executeMethod',$Method,'-logFile',('"'+$Log+'"'))
    $arguments += $ExtraArguments
    $p=Start-Process -FilePath $Unity -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Unity method failed ($($p.ExitCode)); inspect $Log"}
}
function Sync-ValidationSources {
    foreach($folder in 'Runtime','Editor'){
        $source=Join-Path $package ('Tests~\'+$folder)
        $dest=if($folder -eq 'Editor'){Join-Path $project 'Assets\Editor'}else{Join-Path $project 'Assets'}
        if(Test-Path -LiteralPath $source){Get-ChildItem -LiteralPath $source -Filter *.cs -File | Copy-Item -Destination $dest -Force}
    }
}
if($Action -eq 'Open'){
    & $shaderTools -Action Open -Unity $Unity
    exit
}
if($Action -eq 'Configure'){
    Sync-ValidationSources
    Invoke-Editor 'HoShader.ZMD.Viewer.Editor.EndfieldViewerSetup.ConfigureBatch' ($Output+'.log')
    Write-Output (Join-Path $project 'TestResults\ViewerSetup\viewer-setup.json')
    exit
}
if($Action -eq 'Motions'){
    Invoke-Editor 'HoShader.ZMD.Viewer.Editor.EndfieldMotionImporter.ImportAll' ($Output+'.log')
    Write-Output (Join-Path $project 'TestResults\ViewerAnimations\motion-catalog.json')
    exit
}
if($Action -eq 'InspectorAudit'){
    Sync-ValidationSources
    Invoke-Editor 'HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerInspectorAudit.Run' ($Output+'.log')
    exit
}
if($Action -eq 'SkinningAudit'){
    Sync-ValidationSources
    if(Test-Path -LiteralPath $Output){throw "Use a fresh audit output directory: $Output"}
    $extra=@('-zmdPoseOutput',('"'+$Output+'"'),'-zmdPoseRepair','0')
    Invoke-Editor 'HoShader.ZMD.Viewer.Tests.Editor.EndfieldNativePoseChecks.RunAll' ($Output+'.log') $extra
    $summary=Join-Path $Output 'summary.json'
    if(!(Test-Path -LiteralPath $summary)){throw "Skinning audit summary is missing: $summary"}
    $result=Get-Content -LiteralPath $summary -Raw|ConvertFrom-Json
    if(@($result.actors).Count -ne 10 -or @($result.actors|Where-Object {$_.error -or !$_.formalSkinning.valid}).Count -gt 0){throw "Skinning audit failed; inspect $summary"}
    Write-Output "Animation/skinning audit passed: $summary"
    exit
}
if($Action -eq 'SyncMotionControllers'){
    Sync-ValidationSources
    $report=Join-Path $Output 'controller-sync.json'
    if(Test-Path -LiteralPath $Output){throw "Use a fresh controller-sync output directory: $Output"}
    $extra=@('-zmdControllerSyncOutput',('"'+$report+'"'))
    Invoke-Editor 'HoShader.ZMD.Viewer.Tests.Editor.EndfieldNativePoseChecks.SynchronizeAllControllers' ($Output+'.log') $extra
    if(!(Test-Path -LiteralPath $report)){throw "Controller-sync report is missing: $report"}
    $result=Get-Content -LiteralPath $report -Raw|ConvertFrom-Json
    if(!$result.passed -or @($result.actors).Count -ne 10){throw "Controller sync failed; inspect $report"}
    Write-Output "Animator controllers synchronized: $report"
    exit
}
if($Action -eq 'Capabilities'){
    & $shaderTools -Action Capabilities -Unity $Unity -CaptureOutput $Output
    exit
}
if($Action -in 'BuildPlayer','Validate'){
    Sync-ValidationSources
    & $shaderTools -Action Player -Unity $Unity
    if($Action -eq 'BuildPlayer'){exit}
}
if($Action -in 'Validate','CheckPlayer'){
    $exe=Join-Path $project 'TestResults\Player\EndfieldPreview.exe'
    if(!(Test-Path -LiteralPath $exe)){throw 'BuildPlayer first.'}
    if(Test-Path -LiteralPath $Output){throw 'Use a new verification output; preserve earlier evidence.'}
    New-Item -ItemType Directory -Path $Output | Out-Null
    $arguments=@('--zmd-viewer-check','--zmd-viewer-output',('"'+$Output+'"'),'-batchmode','-screen-fullscreen','0','-screen-width','1600','-screen-height','900','-logFile',('"'+(Join-Path $Output 'viewer-player.log')+'"'))
    $p=Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Viewer validation failed ($($p.ExitCode)): $(Join-Path $Output 'viewer-validation.json')"}
    $report=Get-Content -LiteralPath (Join-Path $Output 'viewer-validation.json') -Raw|ConvertFrom-Json
    if(!$report.passed -or $report.graphicsApiOverride -or !$report.allCapabilitiesCurrent){throw 'Viewer report invariants failed.'}
    Write-Output "Viewer Player passed: $Output"
}
if($Action -in 'Validate','CheckPlayer','CheckActors'){
    $exe=Join-Path $project 'TestResults\Player\EndfieldPreview.exe'
    if(!(Test-Path -LiteralPath $exe)){throw 'BuildPlayer first.'}
    $actorOutput=if($Action -eq 'CheckActors'){$Output}else{Join-Path $Output 'actors'}
    if(Test-Path -LiteralPath $actorOutput){throw 'Use a new actor verification output; preserve earlier evidence.'}
    New-Item -ItemType Directory -Path $actorOutput | Out-Null
    $arguments=@('--zmd-viewer-actors-check','--zmd-viewer-actors-output',('"'+$actorOutput+'"'),'-batchmode','-screen-fullscreen','0','-screen-width','1280','-screen-height','768','-logFile',('"'+(Join-Path $actorOutput 'actor-player.log')+'"'))
    $p=Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Actor Player validation failed ($($p.ExitCode)): $(Join-Path $actorOutput 'multi-actor-player.json')"}
    $report=Get-Content -LiteralPath (Join-Path $actorOutput 'multi-actor-player.json') -Raw|ConvertFrom-Json
    if(!$report.passed -or $report.graphicsApiOverride -or $report.api -ne 'Direct3D11' -or $report.characterCount -ne @($report.actors).Count){throw 'Actor Player report invariants failed.'}
    Write-Output "Multi-actor Player passed: $actorOutput"
}
if($Action -eq 'CheckEffects'){
    $exe=Join-Path $project 'TestResults\Player\EndfieldPreview.exe'
    if(!(Test-Path -LiteralPath $exe)){throw 'BuildPlayer first.'}
    if(Test-Path -LiteralPath $Output){throw 'Use a new effect verification output; preserve earlier evidence.'}
    New-Item -ItemType Directory -Path $Output | Out-Null
    $arguments=@('--zmd-viewer-effects-check','--zmd-viewer-effects-character',$Character,'--zmd-viewer-effects-variant',$Variant,'--zmd-viewer-effects-output',('"'+$Output+'"'),'-batchmode','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',('"'+(Join-Path $Output 'effect-player.log')+'"'))
    $p=Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -ne 0){throw "Effect Player validation failed ($($p.ExitCode)): $(Join-Path $Output 'effect-player.json')"}
    $report=Get-Content -LiteralPath (Join-Path $Output 'effect-player.json') -Raw|ConvertFrom-Json
    if(!$report.passed -or $report.characterId -ne $Character -or $report.apiOverride -or $report.api -ne 'Direct3D11' -or !$report.naturalPlayback){throw 'Effect Player report invariants failed.'}
    Write-Output "Effect Player passed: $Output"
}
