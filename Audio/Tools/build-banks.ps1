[CmdletBinding()]
param([string]$FmodStudioCli = 'C:\Program Files\FMOD SoundSystem\FMOD Studio 2.03.15\fmodstudiocl.exe')
$ErrorActionPreference = 'Stop'
$audioRoot = Split-Path $PSScriptRoot -Parent
$projectFile = Join-Path $audioRoot 'FMOD/DarkFantasyAudio/DarkFantasyAudio.fspro'
$bankRoot = Join-Path $audioRoot 'Build/Desktop'
if (-not (Test-Path -LiteralPath $FmodStudioCli -PathType Leaf)) { throw "FMOD CLI not found: $FmodStudioCli. Pass -FmodStudioCli with your installation path." }
if (-not (Test-Path -LiteralPath $projectFile -PathType Leaf)) { throw "FMOD Studio project not found: $projectFile" }
& $FmodStudioCli -build -platforms Desktop -export-guids $projectFile
if ($LASTEXITCODE -ne 0) { throw "FMOD bank build failed with exit code $LASTEXITCODE" }
foreach ($bankName in @('Master.bank', 'Master.strings.bank', 'SFX.bank')) {
    $bankPath = Join-Path $bankRoot $bankName
    if (-not (Test-Path -LiteralPath $bankPath -PathType Leaf)) { throw "Required bank missing: $bankPath" }
    if ((Get-Item -LiteralPath $bankPath).Length -lt 32) { throw "Required bank is empty: $bankPath" }
    $bankStream = [System.IO.File]::OpenRead($bankPath)
    try { $bankHeader = [byte[]]::new(64); $bankHeaderLength = $bankStream.Read($bankHeader, 0, 64) }
    finally { $bankStream.Dispose() }
    if ([System.Text.Encoding]::ASCII.GetString($bankHeader, 0, $bankHeaderLength).StartsWith('version https://git-lfs.github.com/spec/')) { throw "LFS pointer instead of bank data: $bankPath. Run git lfs pull." }
}
Write-Output '[DarkFantasy] FMOD Desktop banks built and verified: Master, Master.strings, SFX.'
