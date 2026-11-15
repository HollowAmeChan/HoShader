[CmdletBinding()]
param(
    [string]$UnpackRoot = 'D:\ZMD_unpack',
    [Parameter(Mandatory=$true)][string]$BuildRoot,
    [Parameter(Mandatory=$true)][string]$HitReport,
    [Parameter(Mandatory=$true)][string]$CharacterToken,
    [Parameter(Mandatory=$true)][string]$VfsRoot,
    [Parameter(Mandatory=$true)][string]$HierarchyClosure,
    [string]$ClipExcludeRegex = '^(A_fx_|P_)',
    [string]$Python = 'python',
    [string]$Output = ''
)
$ErrorActionPreference = 'Stop'
# Reuse the version-aware, checksum-verifying unpack workspace tools. Never
# reimplement VFS decryption or ACL decoding inside the rendering package.
function Resolve-RawMotionOutput([string]$Candidate, [string]$PackageRoot) {
    $full = [IO.Path]::GetFullPath($Candidate).TrimEnd('\', '/')
    # Output permission is independent of the configurable tool/build roots.
    # A mistaken BuildRoot must not turn another production UPM into raw storage.
    $allowedRoots = @(
        'D:\ZMD_unpack\work',
        'D:\ZMD_unpack\output',
        (Join-Path ([IO.Path]::GetFullPath($PackageRoot)) 'Tests~\RawMotions~')
    )
    $allowed = $false
    foreach ($root in $allowedRoots) {
        $prefix = [IO.Path]::GetFullPath($root).TrimEnd('\', '/') + '\'
        if ($full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
            $allowed = $true
            break
        }
    }
    if (!$allowed) {
        throw 'Raw motion output must be a new child directory under D:\ZMD_unpack\work, D:\ZMD_unpack\output, or this package Tests~\RawMotions~. Production UPM/source/documentation paths are forbidden.'
    }
    # FullPath resolves dot segments; reparse ancestors are rejected so a
    # symlink/junction cannot redirect an allowed lexical path into source assets.
    $ancestor = $full
    while ($ancestor) {
        if (Test-Path -LiteralPath $ancestor) {
            $item = Get-Item -LiteralPath $ancestor -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Raw motion output cannot cross a reparse point: $ancestor"
            }
        }
        $ancestor = [IO.Path]::GetDirectoryName($ancestor)
    }
    return $full
}
$UnpackRoot = (Resolve-Path -LiteralPath $UnpackRoot).Path
$BuildRoot = (Resolve-Path -LiteralPath $BuildRoot).Path
$HitReport = (Resolve-Path -LiteralPath $HitReport).Path
$VfsRoot = (Resolve-Path -LiteralPath $VfsRoot).Path
$HierarchyClosure = (Resolve-Path -LiteralPath $HierarchyClosure).Path
if (!$Output) { $Output = Join-Path $BuildRoot ('animations\viewer_' + $CharacterToken + '_' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$package = [IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent)).TrimEnd('\')
$Output = Resolve-RawMotionOutput $Output $package
if (Test-Path -LiteralPath $Output) { throw 'Choose a fresh output directory; previous extraction evidence is preserved.' }
New-Item -ItemType Directory -Path $Output -Force | Out-Null
$map = Join-Path $Output 'animation_bundle_map.json'
$names = Join-Path $Output 'animation_bundles.txt'
$bundles = Join-Path $Output 'source_bundles'
$clips = Join-Path $Output 'clips'
& $Python (Join-Path $UnpackRoot 'scripts\map_character_animation_bundles.py') --hit-report $HitReport --character $CharacterToken --output $map --bundle-list $names
if ($LASTEXITCODE -ne 0) { throw 'Animation Bundle discovery failed.' }
& $Python (Join-Path $UnpackRoot 'scripts\extract_vfs_files.py') --vfs $VfsRoot --all-groups --names $names --output $bundles --require-all
if ($LASTEXITCODE -ne 0) { throw 'Version-aware VFS extraction / MD5 verification failed.' }
& (Join-Path $UnpackRoot 'scripts\export_endfield_character.ps1') -BundlePath $bundles -AdditionalBundlePath $HierarchyClosure -OutputPath $clips -CharacterToken $CharacterToken -ClipExcludeRegex $ClipExcludeRegex
& $Python (Join-Path $PSScriptRoot 'catalog_extracted_motions.py') --export-report (Join-Path $clips 'export_report.json') --character $CharacterToken --source-build (Split-Path $BuildRoot -Leaf) --output (Join-Path $Output 'motion-catalog.json')
if ($LASTEXITCODE -ne 0) { throw 'Extracted motion catalog validation failed.' }
Write-Output "Extracted source motion catalog: $(Join-Path $Output 'motion-catalog.json')"
Write-Output 'Extraction is not Unity bind-space validation. Only verified motion importer output belongs in the playable viewer list.'
