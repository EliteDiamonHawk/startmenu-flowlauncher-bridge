[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projects = @(
    (Join-Path $repositoryRoot 'src\StartFlowBridge\StartFlowBridge.csproj'),
    (Join-Path $repositoryRoot 'tests\StartFlowBridge.Tests\StartFlowBridge.Tests.csproj')
)

foreach ($project in $projects) {
    & dotnet restore $project --ignore-failed-sources
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

foreach ($project in $projects) {
    & dotnet build $project --no-restore --configuration $Configuration -p:UseSharedCompilation=false
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

exit 0
