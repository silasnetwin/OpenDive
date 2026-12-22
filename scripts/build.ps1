param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    if (-not $NoRestore) {
        dotnet restore OpenDive.slnx
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }

    dotnet build OpenDive.slnx -c $Configuration --no-restore
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
