[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$package=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$repo=Split-Path $package -Parent
$project=Join-Path $repo 'Tests~\HoZmdTextureResearch\UnityProject'
$manifest=Join-Path $project 'Packages\manifest.json'
if(Test-Path -LiteralPath $manifest){
    Write-Output "Fabric Lab host already exists; left unchanged: $project"
    exit
}
foreach($directory in @('Assets','Packages','ProjectSettings')){
    New-Item -ItemType Directory -Force -Path (Join-Path $project $directory) | Out-Null
}
$dependencies=[ordered]@{
    'com.hoshader.zmd-texture-research'=('file:'+$package.Replace('\','/'))
    'com.unity.render-pipelines.universal'='17.3.0'
    'com.unity.modules.imageconversion'='1.0.0'
    'com.unity.modules.jsonserialize'='1.0.0'
    'com.unity.modules.physics'='1.0.0'
    'com.unity.modules.imgui'='1.0.0'
    'com.unity.modules.ui'='1.0.0'
}
$utf8=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($manifest,([ordered]@{dependencies=$dependencies}|ConvertTo-Json -Depth 4),$utf8)
[IO.File]::WriteAllText((Join-Path $project 'ProjectSettings\ProjectVersion.txt'),
    "m_EditorVersion: 6000.3.15f1"+[Environment]::NewLine,$utf8)
Write-Output "Created minimal URP-only host (no game assets, no ZMD packages): $project"
