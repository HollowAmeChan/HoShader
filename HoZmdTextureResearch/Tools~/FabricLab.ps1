[CmdletBinding()]
param(
    [ValidateSet('Build','Validate','SourceUvs','ImportSample','Open')]
    [string]$Action='Validate',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe',
    [string]$Output='',
    [switch]$ForceD3D11
)
$ErrorActionPreference='Stop'
$package=[IO.Path]::GetFullPath((Split-Path $PSScriptRoot -Parent))
$repo=Split-Path $package -Parent
$project=Join-Path $repo 'Tests~\HoZmdTextureResearch\UnityProject'
if($Action -eq 'SourceUvs'){$project=Join-Path $repo 'Tests~\ZMD_viewer\UnityProject'}
if(!(Test-Path -LiteralPath $Unity)){throw "Unity is missing: $Unity"}
if(!(Test-Path -LiteralPath (Join-Path $project 'Packages\manifest.json'))){throw 'The isolated Fabric Lab host is missing. Initialize the minimal host as described in the package guide.'}
$running=@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
    if($_.CommandLine -match '(?i)-projectPath\s+(?:"([^"]+)"|(\S+))' -and $_.CommandLine -notmatch '(?i)-adb2\b'){
        $opened=if($Matches[1]){$Matches[1]}else{$Matches[2]}
        [IO.Path]::GetFullPath($opened).TrimEnd('\') -ieq $project.TrimEnd('\')
    }
})
if($running.Count){throw "The test project is in use (PID $($running.ProcessId -join ', ')). Wait for that process, or save and close its editor before retrying."}
if($Action -eq 'Open'){
    Start-Process -FilePath $Unity -ArgumentList @('-projectPath',('"'+$project+'"'),'-scenePath','Assets/HoZmdFabricLabStaging/Scenes/FabricLab.unity') -WindowStyle Hidden | Out-Null
    exit
}
if(!$Output){$Output=Join-Path $project ('TestResults\HoZmdTextureResearch\'+$Action+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))}
$Output=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $Output){throw "Preserve previous evidence; use a new output directory: $Output"}
New-Item -ItemType Directory -Path $Output | Out-Null
$methods=@{
    Build='HoShader.ZMDTextureResearch.Editor.HoZmdFabricLabBuilder.Build'
    Validate='HoShader.ZMDTextureResearch.Editor.HoZmdFabricLabValidation.Validate'
    SourceUvs='HoShader.ZMDTextureResearch.Editor.HoZmdReferenceUvExporter.Export'
    ImportSample='HoShader.ZMDTextureResearch.Editor.HoZmdFabricLabValidation.ImportAndValidateSample'
}
$oldGpu=$env:HOZMD_FABRIC_OUTPUT
$oldUv=$env:HOZMD_TEXTURE_RESEARCH_UV_OUTPUT
try{
    $env:HOZMD_FABRIC_OUTPUT=$Output
    $env:HOZMD_TEXTURE_RESEARCH_UV_OUTPUT=$Output
    $arguments=@('-batchmode','-quit','-projectPath',('"'+$project+'"'),'-executeMethod',$methods[$Action],'-logFile',('"'+(Join-Path $Output 'unity.log')+'"'))
    if($ForceD3D11){$arguments+='-force-d3d11'}
    $process=Start-Process -FilePath $Unity -ArgumentList $arguments -WorkingDirectory $project -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $Output 'stdout.txt') -RedirectStandardError (Join-Path $Output 'stderr.txt')
    $process.WaitForExit()
    if($process.ExitCode -ne 0){throw "Unity failed with exit $($process.ExitCode). Inspect $Output"}
    if($Action -in @('Validate','ImportSample')){
        $report=Get-Content -LiteralPath (Join-Path $Output 'gpu-validation.json') -Raw | ConvertFrom-Json
        if(!$report.passed){throw "GPU checks did not pass: $Output"}
    }
    Write-Output "Fabric Lab $Action completed: $Output"
}
finally{
    $env:HOZMD_FABRIC_OUTPUT=$oldGpu
    $env:HOZMD_TEXTURE_RESEARCH_UV_OUTPUT=$oldUv
}
