[CmdletBinding()]
param(
    [ValidateSet('Open', 'Setup', 'Validate', 'ValidateUI', 'BuildPlayer', 'Player', 'AuditPlayer')]
    [string]$Action = 'Open',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$package = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$repository = Split-Path $package -Parent
$project = [IO.Path]::GetFullPath((Join-Path $repository 'Tests~\ZZZ_URP\UnityProject'))
$stage = Join-Path $repository 'Tests~\ZZZ_URP\Editor\Stage-XiaoZhaoInputs.ps1'
$scene = Join-Path $project 'Assets\ZZZPreview\Scenes\XiaoZhaoPreview.unity'
$reports = 'D:\ZZZ_unpack\work\render-validation'
$player = Join-Path $project 'Build\XiaoZhaoPreview.exe'

if (-not (Test-Path -LiteralPath $Unity)) { throw "Unity 6000.3.15f1 is required: $Unity" }
if (-not (Test-Path -LiteralPath (Join-Path $project 'Packages\manifest.json'))) { throw "ZZZ Viewer project is missing: $project" }
New-Item -ItemType Directory -Path $reports -Force | Out-Null

$running = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
    $_.CommandLine -and $_.CommandLine -notmatch '(?i)-adb2\b' -and
    $_.CommandLine.IndexOf($project, [StringComparison]::OrdinalIgnoreCase) -ge 0
}
if ($running) {
    if ($Action -eq 'Open') {
        Write-Output "ZZZ Viewer is already open (PID $($running.ProcessId -join ', ')). Use HoShader > ZZZ > Open XiaoZhao Viewer Scene if needed."
        return
    }
    throw "Save and close the ZZZ Viewer project before running $Action. PID(s): $($running.ProcessId -join ', ')"
}

function Invoke-EditorMethod([string]$Method, [string]$LogPath, [bool]$Quit = $true) {
    $arguments = @('-batchmode', '-projectPath', ('"' + $project + '"'), '-executeMethod', $Method,
        '-logFile', ('"' + $LogPath + '"'))
    if ($Quit) { $arguments += '-quit' }
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Unity $Method failed with exit code $($process.ExitCode). Inspect $LogPath" }
}

function Ensure-ViewerScene {
    if (Test-Path -LiteralPath $scene) {
        & $stage
        $reportPath = Join-Path $reports 'unity-editor-report.json'
        if (Test-Path -LiteralPath $reportPath) {
            $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
            $controllerHash = (Get-FileHash -LiteralPath (Join-Path $repository 'Tests~\ZZZ_URP\Runtime~\XiaoZhaoViewerController.cs') -Algorithm SHA256).Hash.ToLowerInvariant()
            $styleHash = (Get-FileHash -LiteralPath (Join-Path $repository 'Tests~\ZZZ_URP\Runtime~\UI\XiaoZhaoViewer.uss') -Algorithm SHA256).Hash.ToLowerInvariant()
            $builderHash = (Get-FileHash -LiteralPath (Join-Path $repository 'Tests~\ZZZ_URP\Editor\Source~\ZZZCharacterPreviewBuilder.cs') -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($report.status -eq 'passed-feature-free-editor-validation' -and $report.viewerControllerAttached -and
                $report.viewerControllerSourceSha256 -eq $controllerHash -and $report.viewerStyleSourceSha256 -eq $styleHash -and
                $report.viewerBuilderSourceSha256 -eq $builderHash) { return }
        }
    }
    else { & $stage }
    $log = Join-Path $reports 'viewer-initial-setup.log'
    Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildAndValidate' $log
    $report = Get-Content -LiteralPath (Join-Path $reports 'unity-editor-report.json') -Raw | ConvertFrom-Json
    if ($report.status -ne 'passed-feature-free-editor-validation') { throw "Initial viewer setup did not pass. Inspect $log" }
}

switch ($Action) {
    'Open' {
        Ensure-ViewerScene
        $arguments = @('-projectPath', ('"' + $project + '"'), '-force-d3d11', '-executeMethod', 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.OpenViewerScene',
            '-logFile', ('"' + (Join-Path $reports 'viewer-open.log') + '"'))
        $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WorkingDirectory $project -PassThru
        Write-Output "Opened ZZZ Viewer project. Unity PID: $($process.Id); scene: Assets/ZZZPreview/Scenes/XiaoZhaoPreview.unity"
    }
    'Setup' {
        & $stage
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildAndValidate' (Join-Path $reports 'viewer-setup.log')
        Write-Output "Viewer scene rebuilt: $scene"
    }
    'Validate' {
        & $stage
        $log = Join-Path $reports 'viewer-validation.log'
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildAndValidate' $log
        $report = Get-Content -LiteralPath (Join-Path $reports 'unity-editor-report.json') -Raw | ConvertFrom-Json
        if ($report.status -ne 'passed-feature-free-editor-validation') { throw "Viewer validation failed. Inspect $log" }
        Write-Output "Viewer validation passed: $($report.checks.Count) checks; Renderer Features $($report.rendererFeatureCount)."
    }
    'BuildPlayer' {
        Ensure-ViewerScene
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildPlayerAudit' (Join-Path $reports 'viewer-player-build.log')
        Write-Output "Viewer Player built: $player"
    }
    'ValidateUI' {
        Ensure-ViewerScene
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZViewerInteractionChecks.Run' (Join-Path $reports 'viewer-interaction.log') $false
        $report = Get-Content -LiteralPath (Join-Path $reports 'viewer-interaction-report.json') -Raw | ConvertFrom-Json
        if ($report.status -ne 'passed-editor-viewer-interaction') { throw "Viewer interaction validation failed. Inspect $reports" }
        Write-Output "Viewer UI validation passed: $($report.checks.Count) checks."
    }
    'Player' {
        Ensure-ViewerScene
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildPlayerAudit' (Join-Path $reports 'viewer-player-build.log')
        $process = Start-Process -FilePath $player -WorkingDirectory $project -PassThru
        Write-Output "Started ZZZ XiaoZhao Viewer Player (PID $($process.Id))."
    }
    'AuditPlayer' {
        Ensure-ViewerScene
        Invoke-EditorMethod 'HoShader.ZZZPreview.ZZZCharacterPreviewBuilder.BuildPlayerAudit' (Join-Path $reports 'viewer-player-build.log')
        $arguments = @('-zzzValidate', '-zzzReport', $reports, '-screen-width', '1280', '-screen-height', '800', '-screen-fullscreen', '0',
            '-logFile', (Join-Path $reports 'viewer-player.log'))
        $process = Start-Process -FilePath $player -ArgumentList $arguments -WorkingDirectory $project -PassThru -Wait
        $report = Get-Content -LiteralPath (Join-Path $reports 'unity-player-report.json') -Raw | ConvertFrom-Json
        if ($process.ExitCode -ne 0 -or $report.status -ne 'passed-runtime-animation-validation') { throw "Player animation audit failed. Inspect $reports" }
        Write-Output "Player animation audit passed: $($report.selectedClip); screenshot $($report.screenshotWidth)x$($report.screenshotHeight)."
    }
}
