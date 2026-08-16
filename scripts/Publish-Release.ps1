[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Version,

    [Parameter(Mandatory)]
    [ValidateSet("win-x64", "linux-x64", "osx-x64", "osx-arm64")]
    [string] $RuntimeIdentifier,

    [Parameter()]
    [string] $OutputRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') {
    throw "Version must be a stable semantic version in MAJOR.MINOR.PATCH form (for example, 1.2.3)."
}

$scriptDirectory = Split-Path -Parent $PSCommandPath
$repositoryRoot = (Resolve-Path (Join-Path $scriptDirectory "..")).Path
$projectPath = Join-Path $repositoryRoot "src/OkfMcp/OkfMcp.csproj"
$settingsPath = Join-Path $repositoryRoot "src/OkfMcp/appsettings.json"
$licensePath = Join-Path $repositoryRoot "LICENSE"

if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $repositoryRoot "releases"
}
elseif (-not [System.IO.Path]::IsPathRooted($OutputRoot)) {
    $OutputRoot = Join-Path (Get-Location).Path $OutputRoot
}

$versionDirectory = Join-Path $OutputRoot "v$Version"
$packageName = "okf-mcp-$Version-$RuntimeIdentifier"
$archiveExtension = if ($RuntimeIdentifier -eq "win-x64") { ".zip" } else { ".tar.gz" }
$archivePath = Join-Path $versionDirectory "$packageName$archiveExtension"
$executableName = if ($RuntimeIdentifier -eq "win-x64") { "OkfMcp.exe" } else { "OkfMcp" }
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) "okf-mcp-release-$([guid]::NewGuid().ToString('N'))"
$publishDirectory = Join-Path $temporaryRoot "publish"
$packageDirectory = Join-Path $temporaryRoot $packageName

try {
    New-Item -ItemType Directory -Path $publishDirectory -Force | Out-Null
    New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
    New-Item -ItemType Directory -Path $versionDirectory -Force | Out-Null

    $publishArguments = @(
        "publish",
        $projectPath,
        "--configuration", "Release",
        "--runtime", $RuntimeIdentifier,
        "--self-contained", "true",
        "--output", $publishDirectory,
        "--nologo",
        "-p:Version=$Version",
        "-p:InformationalVersion=$Version",
        "-p:ContinuousIntegrationBuild=true",
        "-p:PublishSingleFile=true",
        "-p:EnableCompressionInSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:PublishTrimmed=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false"
    )

    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $publishedExecutable = Join-Path $publishDirectory $executableName
    if (-not (Test-Path -LiteralPath $publishedExecutable -PathType Leaf)) {
        throw "The expected published executable was not found: $publishedExecutable"
    }

    Copy-Item -LiteralPath $publishedExecutable -Destination $packageDirectory
    Copy-Item -LiteralPath $settingsPath -Destination $packageDirectory
    Copy-Item -LiteralPath $licensePath -Destination $packageDirectory

    $expectedFiles = @($executableName, "appsettings.json", "LICENSE") | Sort-Object
    $actualFiles = Get-ChildItem -LiteralPath $packageDirectory -File |
        Select-Object -ExpandProperty Name |
        Sort-Object
    if (Compare-Object -ReferenceObject $expectedFiles -DifferenceObject $actualFiles) {
        throw "The staged package contents did not match the release contract."
    }

    if (Test-Path -LiteralPath $archivePath) {
        Remove-Item -LiteralPath $archivePath -Force
    }

    if ($RuntimeIdentifier -eq "win-x64") {
        Compress-Archive -LiteralPath $packageDirectory -DestinationPath $archivePath -CompressionLevel Optimal
    }
    else {
        & chmod +x (Join-Path $packageDirectory $executableName)
        if ($LASTEXITCODE -ne 0) {
            throw "chmod failed with exit code $LASTEXITCODE."
        }

        Push-Location $temporaryRoot
        try {
            & tar -czf $archivePath $packageName
            if ($LASTEXITCODE -ne 0) {
                throw "tar failed with exit code $LASTEXITCODE."
            }
        }
        finally {
            Pop-Location
        }
    }

    if (-not (Test-Path -LiteralPath $archivePath -PathType Leaf)) {
        throw "The expected release archive was not created: $archivePath"
    }

    Write-Output $archivePath
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}
