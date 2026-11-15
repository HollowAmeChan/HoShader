param(
    [ValidateSet('Preflight','Plan','Install','CpuCompile','BuildScene','RunBatch')]
    [string]$Action = 'Plan',
    [string]$DatasetRoot,
    [string]$DatasetManifest,
    [string]$ProjectPath,
    [string]$PackageRoot,
    [string]$UnityEditor,
    [string]$VendorAssemblyDirectory,
    [string]$ReportPath,
    [string]$LogFile
)
$ErrorActionPreference = 'Stop'
$nativePreviewRoot = Split-Path $PSScriptRoot -Parent
$repoRoot = (Resolve-Path (Join-Path $nativePreviewRoot '../../..')).Path
$tool = Join-Path $PSScriptRoot 'native_preview.py'
if (-not $PackageRoot) { $PackageRoot = Join-Path $repoRoot 'ZMD_URP' }
if ($Action -eq 'CpuCompile') {
    if (-not $UnityEditor -or -not $VendorAssemblyDirectory) { throw 'CpuCompile requires UnityEditor and VendorAssemblyDirectory.' }
    $managed = Join-Path (Split-Path $UnityEditor -Parent) 'Data/Managed/UnityEngine'
    & dotnet build (Join-Path $nativePreviewRoot 'Compile/NativePreview.Editor.csproj') --nologo "-p:UnityManagedDir=$managed" "-p:VendorAssemblyDir=$VendorAssemblyDirectory" -v:quiet
    if ($LASTEXITCODE -ne 0) { throw "Independent CPU compilation failed with exit $LASTEXITCODE." }
    return
}
if (-not $DatasetRoot) { throw 'An external DatasetRoot is required.' }
if (-not $DatasetManifest) { $DatasetManifest = Join-Path $DatasetRoot 'dataset-manifest.json' }
$arguments = @($tool)
switch ($Action) {
    'Preflight' { $arguments += 'preflight' }
    'Plan' { $arguments += 'plan' }
    'Install' { $arguments += 'install' }
    default { $arguments += 'preflight' }
}
$arguments += @('--dataset-root', $DatasetRoot, '--manifest', $DatasetManifest)
if ($Action -in @('Plan','Install')) {
    if (-not $ProjectPath) { throw 'Plan/Install requires an explicit new isolated ProjectPath.' }
    $arguments += @('--project', $ProjectPath, '--package-root', $PackageRoot)
}
if ($ReportPath) { $arguments += @('--report', $ReportPath) }
& python @arguments
if ($LASTEXITCODE -ne 0) { throw "NativePreview CPU preflight/bootstrap failed with exit $LASTEXITCODE." }
if ($Action -notin @('BuildScene','RunBatch')) { return }
if (-not $ProjectPath -or -not $UnityEditor -or -not $LogFile) { throw 'Unity actions require explicit ProjectPath, UnityEditor and fresh LogFile.' }
if (Test-Path -LiteralPath $LogFile) { throw 'A fresh Unity log path is required.' }
$launch = Get-Content -LiteralPath (Join-Path $ProjectPath '.nativepreview/launch.json') -Raw | ConvertFrom-Json
if ($launch.schema -ne 'endfield-native-preview-local-launch-v1' -or -not $launch.editorPreviewOnly -or $launch.playerSupported) { throw 'A pinned generated Editor-only project is required.' }
$method = if ($Action -eq 'BuildScene') { 'BuildSceneOnly' } else { 'RunBatch' }
$hiddenRunner = Join-Path $PSScriptRoot 'run_hidden_preview.py'
if (-not (Test-Path -LiteralPath $hiddenRunner)) { throw 'Install the coherent hidden-runner source pair before invoking Unity.' }
# This subprocess launches Unity with STARTUPINFO/SW_HIDE + CREATE_NO_WINDOW,
# guards every existing Unity editor, and waits for the actual editor PID.
& python $hiddenRunner --unity-editor $UnityEditor --project $ProjectPath --action $method --log $LogFile
if ($LASTEXITCODE -ne 0) { throw "NativePreview hidden Unity action failed with exit $LASTEXITCODE. See $LogFile.execution.json" }
