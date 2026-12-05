[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repositoryRoot 'src\StartFlowBridge\StartFlowBridge.csproj'

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $repositoryRoot "artifacts\publish\$Runtime"
} elseif (-not [System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath = Join-Path $repositoryRoot $OutputPath
}

New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null

& dotnet restore $project --runtime $Runtime --ignore-failed-sources
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& dotnet publish $project `
    --configuration $Configuration `
    --runtime $Runtime `
    --no-restore `
    --self-contained true `
    --output $OutputPath `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:UseSharedCompilation=false

exit $LASTEXITCODE
