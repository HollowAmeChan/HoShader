param(
    [string]$WorkspaceRoot = "D:\Unity_Fork\HoShader",
    [string]$InputRoot = "D:\ZZZ_unpack\extracted\3.3.0\XiaoZhao\native-run-03",
    [string]$ValidationRoot = "D:\ZZZ_unpack\work\blender-validation\XiaoZhao-native-run-05-final",
    [string]$ProjectRoot = "D:\Unity_Fork\HoShader\Tests~\ZZZ_URP\UnityProject"
)

$ErrorActionPreference = "Stop"
$projectAssets = Join-Path $ProjectRoot "Assets\ZZZPreview"
$fbxRoot = Join-Path $projectAssets "External\Fbx"
$textureRoot = Join-Path $projectAssets "External\NativeTextures"
$materialRoot = Join-Path $projectAssets "External\NativeMaterials"
$evidenceRoot = Join-Path $projectAssets "Evidence"
$editorSource = Join-Path $WorkspaceRoot "Tests~\ZZZ_URP\Editor\Source~"
$editorTarget = Join-Path $ProjectRoot "Assets\Editor"
$runtimeSource = Join-Path $WorkspaceRoot "Tests~\ZZZ_URP\Runtime~"
$runtimeTarget = Join-Path $projectAssets "Scripts"
# Fail before staging if Unity would silently ignore an authored source/meta pair.
$sourceGuids = @{}
foreach ($metaRoot in @((Join-Path $WorkspaceRoot 'ZZZ_URP'), $editorSource, $runtimeSource)) {
    foreach ($meta in Get-ChildItem -LiteralPath $metaRoot -Filter '*.meta' -Recurse -File) {
        $guidMatch = [regex]::Match((Get-Content -LiteralPath $meta.FullName -Raw), '(?m)^guid:\s*([0-9a-f]{32})[ \t]*\r?$')
        if (-not $guidMatch.Success) { throw "Invalid Unity source GUID: $($meta.FullName)" }
        $sourceGuid = $guidMatch.Groups[1].Value
        if ($sourceGuids.ContainsKey($sourceGuid)) { throw "Duplicate Unity source GUID: $($meta.FullName) and $($sourceGuids[$sourceGuid])" }
        $sourceGuids[$sourceGuid] = $meta.FullName
    }
}
$reportRoot = "D:\ZZZ_unpack\work\render-validation"
$packageManifest = Join-Path $ProjectRoot 'Packages\manifest.json'
if (Test-Path -LiteralPath $packageManifest) {
    $projectPackages = Get-Content -LiteralPath $packageManifest -Raw | ConvertFrom-Json
    if (-not $projectPackages.dependencies.'com.unity.modules.uielements') {
        $projectPackages.dependencies | Add-Member -NotePropertyName 'com.unity.modules.uielements' -NotePropertyValue '1.0.0'
        $projectPackages | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $packageManifest -Encoding utf8
    }
}

foreach ($directory in @($fbxRoot, $textureRoot, $materialRoot, $evidenceRoot, $editorTarget, $runtimeTarget, $reportRoot)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$fbx = Get-ChildItem -LiteralPath $InputRoot -Filter "Avatar_Female_Size00_XiaoZhao_Model.fbx" -File | Select-Object -First 1
if (-not $fbx) { throw "XiaoZhao FBX missing under $InputRoot" }
Copy-Item -LiteralPath $fbx.FullName -Destination $fbxRoot -Force
Get-ChildItem -LiteralPath $InputRoot -Filter "*.png" -File | Copy-Item -Destination $fbxRoot -Force
Copy-Item -LiteralPath (Join-Path $InputRoot "material-texture-bindings.json") -Destination $evidenceRoot -Force
Copy-Item -LiteralPath (Join-Path $InputRoot "source-to-stage.json") -Destination $evidenceRoot -Force
Copy-Item -LiteralPath (Join-Path $InputRoot "tool-manifest.json") -Destination $evidenceRoot -Force
Copy-Item -LiteralPath (Join-Path $InputRoot "loaded-cabs.json") -Destination $evidenceRoot -Force
Copy-Item -LiteralPath (Join-Path $InputRoot "converted-summary.json") -Destination $evidenceRoot -Force
Copy-Item -LiteralPath (Join-Path $ValidationRoot "blender-validation.json") -Destination $evidenceRoot -Force

$nativeSummary = Get-Content -LiteralPath "D:\ZZZ_unpack\work\render-prep\xiaozhao-material-summary.json" -Raw | ConvertFrom-Json
$nativeTextureById = @{}
foreach ($nativeTexture in $nativeSummary.rawTextureMetadata) { $nativeTextureById[[string]$nativeTexture.pathId] = $nativeTexture }
$nativeMaterialByName = @{}
foreach ($nativeMaterial in $nativeSummary.materialBinaryMetadata) { $nativeMaterialByName[[string]$nativeMaterial.name] = $nativeMaterial }

$textures = @{}
foreach ($jsonFile in Get-ChildItem -LiteralPath (Join-Path $InputRoot "textures") -Filter "*.json" -File) {
    $sidecar = Get-Content -LiteralPath $jsonFile.FullName -Raw | ConvertFrom-Json
    $stem = [IO.Path]::GetFileNameWithoutExtension($jsonFile.Name)
    $png = Join-Path $jsonFile.DirectoryName ($stem + ".png")
    if (-not (Test-Path -LiteralPath $png) -or (Get-Item -LiteralPath $png).Length -le 0) {
        throw "Native texture PNG missing or empty: $png"
    }
    $raw = Join-Path $jsonFile.DirectoryName ($stem + ".tex")
    if (-not (Test-Path -LiteralPath $raw) -or (Get-Item -LiteralPath $raw).Length -le 0) {
        throw "Native compressed texture payload missing or empty: $raw"
    }
    Copy-Item -LiteralPath $png -Destination $textureRoot -Force
    Copy-Item -LiteralPath $raw -Destination $textureRoot -Force
    Copy-Item -LiteralPath $jsonFile.FullName -Destination $textureRoot -Force
    Copy-Item -LiteralPath (Join-Path $jsonFile.DirectoryName ($stem + ".assetbin")) -Destination $textureRoot -Force
    $textures[[string]$sidecar.identity.pathId] = [ordered]@{
        name = $sidecar.identity.name
        pathId = [string]$sidecar.identity.pathId
        width = [int]$sidecar.width
        height = [int]$sidecar.height
        format = [string]$sidecar.format
        sourceMipCount = [int]$sidecar.mipCount
        png = ("Assets/ZZZPreview/External/NativeTextures/" + [IO.Path]::GetFileName($png))
        pngSha256 = (Get-FileHash -LiteralPath $png -Algorithm SHA256).Hash.ToLowerInvariant()
        pngBytes = (Get-Item -LiteralPath $png).Length
        rawPayload = ("Assets/ZZZPreview/External/NativeTextures/" + [IO.Path]::GetFileName($raw))
        rawPayloadSha256 = (Get-FileHash -LiteralPath $raw -Algorithm SHA256).Hash.ToLowerInvariant()
        rawPayloadBytes = (Get-Item -LiteralPath $raw).Length
        srgbKnown = $true
        srgb = [bool]$nativeTextureById[[string]$sidecar.identity.pathId].sRGB
        srgbDecision = "Source-observed m_ColorSpace=$($nativeTextureById[[string]$sidecar.identity.pathId].colorSpaceCode) ($($nativeTextureById[[string]$sidecar.identity.pathId].colorSpace)); assetbin SHA256=$($nativeTextureById[[string]$sidecar.identity.pathId].sourceAssetBinSha256)"
        sourceFilter = [string]$nativeTextureById[[string]$sidecar.identity.pathId].filterMode
        sourceWrapU = [string]$nativeTextureById[[string]$sidecar.identity.pathId].wrapUName
        sourceWrapV = [string]$nativeTextureById[[string]$sidecar.identity.pathId].wrapVName
        sourceAnisoLevel = [int]$nativeTextureById[[string]$sidecar.identity.pathId].anisoLevel
        sourceMipBias = [double]$nativeTextureById[[string]$sidecar.identity.pathId].mipBiasApplied
        sourceColorSpaceCode = [string]$nativeTextureById[[string]$sidecar.identity.pathId].colorSpaceCode
    }
}
if ($textures.Count -ne 18) { throw "Expected 18 unique native textures, found $($textures.Count)" }

$textureBindings = Get-Content -LiteralPath (Join-Path $InputRoot "material-texture-bindings.json") -Raw | ConvertFrom-Json
$materials = @()
foreach ($materialFile in Get-ChildItem -LiteralPath (Join-Path $InputRoot "materials") -Filter "*.json" -File) {
    $native = Get-Content -LiteralPath $materialFile.FullName -Raw | ConvertFrom-Json
    $recordBindings = @($textureBindings | Where-Object { $_.material.name -eq $native.m_Name })
    $identity = $recordBindings | Select-Object -First 1 -ExpandProperty material
    if (-not $identity -and $native.m_Name -eq 'MAT_HairShadow') {
        $objectList = Get-Content -LiteralPath (Join-Path $InputRoot 'objects.json') -Raw | ConvertFrom-Json
        $identity = @($objectList.files.objects | Where-Object { $_.identity.name -eq $native.m_Name })[0].identity
    }
    if (-not $identity) { throw "Missing material identity: $($native.m_Name)" }
    $binary = $nativeMaterialByName[[string]$native.m_Name]
    if (-not $binary) { throw "No raw material metadata for $($native.m_Name)" }
    $recordTextures = foreach ($property in $recordBindings) {
        $texture = $textures[[string]$property.texture.pathId]
        $nativeTexture = $nativeTextureById[[string]$property.texture.pathId]
        if (-not $texture) { throw "No audited Texture2D for $($identity.name).$($property.property)" }
        if (-not $nativeTexture) { throw "No native sampling metadata for $($identity.name).$($property.property)" }
        [ordered]@{
            property = [string]$property.property
            texturePathId = [string]$property.texture.pathId
            textureName = [string]$property.texture.name
            assetPath = $texture.png
            scale = @([double]$property.m_Scale.X, [double]$property.m_Scale.Y)
            offset = @([double]$property.m_Offset.X, [double]$property.m_Offset.Y)
            sampler = [ordered]@{ filter=$nativeTexture.filterMode; wrapU=$nativeTexture.wrapUName; wrapV=$nativeTexture.wrapVName; anisoLevel=$nativeTexture.anisoLevel; mipBias=$nativeTexture.mipBiasApplied; sourceAssetBinSha256=$nativeTexture.sourceAssetBinSha256 }
        }
    }
    $floatValues = foreach ($property in $native.m_SavedProperties.m_Floats.PSObject.Properties) {
        [ordered]@{ name = $property.Name; value = [double]$property.Value }
    }
    $colorValues = foreach ($property in $native.m_SavedProperties.m_Colors.PSObject.Properties) {
        [ordered]@{ name = $property.Name; r = [double]$property.Value.r; g = [double]$property.Value.g; b = [double]$property.Value.b; a = [double]$property.Value.a }
    }
    $materialDestination = Join-Path $materialRoot ($identity.name + "__" + $identity.pathId + ".json")
    $matcap = @($recordBindings | Where-Object { $_.property -like "_MatCapTex*" } | Select-Object -First 1)
    $matcapName = if ($matcap.Count) { [string]$matcap[0].texture.name } else { "" }
    $surfaceType = 0
    $surfaceBasis = "Opaque baseline; native render role is recorded separately from the preview adaptation."
    $blend = [ordered]@{ src=1; dst=0; zwrite=1; basis="Opaque feature-free baseline." }
    if ([string]$native.m_Name -eq "MAT_XiaoZhao_Hair_T") {
        $surfaceType = 4
        $surfaceBasis = "Alpha blend preview adaptation supported by native RENDERTYPE_HAIR keyword, queue 2100, and measured diffuse alpha; native blend state remains unknown."
        $blend = [ordered]@{ src=5; dst=10; zwrite=0; basis="Candidate straight-alpha state for preview only." }
    }
    Copy-Item -LiteralPath $materialFile.FullName -Destination $materialDestination -Force
    Copy-Item -LiteralPath (Join-Path $materialFile.DirectoryName ([IO.Path]::GetFileNameWithoutExtension($materialFile.Name) + ".assetbin")) -Destination $materialRoot -Force
    $materials += [ordered]@{
        name = [string]$identity.name
        pathId = [string]$identity.pathId
        cab = [string]$identity.cab
        source = [string]$identity.source
        containerOffset = [long]$identity.containerOffset
        shader = [string]$native.m_Shader.Name
        validKeywords = @($binary.validKeywords)
        customRenderQueue = [int]$binary.customRenderQueue
        enabledPassMask = [int]$binary.enabledPassMask
        disabledShaderPasses = @($binary.disabledShaderPasses)
        sourceMaterialBinSha256 = [string]$binary.sha256
        previewSurfaceType = $surfaceType
        previewSurfaceBasis = $surfaceBasis
        previewMatCapTexture = $matcapName
        previewMatCapStrength = [double]0.18
        previewBlendState = $blend
        nativeJson = "Assets/ZZZPreview/External/NativeMaterials/$([IO.Path]::GetFileName($materialDestination))"
        floats = @($floatValues)
        colors = @($colorValues)
        textureProperties = @($recordTextures)
    }
}
if ($materials.Count -ne 8) { throw "Expected 8 unique native materials, found $($materials.Count)" }

$manifest = [ordered]@{
    schemaVersion = 1
    gameVersion = "3.3.0"
    characterDisplayName = "照"
    characterResourceName = "XiaoZhao"
    sourceFbx = [ordered]@{
        assetPath = "Assets/ZZZPreview/External/Fbx/$($fbx.Name)"
        sourcePath = $fbx.FullName
        bytes = $fbx.Length
        sha256 = (Get-FileHash -LiteralPath $fbx.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    nativeSubmeshInputs = @(
        foreach ($sourceMesh in Get-ChildItem -LiteralPath (Join-Path $InputRoot "native-meshes") -Filter "*.mesh.json" -File) {
            $mesh = Get-Content -LiteralPath $sourceMesh.FullName -Raw | ConvertFrom-Json
            $meshName = [string]$mesh.identity.name -replace '^SeparateMesh_Avatar_Female_Size00_XiaoZhao_Model_', ''
            # Every visible surface needs native COLOR codes, including meshes with
            # a single material. The separate stencil caster has no UV0/UV2 and is
            # excluded from the current color path.
            if ($meshName -eq 'XiaoZhao_HairShadow') { continue }
            $materialSlots = switch -CaseSensitive ($meshName) {
                'XiaoZhao_Body_1' { @('MAT_XiaoZhao_Body_1'); break }
                'XiaoZhao_Body_2' { @('MAT_XiaoZhao_Body_2', 'MAT_XiaoZhao_Hair_T'); break }
                'XiaoZhao_Face' { @('MAT_XiaoZhao_Face', 'MAT_XiaoZhao_Eyebrows', 'MAT_XiaoZhao_Eye'); break }
                'XiaoZhao_Weapon' { @('MAT_XiaoZhao_Weapon'); break }
                default { throw "No verified multi-submesh material slots for $meshName" }
            }
            $submeshIndexTotal = ($mesh.m_SubMeshes | Measure-Object -Property indexCount -Sum).Sum
            if (($mesh.m_Indices.Count % 3) -ne 0 -or $mesh.m_SubMeshes.Count -ne $materialSlots.Count -or $submeshIndexTotal -ne $mesh.m_Indices.Count) {
                throw "Native submesh identity/count mismatch: $($sourceMesh.FullName)"
            }
            $evidenceName = "native-$($meshName.ToLowerInvariant())-submeshes.json"
            $nativeMeshEvidence = Join-Path $evidenceRoot $evidenceName
            [ordered]@{
                schemaVersion = 1
                identity = $mesh.identity
                sourceJsonSha256 = (Get-FileHash -LiteralPath $sourceMesh.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
                sourceJsonPath = $sourceMesh.FullName
                vertexCount = [int]$mesh.m_VertexCount
                indexCount = [int]$mesh.m_Indices.Count
                vertices = @($mesh.m_Vertices)
                uv0 = @($mesh.m_UV0)
                uv1 = @($mesh.m_UV1)
                uv2 = @($mesh.m_UV2)
                uv3 = @($mesh.m_UV3)
                colors = @($mesh.m_Colors)
                indices = @($mesh.m_Indices)
                submeshes = @($mesh.m_SubMeshes | ForEach-Object {
                    [ordered]@{
                        firstByte = [long]$_.firstByte
                        indexCount = [int]$_.indexCount
                        baseVertex = [int]$_.baseVertex
                        firstVertex = [int]$_.firstVertex
                        vertexCount = [int]$_.vertexCount
                        topology = [string]$_.topology
                    }
                })
            } | ConvertTo-Json -Depth 16 | Set-Content -LiteralPath $nativeMeshEvidence -Encoding UTF8
            [ordered]@{
                meshName = $meshName
                relativeEvidencePath = "Assets/ZZZPreview/Evidence/$evidenceName"
                sha256 = (Get-FileHash -LiteralPath $nativeMeshEvidence -Algorithm SHA256).Hash.ToLowerInvariant()
                vertexCount = [int]$mesh.m_VertexCount
                indexCount = [int]$mesh.m_Indices.Count
                submeshIndexCounts = @($mesh.m_SubMeshes | ForEach-Object { [int]$_.indexCount })
                rendererMaterialSlots = @($materialSlots)
            }
        }
    )
    textures = @($textures.Values)
    materials = @($materials)
    roleAssignment = @(
        [ordered]@{ material = "MAT_XiaoZhao_Body_1"; surfaceType = 0; keywords = @("_MATCAP_ON"); queue = 2000 },
        [ordered]@{ material = "MAT_XiaoZhao_Body_2"; surfaceType = 0; keywords = @("_MATCAP_ON"); queue = -1 },
        [ordered]@{ material = "MAT_XiaoZhao_Face"; surfaceType = 0; keywords = @(); queue = -1 },
        [ordered]@{ material = "MAT_XiaoZhao_Eyebrows"; surfaceType = 0; keywords = @(); queue = 2050 },
        [ordered]@{ material = "MAT_XiaoZhao_Eye"; surfaceType = 0; keywords = @("_CHAR_ENABLE_ANY_HIT"); queue = 2001 },
        [ordered]@{ material = "MAT_XiaoZhao_Hair_T"; surfaceType = 4; keywords = @("_MATCAP_ON","_RENDERTYPE_HAIR"); queue = 2100; basis = "Alpha blend preview adaptation; source blend state remains unknown." },
        [ordered]@{ material = "MAT_HairShadow"; surfaceType = 0; keywords = @(); queue = -1 },
        [ordered]@{ material = "MAT_XiaoZhao_Weapon"; surfaceType = 0; keywords = @("_MATCAP_ON"); queue = 2000 }
    )
    excludedTexturePayloads = "Raw GPU payload .tex and native .assetbin stay in the ignored local project. The builder loads original texture compression/mips directly; imported PNGs are diagnostic only."
    rendererFeaturePolicy = "Unity-project UniversalRendererData must contain zero rendererFeatures."
}
$manifestPath = Join-Path $evidenceRoot "xiaozhao-unity-input.json"
$manifest | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

foreach ($file in Get-ChildItem -LiteralPath $editorSource -Filter "*.cs*" -File) {
    Copy-Item -LiteralPath $file.FullName -Destination $editorTarget -Force
}
foreach ($file in Get-ChildItem -LiteralPath $runtimeSource -Filter "*.cs*" -File) {
    Copy-Item -LiteralPath $file.FullName -Destination $runtimeTarget -Force
}
$uiTarget = Join-Path $projectAssets 'UI'
New-Item -ItemType Directory -Path $uiTarget -Force | Out-Null
Copy-Item -Path (Join-Path $runtimeSource 'UI\*') -Destination $uiTarget -Force
$validationSource = Join-Path $runtimeSource 'Validation'
if (Test-Path -LiteralPath $validationSource) {
    $validationTarget = Join-Path $projectAssets 'Validation'
    New-Item -ItemType Directory -Path $validationTarget -Force | Out-Null
    Copy-Item -Path (Join-Path $validationSource '*') -Destination $validationTarget -Force
}
$fontTarget = Join-Path $projectAssets 'External\Fonts'
New-Item -ItemType Directory -Path $fontTarget -Force | Out-Null
$fontSource = 'C:\Windows\Fonts\simhei.ttf'
if (Test-Path -LiteralPath $fontSource) {
    Copy-Item -LiteralPath $fontSource -Destination $fontTarget -Force
}

[pscustomobject]@{
    project = $ProjectRoot
    sourceFbxSha256 = $manifest.sourceFbx.sha256
    nativeTextureCount = $textures.Count
    nativeMaterialCount = $materials.Count
    materialTextureBindings = ($textureBindings | Measure-Object).Count
    importedRootPngCount = (Get-ChildItem -LiteralPath $fbxRoot -Filter "*.png" -File).Count
    rendererFeaturesExpected = 0
    manifest = $manifestPath
} | Format-List
