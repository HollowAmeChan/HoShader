[CmdletBinding()]
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repository 'Tests~\ZZZ_URP\UnityProject'
$reports = 'D:\ZZZ_unpack\work\material-validation'
if (-not (Test-Path -LiteralPath $Unity)) { throw "Required Unity Editor is missing: $Unity" }
$running = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
    $_.CommandLine -and $_.CommandLine -notmatch '(?i)-adb2\b' -and
    $_.CommandLine.IndexOf($project, [StringComparison]::OrdinalIgnoreCase) -ge 0
}
if ($running) { throw "Save and close only the ZZZ validation project before material batch checks. PID(s): $($running.ProcessId -join ', ')" }
& (Join-Path $repository 'Tests~\ZZZ_URP\Editor\Stage-XiaoZhaoInputs.ps1')
New-Item -ItemType Directory -Path $reports -Force | Out-Null
$arguments = @('-batchmode', '-quit', '-force-d3d11', '--burst-disable-compilation',
    '-projectPath', ('"' + $project + '"'), '-executeMethod', 'HoShader.ZZZPreview.ZZZMaterialValidation.Run',
    '-logFile', ('"' + (Join-Path $reports 'material-validation.log') + '"'))
$runStartedUtc = [DateTime]::UtcNow.AddSeconds(-1)
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Material validation Editor exited $($process.ExitCode). Inspect $reports\material-validation.log" }
foreach ($reportFile in @(
    'D:\ZZZ_unpack\work\render-validation\unity-editor-report.json',
    (Join-Path $reports 'standard-surface-gpu-report.json'),
    (Join-Path $reports 'standard-surface-render-report.json'),
    (Join-Path $reports 'standard-surface-pass-report.json'),
    (Join-Path $reports 'base-color-gpu-report.json'),
    (Join-Path $reports 'standard-lighting-gpu-report.json'),
    (Join-Path $reports 'matcap-gpu-report.json'),
    (Join-Path $reports 'face-eye-surface-gpu-report.json'),
    (Join-Path $reports 'eye-lookup-render-report.json'),
    (Join-Path $reports 'local-material-render-report.json'),
    (Join-Path $reports 'standard-composition-gpu-report.json'),
    (Join-Path $reports 'face-lighting-gpu-report.json'),
    (Join-Path $reports 'outline-gpu-report.json'),
    (Join-Path $reports 'eye-lighting-gpu-report.json'),
    (Join-Path $reports 'standard-forward-render-report.json'),
    (Join-Path $reports 'eye-forward-render-report.json'),
    (Join-Path $reports 'face-composition-gpu-report.json'),
    (Join-Path $reports 'face-forward-render-report.json'),
    (Join-Path $reports 'matcap-stage-gpu-report.json'),
    (Join-Path $reports 'matcap-stage-render-report.json'),
    (Join-Path $reports 'asset-base-render-report.json'),
    (Join-Path $reports 'vertex-additional-gpu-report.json'),
    (Join-Path $reports 'vertex-additional-render-report.json'),
    (Join-Path $reports 'shadow-caster-geometry-gpu-report.json')
)) {
    if (-not (Test-Path -LiteralPath $reportFile) -or (Get-Item -LiteralPath $reportFile).LastWriteTimeUtc -lt $runStartedUtc) {
        throw "This run did not produce a fresh qualification report: $reportFile"
    }
}
$editor = Get-Content -LiteralPath 'D:\ZZZ_unpack\work\render-validation\unity-editor-report.json' -Raw | ConvertFrom-Json
$gpu = Get-Content -LiteralPath (Join-Path $reports 'standard-surface-gpu-report.json') -Raw | ConvertFrom-Json
$render = Get-Content -LiteralPath (Join-Path $reports 'standard-surface-render-report.json') -Raw | ConvertFrom-Json
$passes = Get-Content -LiteralPath (Join-Path $reports 'standard-surface-pass-report.json') -Raw | ConvertFrom-Json
$baseColor = Get-Content -LiteralPath (Join-Path $reports 'base-color-gpu-report.json') -Raw | ConvertFrom-Json
$lighting = Get-Content -LiteralPath (Join-Path $reports 'standard-lighting-gpu-report.json') -Raw | ConvertFrom-Json
$matcap = Get-Content -LiteralPath (Join-Path $reports 'matcap-gpu-report.json') -Raw | ConvertFrom-Json
$faceEye = Get-Content -LiteralPath (Join-Path $reports 'face-eye-surface-gpu-report.json') -Raw | ConvertFrom-Json
$eyeRender = Get-Content -LiteralPath (Join-Path $reports 'eye-lookup-render-report.json') -Raw | ConvertFrom-Json
$localRender = Get-Content -LiteralPath (Join-Path $reports 'local-material-render-report.json') -Raw | ConvertFrom-Json
$composition = Get-Content -LiteralPath (Join-Path $reports 'standard-composition-gpu-report.json') -Raw | ConvertFrom-Json
$faceLighting = Get-Content -LiteralPath (Join-Path $reports 'face-lighting-gpu-report.json') -Raw | ConvertFrom-Json
$outline = Get-Content -LiteralPath (Join-Path $reports 'outline-gpu-report.json') -Raw | ConvertFrom-Json
$eyeLighting = Get-Content -LiteralPath (Join-Path $reports 'eye-lighting-gpu-report.json') -Raw | ConvertFrom-Json
$standardForward = Get-Content -LiteralPath (Join-Path $reports 'standard-forward-render-report.json') -Raw | ConvertFrom-Json
$eyeForward = Get-Content -LiteralPath (Join-Path $reports 'eye-forward-render-report.json') -Raw | ConvertFrom-Json
$faceComposition = Get-Content -LiteralPath (Join-Path $reports 'face-composition-gpu-report.json') -Raw | ConvertFrom-Json
$faceForward = Get-Content -LiteralPath (Join-Path $reports 'face-forward-render-report.json') -Raw | ConvertFrom-Json
$matcapStage = Get-Content -LiteralPath (Join-Path $reports 'matcap-stage-gpu-report.json') -Raw | ConvertFrom-Json
$matcapStageRender = Get-Content -LiteralPath (Join-Path $reports 'matcap-stage-render-report.json') -Raw | ConvertFrom-Json
$assetBaseRender = Get-Content -LiteralPath (Join-Path $reports 'asset-base-render-report.json') -Raw | ConvertFrom-Json
$vertexAdditional = Get-Content -LiteralPath (Join-Path $reports 'vertex-additional-gpu-report.json') -Raw | ConvertFrom-Json
$vertexAdditionalRender = Get-Content -LiteralPath (Join-Path $reports 'vertex-additional-render-report.json') -Raw | ConvertFrom-Json
$shadowCasterGeometry = Get-Content -LiteralPath (Join-Path $reports 'shadow-caster-geometry-gpu-report.json') -Raw | ConvertFrom-Json
if ($editor.status -ne 'passed-feature-free-editor-validation' -or
    $gpu.status -ne 'passed-standard-surface-gpu-numeric-validation' -or
    $render.status -ne 'passed-standard-surface-render-integration' -or
    $passes.status -ne 'passed-standard-production-pass-validation' -or
    $baseColor.status -ne 'passed-base-color-gpu-validation' -or
    $lighting.status -ne 'passed-standard-lighting-gpu-numeric-validation' -or
    $matcap.status -ne 'passed-matcap-local-gpu-numeric-validation' -or
    $faceEye.status -ne 'passed-face-eye-surface-gpu-numeric-validation' -or
    $eyeRender.status -ne 'passed-eye-lookup-production-render-validation' -or
    $localRender.status -ne 'passed-local-material-production-render-validation' -or
    $composition.status -ne 'passed-standard-composition-gpu-numeric-validation' -or
    $faceLighting.status -ne 'passed-face-lighting-gpu-numeric-validation' -or
    $outline.status -ne 'passed-ordinary-outline-local-gpu-numeric-validation' -or
    $eyeLighting.status -ne 'passed-eye-lighting-gpu-numeric-validation' -or
    $standardForward.status -ne 'passed-standard-supplied-forward-render-validation' -or
    $eyeForward.status -ne 'passed-eye-supplied-forward-render-validation' -or
    $faceComposition.status -ne 'passed-face-composition-gpu-numeric-validation' -or
    $faceForward.status -ne 'passed-face-supplied-forward-render-validation' -or
    $matcapStage.status -ne 'passed-matcap-stage-gpu-numeric-validation' -or
    $matcapStageRender.status -ne 'passed-matcap-stage-forward-render-validation' -or
    $assetBaseRender.status -ne 'passed-asset-local-base-render-validation' -or
    $vertexAdditional.status -ne 'passed-vertex-additional-lighting-gpu-numeric-validation' -or
    $vertexAdditionalRender.status -ne 'passed-vertex-additional-forward-render-validation' -or
    $shadowCasterGeometry.status -ne 'passed-shadow-caster-geometry-gpu-numeric-validation') {
    throw "One or more material qualification reports did not pass. Inspect $reports"
}
Write-Output "Standard material inputs qualified: $($gpu.sampleCount) GPU samples, $($render.checks.Count) render checks, $($passes.normalFixtures) normal and $($passes.cutoutPassFixtures) cutout pass fixtures, Renderer Features $($render.rendererFeatures)."
Write-Output "Local kernels qualified: overlay $($baseColor.sampleCount), region/specular $($lighting.sampleCount), MatCap $($matcap.sampleCount), Face/Eye $($faceEye.sampleCount); Eye vertex lookup production pass passed."
Write-Output "Composition kernels qualified: Standard $($composition.sampleCount), Face $($faceLighting.sampleCount), outline geometry $($outline.sampleCount); external producers remain unavailable."
Write-Output "Eye complete explicit-input chain qualified: $($eyeLighting.sampleCount) cases, with native fog/weather/premultiply; external producers remain unavailable."
Write-Output "Production Standard supplied-value Forward passed: $($standardForward.regionColorFixtures) region fixtures; qualified native mask remains $($standardForward.qualifiedNativeMask)."
Write-Output "Production Eye supplied-value Forward passed: qualified native mask remains $($eyeForward.qualifiedNativeMask)."
Write-Output "Complete Face explicit-input chain passed: $($faceComposition.sampleCount) cases; actual supplied Face Forward passed with qualified native mask $($faceForward.qualifiedNativeMask)."
Write-Output "Complete supplied MatCap stage passed: $($matcapStage.sampleCount) cases; native array/table producers remain unavailable."
Write-Output "Actual supplied Texture2DArray MatCap Forward passed; native layer/table construction remains unqualified."
Write-Output "Actual asset-local base color Forward passed; unresolved requested overlay and native global producers remain unavailable."
Write-Output "Native vertex additional-light supplied-record math passed: $($vertexAdditional.sampleCount) GPU cases; runtime record/count production remains unavailable."
Write-Output "Actual vertex additional-light Forward transport passed across Standard/Eye/Face; native count/record/global producers remain unavailable."
Write-Output "Native supplied ShadowCaster vertex geometry passed: $($shadowCasterGeometry.sampleCount) GPU cases; actual native shadow producers remain unavailable."
