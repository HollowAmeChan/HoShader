[CmdletBinding()]
param(
    [string]$Project = (Join-Path $PSScriptRoot '..\UnityProject'),
    [string]$SourceManifest = (Join-Path $PSScriptRoot '..\Research\MC1Integration_20261115\endminf-mc1-prepared.json'),
    [string]$Plugin = 'D:\Unity_Project\Warudo\Assets\Warudo\Plugins\MagicaCloth',
    [string]$Resources = 'D:\Unity_Project\Warudo\Assets\MagicaCloth\Res',
    [string]$ManifestOutput,
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
$arguments = @((Join-Path $PSScriptRoot 'prepare_mc1_preview.py'), '--project', $Project,
    '--source-manifest', $SourceManifest, '--plugin', $Plugin, '--resources', $Resources)
if ($ManifestOutput) { $arguments += @('--manifest-output', $ManifestOutput) }
if ($Install) { $arguments += '--install' }
& python @arguments
if ($LASTEXITCODE -ne 0) { throw "MC1 preparation failed with exit code $LASTEXITCODE" }
