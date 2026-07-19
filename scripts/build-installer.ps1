param(
    [ValidatePattern("^\d+\.\d+\.\d+$")]
    [string]$Version = "1.2.0",
    [switch]$RebuildPackage
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$projectRoot = Split-Path -Parent $PSScriptRoot
$releaseRoot = Join-Path $projectRoot "release"
$zipPath = Join-Path $releaseRoot "KAI-5.1-$Version-win-x64.zip"
$targetPath = Join-Path $releaseRoot "KAI-5.1-Setup-$Version.exe"
$project = Join-Path $projectRoot "src\KAI.Installer\KAI.Installer.csproj"
$workRoot = Join-Path $projectRoot (".installer\" + [Guid]::NewGuid().ToString("N"))
$publishRoot = Join-Path $workRoot "publish"
$localDotnet = Join-Path $projectRoot ".dotnet10\dotnet.exe"
$dotnetCommand = if (Test-Path -LiteralPath $localDotnet -PathType Leaf) {
    $localDotnet
}
else {
    (Get-Command dotnet -ErrorAction Stop).Source
}

function Assert-InProject {
    param([string]$Path)
    $fullPath = [IO.Path]::GetFullPath($Path)
    $fullRoot = [IO.Path]::GetFullPath($projectRoot)
    if (-not $fullPath.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to modify a path outside the project: $fullPath"
    }
}

Assert-InProject $workRoot
Assert-InProject $targetPath
if ($RebuildPackage -or -not (Test-Path -LiteralPath $zipPath -PathType Leaf)) {
    & (Join-Path $PSScriptRoot "package.ps1") -Version $Version
}
if (-not (Test-Path -LiteralPath $zipPath -PathType Leaf)) {
    throw "Release ZIP was not found: $zipPath"
}

New-Item -ItemType Directory -Path $publishRoot -Force | Out-Null
try {
    $publishArguments = @(
        "publish",
        $project,
        "-c", "Release",
        "-r", "win-x64",
        "--self-contained", "true",
        "-p:PublishSingleFile=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-p:EnableCompressionInSingleFile=true",
        "-p:PublishTrimmed=false",
        "-p:Version=$Version",
        "-p:FileVersion=$Version.0",
        "-p:AssemblyVersion=$Version.0",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-p:PayloadZip=$zipPath",
        "-o", $publishRoot
    )
    & $dotnetCommand @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Setup publish failed."
    }

    $built = Join-Path $publishRoot "KAI-5.1-Setup.exe"
    if (-not (Test-Path -LiteralPath $built -PathType Leaf)) {
        throw "Single-file Setup output is missing."
    }
    New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null
    $temporaryTarget = $targetPath + ".new"
    Copy-Item -LiteralPath $built -Destination $temporaryTarget -Force
    if (Test-Path -LiteralPath $targetPath -PathType Leaf) {
        $previousTarget = $targetPath + ".previous." + [Guid]::NewGuid().ToString("N")
        try {
            [IO.File]::Replace($temporaryTarget, $targetPath, $previousTarget, $true)
        }
        finally {
            if (Test-Path -LiteralPath $previousTarget) {
                Remove-Item -LiteralPath $previousTarget -Force
            }
        }
    }
    else {
        [IO.File]::Move($temporaryTarget, $targetPath)
    }
    $hash = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(
        $targetPath + ".sha256",
        "$hash  $([IO.Path]::GetFileName($targetPath))$([Environment]::NewLine)",
        [Text.UTF8Encoding]::new($false))
    Write-Host "Single-file Setup ready: $targetPath" -ForegroundColor Green
    Write-Host "SHA256: $hash"
}
finally {
    if (Test-Path -LiteralPath $workRoot) {
        Assert-InProject $workRoot
        Remove-Item -LiteralPath $workRoot -Recurse -Force
    }
}
