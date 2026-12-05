[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repositoryRoot 'src\StartFlowBridge\StartFlowBridge.csproj'

$arguments = @('run', '--project', $project, '--configuration', $Configuration)
if ($NoBuild) {
    $arguments += '--no-build'
}
$arguments += @('--', '--verbose')

& dotnet @arguments
exit $LASTEXITCODE
