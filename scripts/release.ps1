param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [switch]$SkipTests,
    [switch]$SkipPush
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$clean = $Version.Trim().TrimStart('v')
if ($clean -notmatch '^\d+\.\d+\.\d+') {
    throw "Ungültige Version '$Version'. Erwartet wird z. B. 0.1.0 oder v0.1.0."
}

Push-Location $root
try {
    if (-not $SkipTests) {
        & (Join-Path $PSScriptRoot 'test.ps1')
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }
    }

    & (Join-Path $PSScriptRoot 'publish.ps1') -SelfContained
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    $iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
    if (-not $iscc) {
        $iscc = @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
        ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    }

    if ($iscc) {
        & $iscc "/DMyAppVersion=$clean" 'installer\OpenDive.iss'
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }
    }
    else {
        Write-Warning 'Inno Setup (ISCC.exe) wurde nicht gefunden – der Installer wird übersprungen.'
    }

    if (-not $SkipPush) {
        git tag "v$clean"
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Tag v$clean existiert bereits oder konnte nicht erstellt werden."
        }

        git push origin "v$clean"
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }
    }

    Write-Output "Release $clean vorbereitet (artifacts/)."
}
finally {
    Pop-Location
}
