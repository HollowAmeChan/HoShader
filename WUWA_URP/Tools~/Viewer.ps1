<#
.SYNOPSIS
打开、复建或验证包外唯一 Unity Viewer 工程。
.DESCRIPTION
默认 Open 只启动 Unity 并打开正式场景，进入 Play Mode 即可调试。
Setup / Validate 通过编辑器执行；BuildPlayer / Player 仅保留作历史兼容入口。
#>
[CmdletBinding()]
param(
    [ValidateSet('Open', 'Setup', 'Validate', 'BuildPlayer', 'Player')]
    [string] $Action = 'Open',
    [string] $UnityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $repository 'Tests~\WUWA_URP\UnityProject'
$reports = 'D:\WUWA_unpack\work\viewer-validation'
if (-not (Test-Path -LiteralPath (Join-Path $project 'ProjectSettings\ProjectVersion.txt'))) { throw "Local viewer project is missing: $project" }
if ($Action -eq 'Player') {
    $player = Join-Path $project 'Builds\WuwaViewer\WuwaViewer.exe'
    if (-not (Test-Path -LiteralPath $player)) { throw 'Build the local Viewer Player first with -Action BuildPlayer.' }
    Start-Process -FilePath $player
    return
}
if (-not (Test-Path -LiteralPath $UnityEditor)) { throw "Unity editor not found: $UnityEditor" }
$running = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.IndexOf($project, [StringComparison]::OrdinalIgnoreCase) -ge 0 }
if ($running) {
    if ($Action -eq 'Open') { Write-Output 'WUWA Viewer project is already open. Use HoShader > WUWA > Open Viewer Scene.'; return }
    throw 'Save and close this WUWA Unity project before batch setup or validation. Other projects may remain open.'
}
New-Item -ItemType Directory -Path $reports -Force | Out-Null
$arguments = @('-projectPath', ('"' + $project + '"'), '-force-d3d11')
if ($Action -eq 'Open') {
    $arguments += @('-executeMethod', 'WuwaViewerSetup.OpenViewerScene')
    Start-Process -FilePath $UnityEditor -ArgumentList $arguments
    return
}
$method = switch ($Action) {
    'Setup' { 'WuwaViewerSetup.BuildViewer' }
    'Validate' { 'WuwaViewerSetup.ValidateViewer' }
    'BuildPlayer' { 'WuwaViewerSetup.BuildPlayer' }
}
$arguments += @('-batchmode', '-executeMethod', $method, '-logFile', ('"' + (Join-Path $reports ($Action + '.log')) + '"'))
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Viewer $Action failed with exit code $($process.ExitCode). Inspect $reports." }
Write-Output "Viewer $Action completed. Reports: $reports"
