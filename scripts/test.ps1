param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $arguments = @('test', 'OpenDive.slnx', '-c', $Configuration)
    if ($NoBuild) { $arguments += '--no-build' }

    dotnet @arguments
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
