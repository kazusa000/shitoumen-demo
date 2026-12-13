param([switch]$Verify)

$ErrorActionPreference = 'Stop'
$gameDevelop = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $PSScriptRoot 'UnityProject'
$editor = Join-Path $gameDevelop 'engine/Unity/Editors/6000.7.0f1/Editor/Unity.exe'
$cache = Join-Path $gameDevelop 'engine/Unity/Cache/Steins-Gate-3d'
$env:UPM_CACHE_ROOT = $cache
$env:TEMP = Join-Path $cache 'Temp'
$env:TMP = $env:TEMP
$env:DOTNET_CLI_HOME = Join-Path $cache 'dotnet'
$env:NUGET_PACKAGES = Join-Path $cache 'nuget'
New-Item -ItemType Directory -Force -Path $env:TEMP | Out-Null

$editorArgs = @('-projectPath', ('"{0}"' -f $project))
if ($Verify) {
    $log = Join-Path $PSScriptRoot 'verification/unity-batchmode.log'
    $editorArgs += @('-batchmode', '-force-d3d11', '-quit', '-executeMethod', 'VerifyPocEnvironment.Run')
} else {
    $log = Join-Path $project 'Logs/Editor.log'
}
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $log) | Out-Null
$editorArgs += @('-logFile', ('"{0}"' -f $log))

if ($Verify) {
    $process = Start-Process -FilePath $editor -ArgumentList $editorArgs -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    Write-Output "Unity batchmode exit code $($process.ExitCode). Log: $log"
    exit $process.ExitCode
}
Start-Process -FilePath $editor -ArgumentList $editorArgs -WorkingDirectory $project
