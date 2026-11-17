[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$WorkspacePath,
    [Parameter(Mandatory = $true)][string]$UnityProjectPath,
    [Parameter(Mandatory = $true)][string]$DestinationName,
    [string]$MotionManifestPath
)

$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path -LiteralPath $WorkspacePath).Path
$project = (Resolve-Path -LiteralPath $UnityProjectPath).Path
$workspaceJsonPath = Join-Path $workspace 'workspace.json'
$auditPath = Join-Path $workspace 'reports\model_contract_audit.json'
if (-not (Test-Path -LiteralPath $workspaceJsonPath) -or -not (Test-Path -LiteralPath $auditPath)) {
    throw "Workspace contract is incomplete: $workspace"
}
$workspaceJson = Get-Content -LiteralPath $workspaceJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
$audit = Get-Content -LiteralPath $auditPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($workspaceJson.schema -ne 'endfield-character-workspace-v1' -or
    $workspaceJson.contracts.model_materialized -ne $true -or
    $audit.schema -ne 'endfield-model-contract-audit-v1' -or $audit.passed -ne $true) {
    throw "Workspace model contract did not pass: $workspace"
}
$modelReport = Join-Path $workspace ([string]$workspaceJson.assets.model.report)
$modelReportJson = Get-Content -LiteralPath $modelReport -Raw -Encoding UTF8 | ConvertFrom-Json
$modelExportReport = Join-Path (Split-Path -Parent $modelReport) 'model_export_report.json'
if (Test-Path -LiteralPath $modelExportReport) {
    $modelReportJson = Get-Content -LiteralPath $modelExportReport -Raw -Encoding UTF8 | ConvertFrom-Json
}
$sourceModel = Join-Path $workspace ([string]$workspaceJson.assets.model.fbx)
$sourceMaterials = Join-Path $workspace ([string]$workspaceJson.assets.model.material_properties)
$sourceTextures = Split-Path -Parent $sourceModel
$sourceAnimations = Join-Path $workspace ([string]$workspaceJson.assets.animations.directory)
foreach ($path in @($sourceModel, $sourceMaterials, $sourceAnimations)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Workspace asset is missing: $path" }
}

$destination = Join-Path $project ("Assets\EndfieldLocal\" + $DestinationName)
New-Item -ItemType Directory -Force -Path $destination | Out-Null
foreach ($name in @('model.fbx', 'model.fbx.meta', 'material_properties.json', 'workspace.json', 'model_contract_audit.json', 'motion-manifest.json')) {
    $path = Join-Path $destination $name
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}
foreach ($name in @('SourceTextures', 'RawMotions')) {
    $path = Join-Path $destination $name
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
}
Copy-Item -LiteralPath $sourceModel -Destination (Join-Path $destination 'model.fbx')
Copy-Item -LiteralPath $sourceMaterials -Destination (Join-Path $destination 'material_properties.json')
Copy-Item -LiteralPath $workspaceJsonPath -Destination (Join-Path $destination 'workspace.json')
Copy-Item -LiteralPath $auditPath -Destination (Join-Path $destination 'model_contract_audit.json')

$textureDestination = Join-Path $destination 'SourceTextures'
New-Item -ItemType Directory -Force -Path $textureDestination | Out-Null
foreach ($texture in Get-ChildItem -LiteralPath $sourceTextures -File -Filter '*.png') {
    Copy-Item -LiteralPath $texture.FullName -Destination (Join-Path $textureDestination $texture.Name)
}

$motionDestination = Join-Path $destination 'RawMotions'
New-Item -ItemType Directory -Force -Path $motionDestination | Out-Null
$exports = @($null)
$animationReport = Join-Path $workspace ([string]$workspaceJson.assets.animations.report)
if (Test-Path -LiteralPath $animationReport) {
    $exports = @((Get-Content -LiteralPath $animationReport -Raw -Encoding UTF8 | ConvertFrom-Json).exports)
}
$selectedIds = @($exports | ForEach-Object { [string]$_.m_Name })
if ($MotionManifestPath) {
    $selection = Get-Content -LiteralPath (Resolve-Path -LiteralPath $MotionManifestPath) -Raw -Encoding UTF8 | ConvertFrom-Json
    $selectedIds = @($selection.motions | ForEach-Object {
        if ($_.id) { [string]$_.id } elseif ($_.name) { [string]$_.name }
    } | Where-Object { $_ })
}
$stagedMotions = @()
foreach ($entry in $exports) {
    if ($selectedIds -notcontains [string]$entry.m_Name) { continue }
    $sourceClip = [string]$entry.output
    if (-not (Test-Path -LiteralPath $sourceClip)) { throw "Animation export is missing: $sourceClip" }
    $fileName = Split-Path -Leaf $sourceClip
    Copy-Item -LiteralPath $sourceClip -Destination (Join-Path $motionDestination $fileName)
    $stagedMotions += [ordered]@{ name = [string]$entry.m_Name; asset = 'RawMotions/' + $fileName }
}
if ($stagedMotions.Count -eq 0) { throw "No animation clips matched the requested selection in $workspace" }

$manifest = [ordered]@{
    schema = 'zmd-build-locked-motion-manifest-v2'
    characterId = [string]$workspaceJson.character.id
    displayName = [string]$workspaceJson.character.display_name
    buildId = [string]$workspaceJson.character.build_id
    root = [string]$workspaceJson.character.model_root_name
    pathId = [long]$workspaceJson.character.model_path_id
    selectedCount = $stagedMotions.Count
    motions = $stagedMotions
}
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $destination 'motion-manifest.json') -Encoding UTF8

$contract = [ordered]@{
    schema = 'zmd-build-locked-stage-v2'
    workspace = $workspace
    characterId = [string]$workspaceJson.character.id
    buildId = [string]$workspaceJson.character.build_id
    root = [string]$workspaceJson.character.model_root_name
    pathId = [long]$workspaceJson.character.model_path_id
    model = [ordered]@{ source = $sourceModel; sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $sourceModel).Hash; report = $modelReport }
    materialProperties = [ordered]@{ source = $sourceMaterials; materialCount = @($modelReportJson.materials).Count }
    textures = (Get-ChildItem -LiteralPath $textureDestination -File -Filter '*.png').Count
    animations = $stagedMotions.Count
}
$contract | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $destination 'stage-contract.json') -Encoding UTF8
Write-Host "Staged build-locked workspace: character=$($workspaceJson.character.id) root=$($workspaceJson.character.model_root_name) clips=$($stagedMotions.Count) destination=$destination"
