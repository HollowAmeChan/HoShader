[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$WorkspacePath,
    [Parameter(Mandatory = $true)][string]$UnityProjectPath,
    [Parameter(Mandatory = $true)][string]$DestinationName,
    [string]$MotionManifestPath,
    [string[]]$MotionNames,
    [string]$StrictModelPath,
    [string]$StrictModelReportPath,
    [string]$RendererSlotsPath,
    [string]$NativeMeshStreamsPath,
    [string]$OriginalTexturesPath,
    [switch]$PlanOnly
)

$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path -LiteralPath $WorkspacePath).Path
$project = (Resolve-Path -LiteralPath $UnityProjectPath).Path
if ($DestinationName -notmatch '^[A-Za-z0-9][A-Za-z0-9_-]*$' -or
    $DestinationName -match '^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$') {
    throw "DestinationName must be a single character asset directory name: $DestinationName"
}
$destination = Join-Path $project "Assets\EndfieldLocal\$DestinationName"
$assetRoot = "Assets/EndfieldLocal/$DestinationName"
$plan = [ordered]@{}
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Read-JsonFile([string]$Path) {
    Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
}

function Resolve-Source([string]$Path, [string]$BasePath, [switch]$Directory) {
    if (-not $Path) { throw "Source path is missing in $BasePath" }
    if (-not [IO.Path]::IsPathRooted($Path)) { $Path = Join-Path $BasePath $Path }
    $item = Get-Item -LiteralPath $Path
    if ($item.PSIsContainer -ne $Directory.IsPresent) { throw "Unexpected source type: $Path" }
    $item.FullName
}

function Get-ChildPath([string]$Parent, [string]$Path) {
    $prefix = $Parent.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    $fullPath = [IO.Path]::GetFullPath((Join-Path $Parent $Path))
    if (-not $fullPath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Path escapes $Parent : $Path"
    }
    $fullPath
}

function Assert-Digest([string]$Path, [long]$Bytes, [string]$ExpectedHash) {
    if ($ExpectedHash -notmatch '^[0-9a-fA-F]{64}$' -or
        (Get-Item -LiteralPath $Path).Length -ne $Bytes -or
        (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $ExpectedHash) {
        throw "Source size or SHA256 does not match its report: $Path"
    }
}

function Add-PlannedFile([string]$Source, [string]$RelativeTarget, [string]$Hash) {
    if (-not $Hash) { $Hash = (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash }
    $target = Get-ChildPath $destination $RelativeTarget
    if ($plan.Contains($target)) {
        if ($plan[$target].Hash -ne $Hash) { throw "Multiple sources target $target" }
        return
    }
    $plan[$target] = @{ Source = $Source; Hash = $Hash; Bytes = (Get-Item -LiteralPath $Source).Length }
}

function Add-PlannedJson([string]$RelativeTarget, $Value) {
    $target = Get-ChildPath $destination $RelativeTarget
    if ($plan.Contains($target)) { throw "Multiple sources target $target" }
    $data = $utf8.GetBytes(($Value | ConvertTo-Json -Depth 32) + [Environment]::NewLine)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hash = [BitConverter]::ToString($sha.ComputeHash($data)).Replace('-', '') }
    finally { $sha.Dispose() }
    $plan[$target] = @{ Data = $data; Hash = $hash; Bytes = $data.LongLength }
}

$workspaceJsonPath = Resolve-Source 'workspace.json' $workspace
$auditPath = Resolve-Source 'reports/model_contract_audit.json' $workspace
$workspaceJson = Read-JsonFile $workspaceJsonPath
$audit = Read-JsonFile $auditPath
$identity = $workspaceJson.character
if ($workspaceJson.schema -ne 'endfield-character-workspace-v1' -or
    $workspaceJson.contracts.model_materialized -ne $true -or
    $audit.schema -ne 'endfield-model-contract-audit-v1' -or $audit.passed -ne $true -or
    -not $identity.id -or -not $identity.build_id -or -not $identity.model_root_name -or -not $identity.model_path_id -or
    $audit.expected.root_name -cne $identity.model_root_name -or
    [long]$audit.expected.path_id -ne [long]$identity.model_path_id -or
    [long]$audit.selected.path_id -ne [long]$identity.model_path_id) {
    throw "Workspace model contract did not pass: $workspace"
}
$model = $workspaceJson.assets.model
$modelReport = Resolve-Source $model.report $workspace
$modelExportReport = Join-Path (Split-Path -Parent $modelReport) 'model_export_report.json'
$modelReportJson = Read-JsonFile $(if (Test-Path -LiteralPath $modelExportReport -PathType Leaf) { $modelExportReport } else { $modelReport })
$originalModel = Resolve-Source $model.fbx $workspace
$sourceModel = $originalModel
$sourceMaterials = Resolve-Source $model.material_properties $workspace
$materialDocument = Read-JsonFile $sourceMaterials
if ($materialDocument.schema -ne 'endfield-material-properties-v2' -or -not $materialDocument.materials) {
    throw "Material property source is invalid: $sourceMaterials"
}
$sourceTextures = Split-Path -Parent $originalModel
$strictReport = $null
if (-not $StrictModelPath) { $StrictModelPath = $model.strict_bindrest_fbx }
if (-not $StrictModelReportPath) { $StrictModelReportPath = $model.strict_bindrest_report }
if ($StrictModelPath -or $StrictModelReportPath) {
    $sourceModel = Resolve-Source $StrictModelPath $workspace
    $strictReport = Resolve-Source $StrictModelReportPath $workspace
    $report = Read-JsonFile $strictReport
    if ($report.schema -ne 'endfield-skin-binding-repair-v1' -or $report.status -ne 'passed' -or
        $report.source.root_name -cne $identity.model_root_name -or
        [long]$report.source.root_path_id -ne [long]$identity.model_path_id) {
        throw "Strict model report does not match the passed workspace model: $strictReport"
    }
    Assert-Digest $sourceModel $report.export.bytes $report.export.sha256
    Add-PlannedFile $strictReport 'skin_binding_repair_report.json'
}
$modelHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $sourceModel).Hash
Add-PlannedFile $sourceModel 'model.fbx' $modelHash
Add-PlannedFile $sourceMaterials 'material_properties.json'
Add-PlannedFile $workspaceJsonPath 'workspace.json'
Add-PlannedFile $auditPath 'model_contract_audit.json'

$textures = @(Get-ChildItem -LiteralPath $sourceTextures -File -Filter '*.png' | Sort-Object Name)
foreach ($texture in $textures) { Add-PlannedFile $texture.FullName "SourceTextures/$($texture.Name)" }

if (-not $RendererSlotsPath) {
    $RendererSlotsPath = $model.renderer_material_slots
    if (-not $RendererSlotsPath -and $model.prefab_evidence) {
        $evidence = [string]$model.prefab_evidence
        if (-not [IO.Path]::IsPathRooted($evidence)) { $evidence = Join-Path $workspace $evidence }
        $candidate = Join-Path (Split-Path -Parent $evidence) 'renderer-material-slots.json'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $RendererSlotsPath = $candidate }
    }
}
$rendererCount = 0
if ($RendererSlotsPath) {
    $rendererSource = Resolve-Source $RendererSlotsPath $workspace
    $renderers = (Read-JsonFile $rendererSource).renderers
    if (-not $renderers -or @($renderers | Group-Object path | Where-Object Count -gt 1).Count -gt 0) {
        throw "Empty or ambiguous renderer material slots: $rendererSource"
    }
    $rendererCount = $renderers.Count
    Add-PlannedFile $rendererSource 'renderer-material-slots.json'
}

function Add-MeshPayload($Payload, [string]$MeshDirectory) {
    if (-not $Payload) { return }
    $source = Resolve-Source $Payload.path $MeshDirectory
    $prefix = $MeshDirectory.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $source.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Mesh payload is outside its manifest directory: $source"
    }
    $relative = 'NativeMeshStreams/' + $source.Substring($prefix.Length).Replace('\', '/')
    Assert-Digest $source $Payload.bytes $Payload.sha256
    Add-PlannedFile $source $relative $Payload.sha256
    $Payload.path = "$assetRoot/$relative"
}

if (-not $NativeMeshStreamsPath) { $NativeMeshStreamsPath = $model.native_mesh_streams }
$meshCount = 0
if ($NativeMeshStreamsPath) {
    $nativeSource = Resolve-Source $NativeMeshStreamsPath $workspace
    $nativeDirectory = Split-Path -Parent $nativeSource
    $native = Read-JsonFile $nativeSource
    if ($native.schema -ne 'endfield-original-mesh-streams-v1' -or -not $native.meshes) {
        throw "Native mesh manifest is invalid: $nativeSource"
    }
    $meshCount = $native.meshes.Count
    foreach ($mesh in $native.meshes) {
        if (-not $mesh.rendererPath.StartsWith("$($identity.model_root_name)/", [StringComparison]::Ordinal)) {
            throw "Native mesh renderer belongs to a different model: $($mesh.rendererPath)"
        }
        foreach ($field in @('positions', 'normals', 'packed', 'colors', 'tangents', 'indices')) {
            Add-MeshPayload $mesh.$field $nativeDirectory
        }
        foreach ($channel in $mesh.uv) { Add-MeshPayload $channel.payload $nativeDirectory }
    }
    Add-PlannedJson 'NativeMeshStreams/native-mesh-streams.json' $native
}

function Assert-TextureMips([string]$Path, $Texture) {
    $stream = [IO.File]::OpenRead($Path)
    $reader = New-Object IO.BinaryReader($stream)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $offset = 0L
        $level = 0
        foreach ($mip in $Texture.mips) {
            if ($mip.level -ne $level -or $mip.offset -ne $offset -or $mip.bytes -le 0 -or
                $mip.bytes -gt ($stream.Length - $offset)) { throw "Invalid mip range in $Path" }
            $bytes = $reader.ReadBytes($mip.bytes)
            $hash = [BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-', '')
            if ($hash -ne $mip.sha256) { throw "Source mip SHA256 does not match its report: $Path level $level" }
            $offset += $mip.bytes
            $level++
        }
        if ($offset -ne $stream.Length -or $level -ne $Texture.mipCount) {
            throw "Source mip count or payload length does not match its report: $Path"
        }
    }
    finally {
        $sha.Dispose()
        $reader.Dispose()
    }
}

$payloadSource = $settingsSource = $null
if ($OriginalTexturesPath) {
    $textureDirectory = Resolve-Source $OriginalTexturesPath $workspace -Directory
    $payloadSource = Resolve-Source 'unity_texture_payloads.json' $textureDirectory
    $settingsSource = Resolve-Source 'unity_resource_settings.json' $textureDirectory
} elseif ($model.unity_texture_payloads -or $model.unity_resource_settings) {
    $payloadSource = Resolve-Source $model.unity_texture_payloads $workspace
    $settingsSource = Resolve-Source $model.unity_resource_settings $workspace
}
$originalTextureCount = $mipCount = 0
if ($payloadSource) {
    $textureDirectory = Split-Path -Parent $payloadSource
    $payloads = Read-JsonFile $payloadSource
    $settings = Read-JsonFile $settingsSource
    if ($payloads.schema -ne 'endfield-unity-texture-payloads-v1' -or
        $settings.schema -ne 'endfield-unity-resource-settings-v1' -or
        $payloads.sourceBuild -cne $identity.build_id -or $settings.sourceBuild -cne $identity.build_id -or
        $payloads.failures -ne 0 -or -not $payloads.textures -or $payloads.exported -ne $payloads.textures.Count) {
        throw "Texture export did not pass for the workspace build: $payloadSource"
    }
    $textureSettings = @{}
    foreach ($setting in $settings.textures) {
        if (-not $setting.name -or $textureSettings.ContainsKey($setting.name)) {
            throw "Invalid or duplicate texture settings entry: $($setting.name)"
        }
        $textureSettings[$setting.name] = $setting
    }
    $textureNames = @{}
    foreach ($texture in $payloads.textures) {
        $relative = [string]$texture.relativePath
        $setting = $textureSettings[$texture.name]
        if ($texture.status -ne 'exported' -or $relative -notmatch '^RawTextures/[^/\\:]+\.bytes$' -or
            $textureNames.ContainsKey($texture.name) -or -not $setting -or
            $texture.width -ne $setting.width -or $texture.height -ne $setting.height -or
            $texture.format -ne $setting.sourceFormat -or $texture.mipCount -ne $setting.sourceMipCount -or
            $texture.sRGB -ne $setting.sRGB) {
            throw "Invalid original texture export: $($texture.name)"
        }
        $textureNames[$texture.name] = $true
        $source = Get-ChildPath $textureDirectory $relative
        Assert-Digest $source $texture.bytes $texture.sha256
        Assert-TextureMips $source $texture
        Add-PlannedFile $source ('OriginalTextures/' + $relative) $texture.sha256
        $mipCount += $texture.mipCount
    }
    $originalTextureCount = $payloads.textures.Count
    Add-PlannedFile $payloadSource 'OriginalTextures/unity_texture_payloads.json'
    Add-PlannedFile $settingsSource 'OriginalTextures/unity_resource_settings.json'
}

$animations = $workspaceJson.assets.animations
$sourceAnimations = Resolve-Source $animations.directory $workspace -Directory
$animationReport = Resolve-Source $animations.report $workspace
$exportReport = Read-JsonFile $animationReport
$exports = @($exportReport.exports)
if ($exportReport.failed_clip_count -gt 0 -or $animations.unknown_path_file_count -gt 0 -or
    $animations.nonfinite_value_file_count -gt 0) {
    throw "Workspace animation export or curve audit failed: $animationReport"
}
if ($animations.path_audit) {
    $pathAudit = Read-JsonFile (Resolve-Source $animations.path_audit $workspace)
    if ($pathAudit.unknown_path_file_count -ne 0 -or $pathAudit.nonfinite_value_file_count -ne 0 -or
        $pathAudit.animation_file_count -ne $exports.Count) {
        throw "Workspace animation path audit did not pass: $($animations.path_audit)"
    }
}
if ($PSBoundParameters.ContainsKey('MotionNames') -and $PSBoundParameters.ContainsKey('MotionManifestPath')) {
    throw 'Specify MotionNames or MotionManifestPath.'
}
if ($PSBoundParameters.ContainsKey('MotionNames')) {
    $selectedIds = @($MotionNames)
} else {
    $selectionPath = $null
    if ($PSBoundParameters.ContainsKey('MotionManifestPath')) {
        $selectionPath = Resolve-Source $MotionManifestPath (Get-Location).ProviderPath
    } elseif ($animations.preview_selection) {
        $selectionPath = Resolve-Source $animations.preview_selection $workspace
    }
    if ($selectionPath) {
        $selection = Read-JsonFile $selectionPath
        $selectedIds = @($selection.motions | ForEach-Object {
            if ($_.id) { [string]$_.id } elseif ($_.name) { [string]$_.name } else { throw 'Motion selection entry requires id or name.' }
        })
    } else {
        $selectedIds = @($exports | ForEach-Object { [string]$_.m_Name })
    }
}
if ($selectedIds.Count -eq 0 -or @($selectedIds | Group-Object | Where-Object Count -gt 1).Count -gt 0) {
    throw 'Choose at least one motion and list each name once.'
}
$stagedMotions = @(foreach ($name in $selectedIds) {
    $matches = @($exports | Where-Object m_Name -CEQ $name)
    if ($matches.Count -ne 1) { throw "Motion '$name' matched $($matches.Count) exports in $animationReport" }
    $entry = $matches[0]
    if ($entry.unknown_paths -gt 0 -or $entry.nonfinite_values -gt 0) { throw "Invalid clip curves: $name" }
    $source = Resolve-Source $entry.output $sourceAnimations
    $asset = 'RawMotions/' + (Split-Path -Leaf $source)
    $bytes = (Get-Item -LiteralPath $source).Length
    if ([IO.Path]::GetExtension($source) -ine '.anim' -or $bytes -le 0 -or ($entry.bytes -and $bytes -ne $entry.bytes)) {
        throw "Invalid clip export: $source"
    }
    $hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
    Add-PlannedFile $source $asset $hash
    [ordered]@{
        name = [string]$entry.m_Name
        asset = $asset
        bytes = $bytes
        sha256 = $hash
        pathId = [long]$entry.m_PathID
        sourceCab = [string]$entry.source_asset_file
        sourceBundle = [string]$entry.source_bundle
    }
})
Add-PlannedJson 'motion-manifest.json' ([ordered]@{
    schema = 'zmd-build-locked-motion-manifest-v2'
    characterId = [string]$identity.id
    displayName = [string]$identity.display_name
    buildId = [string]$identity.build_id
    root = [string]$identity.model_root_name
    pathId = [long]$identity.model_path_id
    selectedCount = $stagedMotions.Count
    motions = $stagedMotions
})

Add-PlannedJson 'stage-contract.json' ([ordered]@{
    schema = 'zmd-build-locked-stage-v2'
    workspace = $workspace
    characterId = [string]$identity.id
    buildId = [string]$identity.build_id
    root = [string]$identity.model_root_name
    pathId = [long]$identity.model_path_id
    model = [ordered]@{ source = $sourceModel; sha256 = $modelHash; report = $modelReport; strictReport = $strictReport }
    materialProperties = [ordered]@{ source = $sourceMaterials; materialCount = $materialDocument.materials.Count }
    textures = $textures.Count
    originalTextures = $originalTextureCount
    originalTextureMips = $mipCount
    nativeMeshes = $meshCount
    rendererSlots = $rendererCount
    animations = $stagedMotions.Count
})

$pending = @(foreach ($target in $plan.Keys) {
    $parent = Split-Path -Parent $target
    while ($parent -ne $project) {
        if (Test-Path -LiteralPath $parent) {
            $item = Get-Item -LiteralPath $parent
            if (-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw "Destination has an invalid parent: $parent"
            }
        }
        $parent = Split-Path -Parent $parent
    }
    if (Test-Path -LiteralPath $target) {
        $item = Get-Item -LiteralPath $target
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $plan[$target].Hash) {
            throw "Destination already contains different data: $target"
        }
    } else {
        $target
    }
})

if (-not $PlanOnly) {
    foreach ($target in $pending) {
        $file = $plan[$target]
        $parent = Split-Path -Parent $target
        [IO.Directory]::CreateDirectory($parent) | Out-Null
        $temporary = Join-Path $parent ('.stage-' + [Guid]::NewGuid().ToString('N') + '.tmp')
        try {
            if ($file.Source) { [IO.File]::Copy($file.Source, $temporary) }
            else { [IO.File]::WriteAllBytes($temporary, $file.Data) }
            Assert-Digest $temporary $file.Bytes $file.Hash
            [IO.File]::Move($temporary, $target)
        }
        finally {
            if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
        }
    }
}

$action = if ($PlanOnly) { 'Validated staging plan' } else { 'Staged build-locked workspace' }
Write-Host "$action : character=$($identity.id) clips=$($stagedMotions.Count) meshes=$meshCount renderers=$rendererCount pngs=$($textures.Count) originalTextures=$originalTextureCount mips=$mipCount files=$($plan.Count) pending=$($pending.Count) destination=$destination"
