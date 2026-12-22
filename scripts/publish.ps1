param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [switch]$SelfContained,
    [switch]$SingleFile,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $root 'artifacts\publish'
}

Push-Location $root
try {
    if (Test-Path $OutputDirectory) {
        Remove-Item $OutputDirectory -Recurse -Force
    }

    $arguments = @(
        'publish',
        'src/OpenDive.App/OpenDive.App.csproj',
        '-c', $Configuration,
        '-r', $Runtime,
        '-o', $OutputDirectory,
        '--nologo'
    )
    $arguments += "-p:SelfContained=$($SelfContained.IsPresent.ToString().ToLowerInvariant())"
    if ($SingleFile) {
        $arguments += '-p:PublishSingleFile=true'
        $arguments += '-p:IncludeNativeLibrariesForSelfExtract=true'
        $arguments += '-p:EnableCompressionInSingleFile=true'
    }

    dotnet @arguments
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    $props = [xml](Get-Content (Join-Path $root 'Directory.Build.props'))
    $version = $props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $archive = Join-Path $root "artifacts\OpenDive-$version-$Runtime.zip"
    if (Test-Path $archive) {
        Remove-Item $archive -Force
    }

    Compress-Archive -Path (Join-Path $OutputDirectory '*') -DestinationPath $archive
    Write-Output "Published: $OutputDirectory"
    Write-Output "Archive:   $archive"
}
finally {
    Pop-Location
}
