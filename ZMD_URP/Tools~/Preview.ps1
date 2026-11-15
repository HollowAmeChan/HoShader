param(
    [ValidateSet('Build','Formal','Capabilities','Open','CapturedPreviewChecks','NativeDisplay','NativeDisplayChecks','NativeDisplayScreenChecks','NativeDisplayPlayChecks','Player','CheckPlayer','MaterialChecks','NativeBodyChecks','NativeMaterialChecks','NativePostChecks','NativePost352Checks','NativeBloomChecks','NativeBloomChainChecks','NativeBloomDisplayChecks','NativeBloomDisplayPlayChecks','NativeWallBloomPlayChecks','NativeDoFChecks','NativeDoF111Checks','NativeDoFNearChecks','NativeDoF114Checks','NativeDoFFarChecks','NativeDoFFullChainChecks','NativeDoFGraphChecks','NativeDoFFeatureChecks','NativeDoFNativeViewsChecks','NativeRoleShadowChecks','NativeMenuWallChecks','NativeMenuFloorChecks','NativeCapturedFloorChecks','NativeFloorCameraTransport','NativeFloorCameraBasis','NativeWallCameraBasis','NativeVisibilitySHChecks','NativeCapturedWallChecks','NativeWallSceneStudy','NativeWallBloomStudy','NativeStageImport','NativeStageChecks','Reference')][string]$Action='Build',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe',
    [string]$Source='D:\BaiduNetdiskDownload\女管42和伊冯解包动画\ENDMINF',
    [string]$Project='',
    [Alias('NativeMaterialManifest')][string]$NativeBodyManifest='',
    [string]$NativePostManifest='',
    [string]$NativeBloomManifest='',
    [string]$NativeBloomChainManifest='',
    [string]$NativeBloomDisplaySpec='',
    [string]$NativeDoFManifest='',
    [string]$NativeDoF111Manifest='',
    [string]$NativeDoFNearManifest='',
    [string]$NativeDoF114Manifest='',
    [string]$NativeDoFFarManifest='',
    [string]$NativeDoFFullChainManifest='',
    [string]$NativeDoFGraphManifest='',
    [string]$NativeDoFFeatureManifest='',
    [string]$NativeDoFNativeViewsManifest='',
    [string]$NativeRoleShadowManifest='',
    [string]$NativeMenuWallManifest='',
    [string]$NativeMenuFloorManifest='',
    [string]$NativeCapturedFloorInput='',
    [string]$NativeFloorCameraTransportInput='',
    [string]$NativeFloorCameraBasisInput='',
    [string]$NativeWallCameraBasisInput='',
    [string]$NativeVisibilityManifest='',
    [string]$NativeVisibilityManifestSha='',
    [string]$NativeCapturedWallInput='',
    [string]$NativeWallSceneEvidence='',
    [string]$NativeWallIntegrationEvidence='',
    [string]$NativeStageDto='',
    [string]$NativeStageManifest='',
    [string]$NativeStageMetadata='',
    [string]$CapturedPreviewManifest='',
    [string]$CaptureOutput='',
    [string]$StageExport='',
    [string]$OriginalAssets='D:\ZMD_unpack\output\endfield\builds\20261016_66da2b09\models\endminf_uimodel_original',
    [string]$OriginalModel='',
    [string]$IlluminationSource='D:\ZMD_unpack\work\cp_palette_recovery\endmin_overview_source_profile.json',
    [string]$CharacterCubemapSource='D:\ZMD_unpack\work\cp_palette_recovery\charmax_cubemap',
    [string]$SkinningFrameSource='D:\ZMD_unpack\work\cp_palette_recovery\endminf_native_palette_source_rest_frames.json',
    [string]$PunctualSource='D:\ZMD_unpack\work\cp_palette_recovery\endmin_overview_lights_dto.json',
    [string]$PunctualColors='D:\ZMD_unpack\work\punctual_attenuation_validation\source-light-native-colors.json',
    [string]$CameraSource='D:\ZMD_unpack\work\punctual_attenuation_validation\source-overview-camera-contract.json',
    [string]$ReferenceDirectory='D:\Unity_Fork\解包\FractalMiner_tmp\Assets\Project\EndField\HGRP',
    [switch]$AllowLegacyResearchBootstrap
)
$ErrorActionPreference='Stop'
$package=Split-Path $PSScriptRoot -Parent
$repository=Split-Path $package -Parent
$tests=Join-Path $repository 'Tests~\ZMD_URP'
$viewerTests=Join-Path $repository 'Tests~\ZMD_viewer'
if([string]::IsNullOrWhiteSpace($Project)){$Project=Join-Path $viewerTests 'UnityProject'}
$Project=[IO.Path]::GetFullPath($Project).TrimEnd('\')
$originalProject=[IO.Path]::GetFullPath((Join-Path $viewerTests 'UnityProject')).TrimEnd('\')
if($Project -ine $originalProject){throw 'Use the sole original Tests~/ZMD_viewer/UnityProject. Creating or operating project copies is not supported.'}
if($Action -eq 'Build' -and !$AllowLegacyResearchBootstrap){throw 'Build is the historical Goo-stage research bootstrap. Use ZMD_viewer/Tools~/Viewer.ps1 -Action Configure for the saved original scene; legacy research initialization requires -AllowLegacyResearchBootstrap explicitly.'}
if(!(Test-Path -LiteralPath $Unity)){throw "Unity executable not found: $Unity"}
if($Action -eq 'Capabilities'){
    $Project=[IO.Path]::GetFullPath($Project).TrimEnd('\')
    $formalProject=[IO.Path]::GetFullPath((Join-Path $viewerTests 'UnityProject')).TrimEnd('\')
    if($Project -ine $formalProject){throw 'Capabilities uses only the original Tests~/ZMD_viewer/UnityProject; project copies are not supported.'}
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Assets\EndfieldPreview\EndministratorPreview.unity'))){throw 'The saved formal scene is required.'}
    $running=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
        $_.CommandLine -notmatch '(?i)-adb2\b' -and $_.CommandLine -match [regex]::Escape($Project)
    }
    if($running){throw "The original project is open (Unity PID $($running.ProcessId -join ', '))."}
    $output=if([string]::IsNullOrWhiteSpace($CaptureOutput)){Join-Path $Project ('TestResults\FormalCapabilities-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))}else{[IO.Path]::GetFullPath($CaptureOutput)}
    $log=$output+'.log'
    if((Test-Path -LiteralPath $output) -or (Test-Path -LiteralPath $log)){throw 'Preserve previous capability output and logs; choose a fresh output path.'}
    foreach($file in @('EndfieldCapabilityPreviewChecks.cs','EndfieldCharacterShadowSetup.cs','EndfieldOverlaySetup.cs','EndfieldPreviewGraphicsSetup.cs')){
        Copy-Item -LiteralPath (Join-Path $tests ('Editor\'+$file)) -Destination (Join-Path $Project ('Assets\Editor\'+$file)) -Force
    }
    $setup='HoShader.ZMDURP.Universal.Editor.EndfieldCameraCapabilitiesSetup.Configure;HoShader.ZMD.Tests.EndfieldOverlaySetup.Configure;HoShader.ZMD.Tests.EndfieldCharacterShadowSetup.Configure'
    $arguments=@('-batchmode','-projectPath',('"'+$Project+'"'),'-executeMethod','HoShader.ZMD.Tests.EndfieldCapabilityPreviewChecks.Run','-endfieldCapabilityOutput',('"'+$output+'"'),'-endfieldCapabilityScope','all','-endfieldCapabilitySetup',('"'+$setup+'"'),'-logFile',('"'+$log+'"'))
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if($process.ExitCode -ne 0){throw "Capability integration failed ($($process.ExitCode)); inspect $log"}
    $report=Get-Content -LiteralPath (Join-Path $output 'capability-preview.json') -Raw | ConvertFrom-Json
    if(!$report.completed -or !$report.reopened -or !$report.mainMaterialFilesUnchanged){throw 'Capability integration report did not pass.'}
    & python (Join-Path $tests 'Tools\compare_capability_preview.py') $output
    if($LASTEXITCODE -ne 0){throw 'Capability image comparisons failed.'}
    Write-Output "Original project configured, saved, reopened and captured. Review: $output"
    exit
}
if($Action -eq 'Formal'){
    $Project=[IO.Path]::GetFullPath($Project)
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Assets\EndfieldPreview\EndministratorPreview.unity'))){throw 'Build the local preview scene first.'}
    $existingUnity=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
        $_.CommandLine -notmatch '(?i)-adb2\b' -and $_.CommandLine -match [regex]::Escape($Project)
    }
    if($existingUnity){throw "The isolated project is already running (Unity PID $($existingUnity.ProcessId -join ', '))."}
    $output=if([string]::IsNullOrWhiteSpace($CaptureOutput)){Join-Path $Project ('TestResults\FormalPreview-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))}else{[IO.Path]::GetFullPath($CaptureOutput)}
    if(Test-Path -LiteralPath $output){throw "Preserve historical results: $output"}
    Copy-Item -LiteralPath (Join-Path $tests 'Editor\EndfieldFormalPreviewUpgrade.cs'),(Join-Path $tests 'Editor\EndfieldGridFarStageIntegration.cs'),(Join-Path $tests 'Editor\EndfieldOriginalStageIntegration.cs'),(Join-Path $tests 'Editor\EndfieldOverlaySetup.cs'),(Join-Path $tests 'Editor\EndfieldCharacterShadowSetup.cs') -Destination (Join-Path $Project 'Assets\Editor') -Force
    Copy-Item -LiteralPath (Join-Path $tests 'Shaders\EndfieldMenuStage.shader') -Destination (Join-Path $Project 'Assets\Shaders') -Force
    Copy-Item -LiteralPath (Join-Path $tests 'Runtime\EndfieldMc1Preview.cs') -Destination (Join-Path $Project 'Assets') -Force
    $log=Join-Path $Project 'formal-preview.log'
    $arguments=@('-batchmode','-force-d3d11','-projectPath',('"'+$Project+'"'),'-executeMethod','HoShader.ZMD.Tests.EndfieldFormalPreviewUpgrade.Run','-endfieldFormalOutput',('"'+$output+'"'),'-logFile',('"'+$log+'"'))
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Formal preview failed ($($process.ExitCode)); inspect $log"}
    Write-Output "Formal scene saved and rendered. Results: $output"
    exit
}
if($Action -eq 'Player'){
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Assets\EndfieldPreview\EndministratorPreview.unity'))){throw 'Build the local preview scene first.'}
    $running=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {$_.CommandLine -match [regex]::Escape($Project)}
    if($running){throw 'The isolated preview project is already running.'}
    Copy-Item -LiteralPath (Join-Path $tests 'Editor\EndfieldPlayerBuild.cs'),(Join-Path $tests 'Editor\EndfieldPreviewGraphicsSetup.cs') -Destination (Join-Path $Project 'Assets\Editor') -Force
    Copy-Item -LiteralPath (Join-Path $tests 'Runtime\EndfieldPlayerValidation.cs'),(Join-Path $tests 'Runtime\EndfieldMc1Preview.cs') -Destination (Join-Path $Project 'Assets') -Force
    $log=Join-Path $Project 'endfield-player.log'
    $arguments=@('-batchmode','-quit','-projectPath',('"'+$Project+'"'),'-executeMethod','HoShader.ZMD.Tests.EndfieldPlayerBuild.Build','-logFile',('"'+$log+'"'))
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Player build failed ($($process.ExitCode)); inspect $log"}
    Write-Output "Built the saved formal scene. Report: $(Join-Path $Project 'TestResults\Player\player-build.json')"
    exit
}
if($Action -eq 'CheckPlayer'){
    $exe=Join-Path $Project 'TestResults\Player\EndfieldPreview.exe'
    if(!(Test-Path -LiteralPath $exe)){throw 'Build the Player action first.'}
    $output=if([string]::IsNullOrWhiteSpace($CaptureOutput)){Join-Path $Project ('TestResults\PlayerValidation-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))}else{[IO.Path]::GetFullPath($CaptureOutput)}
    if(Test-Path -LiteralPath $output){throw "Preserve historical results: $output"}
    New-Item -ItemType Directory -Path $output | Out-Null
    $process=Start-Process -FilePath $exe -ArgumentList @('--endfield-check','--endfield-require-capabilities','--endfield-report',('"'+(Join-Path $output 'player-validation.json')+'"'),'-batchmode','-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',('"'+(Join-Path $output 'player-check.log')+'"')) -WorkingDirectory $Project -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Player validation failed: $($process.ExitCode)"}
    Write-Output "Player validation results: $output"
    exit
}
if($Action -eq 'Open'){
    $running=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {$_.CommandLine -match [regex]::Escape([IO.Path]::GetFullPath($Project))}
    if($running){throw 'The original project is already open. Save and close it before relaunching with the configured graphics API.'}
    Copy-Item -LiteralPath (Join-Path $tests 'Editor\EndfieldPreviewGraphicsSetup.cs') -Destination (Join-Path $Project 'Assets\Editor') -Force
    Start-Process -FilePath $Unity -ArgumentList @('-projectPath',('"'+$Project+'"'),'-force-d3d11','-executeMethod','HoShader.ZMD.Tests.EndfieldPreviewGraphicsSetup.OpenSavedGamePreview')
    exit
}
if($Action -in @('CapturedPreviewChecks','NativePost352Checks','NativeBloomChecks','NativeBloomChainChecks','NativeBloomDisplayChecks','NativeBloomDisplayPlayChecks','NativeWallBloomPlayChecks','NativeDoFChecks','NativeDoF111Checks','NativeDoFNearChecks','NativeDoF114Checks','NativeDoFFarChecks','NativeDoFFullChainChecks','NativeDoFGraphChecks','NativeDoFFeatureChecks','NativeDoFNativeViewsChecks','NativeRoleShadowChecks','NativeMenuWallChecks','NativeMenuFloorChecks','NativeCapturedFloorChecks','NativeFloorCameraTransport','NativeFloorCameraBasis','NativeWallCameraBasis','NativeVisibilitySHChecks','NativeCapturedWallChecks','NativeWallSceneStudy','NativeWallBloomStudy','NativeStageImport','NativeStageChecks')){
    $Project=[IO.Path]::GetFullPath($Project)
    $existingUnity=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
        if($_.CommandLine -notmatch '(?i)-adb2\b' -and $_.CommandLine -match '(?i)-projectPath\s+(?:"([^"]+)"|(\S+))'){
            $openedPath=if($Matches[1]){$Matches[1]}else{$Matches[2]}
            [IO.Path]::GetFullPath($openedPath).TrimEnd('\') -ieq $Project.TrimEnd('\')
        }
    }
    if($existingUnity){throw "The isolated project is running (Unity PID $($existingUnity.ProcessId -join ', '))."}
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Packages\manifest.json'))){throw 'Build the isolated preview first.'}
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $output=if([string]::IsNullOrWhiteSpace($CaptureOutput)){Join-Path $Project ('TestResults\'+$Action+'-'+$stamp)}else{[IO.Path]::GetFullPath($CaptureOutput)}
    if(Test-Path -LiteralPath $output){throw "Preserve historical results: $output"}
    if($Action -eq 'CapturedPreviewChecks'){
        $manifest=if([string]::IsNullOrWhiteSpace($CapturedPreviewManifest)){Join-Path $Project 'ProjectSettings\EndfieldCapturedPreviewInputs.json'}else{[IO.Path]::GetFullPath($CapturedPreviewManifest)}
        $method='HoShader.ZMD.Tests.EndfieldCapturedPreviewChecks.Run'
        $manifestArgument='-endfieldCapturedPreviewManifest';$outputArgument='-endfieldCapturedPreviewOutput'
        $extraArguments=@('-endfieldCapturedPreviewNoSave')
        $files=@('EndfieldCapturedPreviewChecks.cs')
    }
    elseif($Action -eq 'NativePost352Checks'){
        if([string]::IsNullOrWhiteSpace($NativePostManifest)){throw 'NativePost352Checks requires -NativePostManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativePostManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativePost352Checks.Run'
        $manifestArgument='-endfieldNativePost352Manifest';$outputArgument='-endfieldNativePost352Output'
        $extraArguments=@();$files=@('EndfieldNativePost352Checks.cs')
    }
    elseif($Action -eq 'NativeBloomChecks'){
        if([string]::IsNullOrWhiteSpace($NativeBloomManifest)){throw 'NativeBloomChecks requires -NativeBloomManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeBloomChecks.Run'
        $manifestArgument='-endfieldNativeBloomManifest';$outputArgument='-endfieldNativeBloomOutput'
        $extraArguments=@();$files=@('EndfieldNativeBloomChecks.cs')
    }
    elseif($Action -eq 'NativeBloomChainChecks'){
        if([string]::IsNullOrWhiteSpace($NativeBloomChainManifest)){throw 'NativeBloomChainChecks requires -NativeBloomChainManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomChainManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeBloomChainChecks.Run'
        $manifestArgument='-endfieldNativeBloomChainManifest';$outputArgument='-endfieldNativeBloomChainOutput'
        $extraArguments=@();$files=@('EndfieldNativeBloomChainChecks.cs')
    }
    elseif($Action -eq 'NativeBloomDisplayChecks'){
        if([string]::IsNullOrWhiteSpace($NativeBloomDisplaySpec)){throw 'NativeBloomDisplayChecks requires -NativeBloomDisplaySpec.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomDisplaySpec)
        $method='HoShader.ZMD.Tests.EndfieldNativeBloomDisplayChecks.Run'
        $manifestArgument='-endfieldNativeBloomDisplaySpec';$outputArgument='-endfieldNativeBloomDisplayOutput'
        $extraArguments=@();$files=@('EndfieldNativeBloomDisplaySession.cs','EndfieldNativeBloomDisplayChecks.cs')
    }
    elseif($Action -eq 'NativeBloomDisplayPlayChecks'){
        if([string]::IsNullOrWhiteSpace($NativeBloomDisplaySpec)){throw 'NativeBloomDisplayPlayChecks requires -NativeBloomDisplaySpec.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomDisplaySpec)
        $method='HoShader.ZMD.Tests.EndfieldNativeBloomDisplayPlayChecks.Run'
        $manifestArgument='-endfieldNativeBloomDisplayPlaySpec';$outputArgument='-endfieldNativeBloomDisplayPlayOutput'
        $extraArguments=@();$files=@('EndfieldNativeBloomDisplaySession.cs','EndfieldNativeBloomDisplayPlayChecks.cs','EndfieldNativeBloomDisplayWindow.cs')
    }
    elseif($Action -eq 'NativeWallBloomPlayChecks'){
        if([string]::IsNullOrWhiteSpace($NativeBloomDisplaySpec) -or [string]::IsNullOrWhiteSpace($NativeWallSceneEvidence) -or [string]::IsNullOrWhiteSpace($NativeWallIntegrationEvidence)){throw 'NativeWallBloomPlayChecks requires -NativeBloomDisplaySpec, -NativeWallSceneEvidence and -NativeWallIntegrationEvidence.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomDisplaySpec)
        $sceneEvidence=[IO.Path]::GetFullPath($NativeWallSceneEvidence);$integrationEvidence=[IO.Path]::GetFullPath($NativeWallIntegrationEvidence)
        if(!(Test-Path -LiteralPath $sceneEvidence) -or !(Test-Path -LiteralPath $integrationEvidence)){throw 'Missing saved wall scene or v2 composition evidence.'}
        $method='HoShader.ZMD.Tests.EndfieldNativeWallBloomDisplayPlayChecks.Run'
        $manifestArgument='-endfieldWallBloomPlaySpec';$outputArgument='-endfieldWallBloomPlayOutput'
        $extraArguments=@('-endfieldWallBloomPlaySceneEvidence',('"'+$sceneEvidence+'"'),'-endfieldWallBloomPlayIntegrationEvidence',('"'+$integrationEvidence+'"'))
        $files=@('EndfieldNativeWallBloomDisplayPlayChecks.cs','EndfieldNativeWallBloomDisplayWindow.cs')
    }
    elseif($Action -eq 'NativeWallBloomStudy'){
        if([string]::IsNullOrWhiteSpace($NativeBloomDisplaySpec) -or [string]::IsNullOrWhiteSpace($NativeWallSceneEvidence)){throw 'NativeWallBloomStudy requires -NativeBloomDisplaySpec and -NativeWallSceneEvidence.'}
        $manifest=[IO.Path]::GetFullPath($NativeBloomDisplaySpec)
        $sceneEvidence=[IO.Path]::GetFullPath($NativeWallSceneEvidence)
        if(!(Test-Path -LiteralPath $sceneEvidence)){throw 'Missing saved native-wall scene evidence.'}
        $method='HoShader.ZMD.Tests.EndfieldNativeWallBloomStudyChecks.Run'
        $manifestArgument='-endfieldWallBloomSpec';$outputArgument='-endfieldWallBloomOutput'
        $extraArguments=@('-endfieldWallBloomSceneEvidence',('"'+$sceneEvidence+'"'))
        $files=@('EndfieldNativeBloomDisplaySession.cs','EndfieldNativeWallBloomStudyChecks.cs')
    }
    elseif($Action -eq 'NativeDoFChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFManifest)){throw 'NativeDoFChecks requires -NativeDoFManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldChecks.Run'
        $manifestArgument='-endfieldNativeDoFManifest';$outputArgument='-endfieldNativeDoFOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldChecks.cs')
    }
    elseif($Action -eq 'NativeDoF111Checks'){
        if([string]::IsNullOrWhiteSpace($NativeDoF111Manifest)){throw 'NativeDoF111Checks requires -NativeDoF111Manifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoF111Manifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldVerticalChecks.Run'
        $manifestArgument='-endfieldNativeDoF111Manifest';$outputArgument='-endfieldNativeDoF111Output'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldVerticalChecks.cs')
    }
    elseif($Action -eq 'NativeDoFNearChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFNearManifest)){throw 'NativeDoFNearChecks requires -NativeDoFNearManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFNearManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldNearFiltersChecks.Run'
        $manifestArgument='-endfieldNativeDoFNearManifest';$outputArgument='-endfieldNativeDoFNearOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldNearFiltersChecks.cs')
    }
    elseif($Action -eq 'NativeDoF114Checks'){
        if([string]::IsNullOrWhiteSpace($NativeDoF114Manifest)){throw 'NativeDoF114Checks requires -NativeDoF114Manifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoF114Manifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldSeededChecks.Run'
        $manifestArgument='-endfieldNativeDoF114Manifest';$outputArgument='-endfieldNativeDoF114Output'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldSeededChecks.cs')
    }
    elseif($Action -eq 'NativeDoFFarChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFFarManifest)){throw 'NativeDoFFarChecks requires -NativeDoFFarManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFFarManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldFarCompositionChecks.Run'
        $manifestArgument='-endfieldNativeDoFFarManifest';$outputArgument='-endfieldNativeDoFFarOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldFarCompositionChecks.cs')
    }
    elseif($Action -eq 'NativeDoFFullChainChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFFullChainManifest)){throw 'NativeDoFFullChainChecks requires -NativeDoFFullChainManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFFullChainManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldFullChainChecks.Run'
        $manifestArgument='-endfieldNativeDoFFullChainManifest';$outputArgument='-endfieldNativeDoFFullChainOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldFullChainChecks.cs')
    }
    elseif($Action -eq 'NativeDoFGraphChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFGraphManifest)){throw 'NativeDoFGraphChecks requires -NativeDoFGraphManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFGraphManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldGraphChecks.Run'
        $manifestArgument='-endfieldNativeDoFGraphManifest';$outputArgument='-endfieldNativeDoFGraphOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldGraphChecks.cs')
    }
    elseif($Action -eq 'NativeDoFFeatureChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFFeatureManifest)){throw 'NativeDoFFeatureChecks requires -NativeDoFFeatureManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFFeatureManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldRendererFeatureChecks.Run'
        $manifestArgument='-endfieldNativeDoFFeatureManifest';$outputArgument='-endfieldNativeDoFFeatureOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldRendererFeatureChecks.cs')
    }
    elseif($Action -eq 'NativeDoFNativeViewsChecks'){
        if([string]::IsNullOrWhiteSpace($NativeDoFNativeViewsManifest)){throw 'NativeDoFNativeViewsChecks requires -NativeDoFNativeViewsManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeDoFNativeViewsManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldNativeViewsChecks.Run'
        $manifestArgument='-endfieldNativeDoFNativeViewsManifest';$outputArgument='-endfieldNativeDoFNativeViewsOutput'
        $extraArguments=@();$files=@('EndfieldNativeDepthOfFieldNativeViewsChecks.cs')
    }
    elseif($Action -eq 'NativeRoleShadowChecks'){
        if([string]::IsNullOrWhiteSpace($NativeRoleShadowManifest)){throw 'NativeRoleShadowChecks requires -NativeRoleShadowManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeRoleShadowManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeRoleShadowResolveChecks.Run'
        $manifestArgument='-endfieldRoleResolveManifest';$outputArgument='-endfieldRoleResolveOutput'
        $extraArguments=@();$files=@('EndfieldNativeRoleShadowResolveChecks.cs')
    }
    elseif($Action -eq 'NativeMenuWallChecks'){
        if([string]::IsNullOrWhiteSpace($NativeMenuWallManifest)){throw 'NativeMenuWallChecks requires -NativeMenuWallManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeMenuWallManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeMenuWallChecks.Run'
        $manifestArgument='-endfieldNativeMenuWallManifest';$outputArgument='-endfieldNativeMenuWallOutput'
        $extraArguments=@();$files=@('EndfieldNativeMenuWallChecks.cs')
    }
    elseif($Action -eq 'NativeMenuFloorChecks'){
        if([string]::IsNullOrWhiteSpace($NativeMenuFloorManifest)){throw 'NativeMenuFloorChecks requires -NativeMenuFloorManifest.'}
        $manifest=[IO.Path]::GetFullPath($NativeMenuFloorManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeMenuFloorChecks.Run'
        $manifestArgument='-endfieldNativeMenuFloorManifest';$outputArgument='-endfieldNativeMenuFloorOutput'
        $extraArguments=@();$files=@('EndfieldNativeMenuFloorChecks.cs')
    }
    elseif($Action -eq 'NativeCapturedFloorChecks'){
        if([string]::IsNullOrWhiteSpace($NativeCapturedFloorInput)){throw 'NativeCapturedFloorChecks requires -NativeCapturedFloorInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeCapturedFloorInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeMenuFloorCapturedChecks.Run'
        $manifestArgument='-endfieldCapturedFloorInput';$outputArgument='-endfieldCapturedFloorOutput'
        $extraArguments=@();$files=@('EndfieldNativeMenuFloorCapturedChecks.cs')
    }
    elseif($Action -eq 'NativeFloorCameraTransport'){
        if([string]::IsNullOrWhiteSpace($NativeFloorCameraTransportInput)){throw 'NativeFloorCameraTransport requires -NativeFloorCameraTransportInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeFloorCameraTransportInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeFloorCameraTransportChecks.Run'
        $manifestArgument='-endfieldFloorCameraTransportInput';$outputArgument='-endfieldFloorCameraTransportOutput'
        $extraArguments=@();$files=@('EndfieldNativeFloorCameraTransportChecks.cs')
    }
    elseif($Action -eq 'NativeFloorCameraBasis'){
        if([string]::IsNullOrWhiteSpace($NativeFloorCameraBasisInput)){throw 'NativeFloorCameraBasis requires -NativeFloorCameraBasisInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeFloorCameraBasisInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeFloorCameraBasisChecks.Run'
        $manifestArgument='-endfieldFloorCameraBasisInput';$outputArgument='-endfieldFloorCameraBasisOutput'
        $extraArguments=@();$files=@('EndfieldNativeFloorCameraBasisChecks.cs')
    }
    elseif($Action -eq 'NativeWallCameraBasis'){
        if([string]::IsNullOrWhiteSpace($NativeWallCameraBasisInput)){throw 'NativeWallCameraBasis requires -NativeWallCameraBasisInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeWallCameraBasisInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeWallCameraBasisV2Checks.Run'
        $manifestArgument='-endfieldWallCameraBasisInput';$outputArgument='-endfieldWallCameraBasisOutput'
        $extraArguments=@();$files=@('EndfieldNativeWallCameraBasisV2Checks.cs')
    }
    elseif($Action -eq 'NativeVisibilitySHChecks'){
        if([string]::IsNullOrWhiteSpace($NativeVisibilityManifest) -or $NativeVisibilityManifestSha -notmatch '^[0-9a-fA-F]{64}$'){throw 'NativeVisibilitySHChecks requires -NativeVisibilityManifest and its explicit SHA256 -NativeVisibilityManifestSha.'}
        $manifest=[IO.Path]::GetFullPath($NativeVisibilityManifest)
        $method='HoShader.ZMD.Tests.EndfieldNativeVisibilityFormalChecks.Run'
        $manifestArgument='-endfieldVisibilityManifest';$outputArgument='-endfieldVisibilityOutput'
        $extraArguments=@('-endfieldVisibilityManifestSha',$NativeVisibilityManifestSha)
        $files=@('EndfieldNativeVisibilityFormalChecks.cs')
    }
    elseif($Action -eq 'NativeCapturedWallChecks'){
        if([string]::IsNullOrWhiteSpace($NativeCapturedWallInput)){throw 'NativeCapturedWallChecks requires -NativeCapturedWallInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeCapturedWallInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeMenuWallCapturedChecks.Run'
        $manifestArgument='-endfieldCapturedWallInput';$outputArgument='-endfieldCapturedWallOutput'
        $extraArguments=@();$files=@('EndfieldNativeMenuWallCapturedChecks.cs')
    }
    elseif($Action -eq 'NativeWallSceneStudy'){
        if([string]::IsNullOrWhiteSpace($NativeCapturedWallInput)){throw 'NativeWallSceneStudy requires -NativeCapturedWallInput.'}
        $manifest=[IO.Path]::GetFullPath($NativeCapturedWallInput)
        $method='HoShader.ZMD.Tests.EndfieldNativeWallSceneStudyChecks.Run'
        $manifestArgument='-endfieldWallSceneStudyInput';$outputArgument='-endfieldWallSceneStudyOutput'
        $studyShader=Join-Path $tests 'Shaders\EndfieldNativeMenuWallSceneStudy.shader'
        if(!(Test-Path -LiteralPath $studyShader)){throw 'Missing isolated native-wall scene study shader.'}
        $extraArguments=@('-endfieldWallSceneStudyShader',('"'+$studyShader+'"'),'-endfieldWallSceneStudyAssetRoot',('Assets/EndfieldStudies/NativeWall061736-'+$stamp))
        $files=@('EndfieldNativeWallSceneStudyChecks.cs')
    }
    else{
        if([string]::IsNullOrWhiteSpace($NativeStageDto) -or [string]::IsNullOrWhiteSpace($NativeStageManifest) -or [string]::IsNullOrWhiteSpace($NativeStageMetadata)){
            throw "$Action requires -NativeStageDto, -NativeStageManifest and -NativeStageMetadata."
        }
        $manifest=[IO.Path]::GetFullPath($NativeStageDto)
        $stageManifestPath=[IO.Path]::GetFullPath($NativeStageManifest);$stageMetadataPath=[IO.Path]::GetFullPath($NativeStageMetadata)
        if(!(Test-Path -LiteralPath $stageManifestPath) -or !(Test-Path -LiteralPath $stageMetadataPath)){throw 'Missing pinned stage manifest or native mesh metadata.'}
        $method=if($Action -eq 'NativeStageImport'){'HoShader.ZMD.Tests.EndfieldNativeStageImport.Run'}else{'HoShader.ZMD.Tests.EndfieldNativeStageImport.CheckSaved'}
        $manifestArgument='-endfieldNativeStageDto';$outputArgument='-endfieldNativeStageResults'
        $extraArguments=@('-endfieldNativeStageManifest',('"'+$stageManifestPath+'"'),'-endfieldNativeStageMetadata',('"'+$stageMetadataPath+'"'))
        $files=@('EndfieldNativeStageImport.cs')
    }
    if(!(Test-Path -LiteralPath $manifest)){throw "Missing pinned local fixture: $manifest"}
    foreach($file in $files){Copy-Item -LiteralPath (Join-Path $tests ('Editor\'+$file)) -Destination (Join-Path $Project 'Assets\Editor') -Force}
    if($Action -in @('NativeWallSceneStudy','NativeWallBloomStudy','NativeWallCameraBasis')){
        $runtimeScripts=Join-Path $Project 'Assets\Scripts';New-Item -ItemType Directory -Path $runtimeScripts -Force|Out-Null
        Copy-Item -LiteralPath (Join-Path $tests 'Runtime\EndfieldNativeWallSceneStudy.cs') -Destination (Join-Path $runtimeScripts 'EndfieldNativeWallSceneStudy.cs') -Force
    }
    if($Action -eq 'CapturedPreviewChecks'){
        Copy-Item "$tests\Editor\*NativeDisplay*.cs" (Join-Path $Project 'Assets\Editor') -Force
    }
    $log=Join-Path $Project ('Logs\'+$Action+'-'+$stamp+'.log')
    New-Item -ItemType Directory -Force -Path (Split-Path $log -Parent)|Out-Null
    $arguments=@('-batchmode','-force-d3d11','-projectPath',('"'+$Project+'"'),'-executeMethod',$method,$manifestArgument,('"'+$manifest+'"'),$outputArgument,('"'+$output+'"'),'-logFile',('"'+$log+'"'))+$extraArguments
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "$Action failed ($($process.ExitCode)); inspect $log"}
    Write-Output "$Action finished: $output"
    exit
}
if($Action -in @('NativeDisplay','NativeDisplayChecks','NativeDisplayScreenChecks','NativeDisplayPlayChecks')){
    $Project=[IO.Path]::GetFullPath($Project)
    $existingUnity=Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
        if($_.CommandLine -notmatch '(?i)-adb2\b' -and $_.CommandLine -match '(?i)-projectPath\s+(?:"([^"]+)"|(\S+))'){
            $openedPath=if($Matches[1]){$Matches[1]}else{$Matches[2]}
            [IO.Path]::GetFullPath($openedPath).TrimEnd('\') -ieq $Project.TrimEnd('\')
        }
    }
    if($existingUnity){throw "The isolated project is already open (Unity PID $($existingUnity.ProcessId -join ', ')); use its HoShader/Endfield menu or close it before starting another run."}
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Assets\EndfieldPreview\EndministratorPreview.unity'))){throw 'Build the isolated preview first.'}
    if(!(Test-Path -LiteralPath (Join-Path $Project 'ProjectSettings\EndfieldNativeDisplayInputs.json'))){
        throw 'Missing local hash-bound display inputs. See Documentation~/Archive/2026-11/LiveNativeDisplay.md; original LUT resources are not distributed with this package.'
    }
    Copy-Item "$tests\Editor\*NativeDisplay*.cs" (Join-Path $Project 'Assets\Editor') -Force
    $stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $log=Join-Path $Project ('Logs\NativeDisplay-'+$stamp+'.log')
    New-Item -ItemType Directory -Force -Path (Split-Path $log -Parent)|Out-Null
    $arguments=@('-force-d3d11','-projectPath',('"'+$Project+'"'),'-logFile',('"'+$log+'"'))
    if($Action -in @('NativeDisplay','NativeDisplayScreenChecks')){
        $entry=if($Action -eq 'NativeDisplay'){'HoShader.ZMD.Tests.EndfieldNativeDisplayWindow.OpenPrepared'}else{'HoShader.ZMD.Tests.EndfieldNativeDisplayScreenChecks.Run'}
        $arguments+=@('-scene','Assets/EndfieldPreview/EndministratorPreview.unity','-executeMethod',$entry)
        if($Action -eq 'NativeDisplayScreenChecks' -and ![string]::IsNullOrWhiteSpace($CaptureOutput)){
            $arguments+=@('-endfieldNativeDisplayScreenOutput',('"'+[IO.Path]::GetFullPath($CaptureOutput)+'"'))
        }
        Start-Process -FilePath $Unity -ArgumentList $arguments
    }
    else{
        $output=if([string]::IsNullOrWhiteSpace($CaptureOutput)){Join-Path $Project ('TestResults\NativeDisplay-'+$stamp)}else{[IO.Path]::GetFullPath($CaptureOutput)}
        if(Test-Path -LiteralPath $output){throw "Preserve historical display results: $output"}
        $entry=if($Action -eq 'NativeDisplayPlayChecks'){'HoShader.ZMD.Tests.EndfieldNativeDisplayPlayChecks.Run'}else{'HoShader.ZMD.Tests.EndfieldNativeDisplayChecks.Run'}
        $outputArgument=if($Action -eq 'NativeDisplayPlayChecks'){'-endfieldNativeDisplayPlayOutput'}else{'-endfieldNativeDisplayOutput'}
        $arguments+=@('-batchmode','-executeMethod',$entry,$outputArgument,('"'+$output+'"'))
        $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
        if($process.ExitCode -ne 0){throw "Native display checks failed ($($process.ExitCode)); inspect $log"}
        Write-Output "$Action finished: $output. Original DXBC and GUI screen checks remain separate."
    }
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
if($Action -in @('MaterialChecks','NativeBodyChecks','NativeMaterialChecks','NativePostChecks')){
    if(!(Test-Path -LiteralPath (Join-Path $Project 'Packages\manifest.json'))){throw 'Build the isolated Unity project first.'}
    $isNativeBody=$Action -in @('NativeBodyChecks','NativeMaterialChecks')
    $isNativePost=$Action -eq 'NativePostChecks'
    if($isNativeBody -and ([string]::IsNullOrWhiteSpace($NativeBodyManifest) -or !(Test-Path -LiteralPath $NativeBodyManifest))){
        throw 'Native material checks require -NativeMaterialManifest pointing to the isolated original-DXBC replay manifest.'
    }
    if($isNativePost -and ([string]::IsNullOrWhiteSpace($NativePostManifest) -or !(Test-Path -LiteralPath $NativePostManifest))){
        throw 'NativePostChecks requires -NativePostManifest pointing to a hash-bound original Uber304 consumer manifest.'
    }
    $log=Join-Path $Project $(if($isNativeBody){'native-body-replay-checks.log'}elseif($isNativePost){'native-post-consumer-checks.log'}else{'material-checks.log'})
    Copy-Item "$tests\Editor\*.cs" "$Project\Assets\Editor" -Force
    # EndfieldMaterialChecks advances through GPU frames from EditorApplication.update;
    # -quit would terminate batchmode before the queued checks finish.
    $method=if($isNativeBody){'HoShader.ZMD.Tests.EndfieldNativeBodyReplayChecks.Run'}elseif($isNativePost){'HoShader.ZMD.Tests.EndfieldNativePostConsumerChecks.Run'}else{'HoShader.ZMD.Tests.EndfieldMaterialChecks.Run'}
    $arguments=@('-batchmode','-projectPath',$Project,'-executeMethod',$method,'-disableBurstCompilation','-logFile',$log)
    if($isNativeBody){$arguments+=@('-force-d3d11','-endfieldNativeBodyManifest',[IO.Path]::GetFullPath($NativeBodyManifest))}
    if($isNativePost){$arguments+=@('-force-d3d11','-endfieldNativePostManifest',[IO.Path]::GetFullPath($NativePostManifest))}
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0){throw "Unity $Action failed ($($process.ExitCode)); inspect $log"}
    $reportPath=if($isNativeBody){'TestResults'}elseif($isNativePost){'TestResults\NativePostConsumerChecks'}else{'TestResults\MaterialChecks\material-checks.json'}
    Write-Output "Finished $Action. Report: $(Join-Path $Project $reportPath)"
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
Get-ChildItem -LiteralPath (Join-Path $tests "Runtime") -Filter *.cs | Copy-Item -Destination "$Project\Assets" -Force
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
if(-not [string]::IsNullOrWhiteSpace($OriginalAssets)){
    & (Join-Path $tests 'Tools\Prepare-SkinningFrameInputs.ps1') -Source $SkinningFrameSource -Destination (Join-Path $Project 'ProjectSettings\EndfieldSkinningFrames.json')
    & (Join-Path $tests 'Tools\Prepare-PunctualInputs.ps1') -Source $PunctualSource -Colors $PunctualColors -Destination (Join-Path $Project 'ProjectSettings\EndfieldPunctualInputs.json')
    & (Join-Path $tests 'Tools\Prepare-CameraInputs.ps1') -Source $CameraSource -Destination (Join-Path $Project 'ProjectSettings\EndfieldCameraInputs.json')
}
New-Item -ItemType Directory -Force -Path "$Project\Assets\Shaders" | Out-Null
Copy-Item "$tests\Shaders\*.shader" "$Project\Assets\Shaders" -Force
$dependencies=[ordered]@{
    'com.hoshader.zmd-viewer'=('file:'+((Join-Path $repository 'ZMD_viewer') -replace '\\','/'))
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
if(-not [string]::IsNullOrWhiteSpace($CaptureOutput)){
    if($Action -ne 'Build'){throw '-CaptureOutput applies only to Build.'}
    $arguments+=@('-endfieldCaptureOutput',[IO.Path]::GetFullPath($CaptureOutput))
}
if($Action -eq 'Player'){$arguments+='-quit'}
$process=Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if($process.ExitCode -ne 0){throw "Unity failed ($($process.ExitCode)); inspect $log"}
Write-Output "Finished $Action. Project: $Project. Log: $log"
if($Action -eq 'Build'){
    # The material preparation is followed by the one supported scene chain.
    # Native raw-program runners remain explicit tests, never a second product.
    & $PSCommandPath -Action Formal -Unity $Unity -Project $Project
}
