param(
    [ValidatePattern("^\d+\.\d+\.\d+$")]
    [string]$Version = "1.2.0"
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$projectRoot = Split-Path -Parent $PSScriptRoot
$releaseRoot = Join-Path $projectRoot "release"
$workRoot = Join-Path $projectRoot (".final-release\" + [Guid]::NewGuid().ToString("N"))
$folderName = "KAI-5.1-$Version"
$bundleRoot = Join-Path $workRoot $folderName
$versionedSetup = Join-Path $releaseRoot "KAI-5.1-Setup-$Version.exe"
$finalZip = Join-Path $releaseRoot "$folderName-Release.zip"
$temporaryZip = Join-Path $releaseRoot "$folderName-Release.new.zip"

function Assert-InProject {
    param([string]$Path)
    $fullPath = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $fullRoot = [IO.Path]::GetFullPath($projectRoot).TrimEnd('\', '/')
    if ($fullPath.Equals($fullRoot, [StringComparison]::OrdinalIgnoreCase) -or
        -not $fullPath.StartsWith(
            $fullRoot + [IO.Path]::DirectorySeparatorChar,
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to modify a path outside the project: $fullPath"
    }
}

foreach ($path in @($releaseRoot, $workRoot, $bundleRoot, $finalZip, $temporaryZip)) {
    Assert-InProject $path
}

& (Join-Path $PSScriptRoot "build-installer.ps1") -Version $Version -RebuildPackage
if (-not (Test-Path -LiteralPath $versionedSetup -PathType Leaf)) {
    throw "Setup executable was not found: $versionedSetup"
}

New-Item -ItemType Directory -Path $bundleRoot -Force | Out-Null
try {
    Copy-Item -LiteralPath $versionedSetup -Destination (Join-Path $bundleRoot "KAI-5.1-Setup.exe")
    Copy-Item -LiteralPath (Join-Path $projectRoot "extension") -Destination (Join-Path $bundleRoot "extension") -Recurse
    foreach ($document in @("README.md", "ИНСТРУКЦИЯ.txt", "DEPLOY.md", "TROUBLESHOOTING.md", "CHANGELOG.md", "SECURITY.md", "CODE_OF_CONDUCT.md", "LICENSE", "NOTICE", "CONTRIBUTING.md")) {
        Copy-Item -LiteralPath (Join-Path $projectRoot $document) -Destination (Join-Path $bundleRoot $document)
    }
    Copy-Item -LiteralPath (Join-Path $projectRoot "docs") -Destination (Join-Path $bundleRoot "docs") -Recurse
    $legalDestination = Join-Path $bundleRoot "LEGAL"
    Copy-Item -LiteralPath (Join-Path $projectRoot "LEGAL") -Destination $legalDestination -Recurse
    $dotnetCandidates = @((Join-Path $projectRoot ".dotnet10"))
    $dotnetOnPath = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($null -ne $dotnetOnPath) { $dotnetCandidates += (Split-Path -Parent $dotnetOnPath.Source) }
    $dotnetRoot = $dotnetCandidates | Where-Object {
        (Test-Path -LiteralPath (Join-Path $_ "LICENSE.txt") -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $_ "ThirdPartyNotices.txt") -PathType Leaf)
    } | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($dotnetRoot)) {
        throw "The .NET SDK license notices were not found beside the local or system dotnet executable."
    }
    Copy-Item -LiteralPath (Join-Path $dotnetRoot "LICENSE.txt") -Destination (Join-Path $legalDestination "DOTNET-LICENSE.txt")
    Copy-Item -LiteralPath (Join-Path $dotnetRoot "ThirdPartyNotices.txt") -Destination (Join-Path $legalDestination "DOTNET-THIRD-PARTY-NOTICES.txt")

    $checksumLines = Get-ChildItem -LiteralPath $bundleRoot -Recurse -File |
        Where-Object { $_.Name -ne "checksums.sha256" } |
        Sort-Object FullName |
        ForEach-Object {
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            $relative = $_.FullName.Substring($bundleRoot.Length + 1).Replace("\", "/")
            "$hash  $relative"
        }
    [IO.File]::WriteAllLines(
        (Join-Path $bundleRoot "checksums.sha256"),
        $checksumLines,
        [Text.UTF8Encoding]::new($false))

    New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
    Compress-Archive -LiteralPath $bundleRoot -DestinationPath $temporaryZip -CompressionLevel Optimal
    if (-not (Test-Path -LiteralPath $temporaryZip -PathType Leaf)) {
        throw "Final release archive was not created."
    }
    Move-Item -LiteralPath $temporaryZip -Destination $finalZip -Force
    $hash = (Get-FileHash -LiteralPath $finalZip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(
        $finalZip + ".sha256",
        "$hash  $([IO.Path]::GetFileName($finalZip))$([Environment]::NewLine)",
        [Text.UTF8Encoding]::new($false))
    Write-Host "Final user archive ready: $finalZip" -ForegroundColor Green
    Write-Host "SHA256: $hash"
}
finally {
    if (Test-Path -LiteralPath $temporaryZip) {
        Assert-InProject $temporaryZip
        Remove-Item -LiteralPath $temporaryZip -Force
    }
    if (Test-Path -LiteralPath $workRoot) {
        Assert-InProject $workRoot
        Remove-Item -LiteralPath $workRoot -Recurse -Force
    }
}
