param(
    [ValidatePattern("^\d+\.\d+\.\d+$")]
    [string]$Version = "1.2.0",
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$projectRoot = Split-Path -Parent $PSScriptRoot
$releaseRoot = Join-Path $projectRoot "release"
$workRoot = Join-Path $projectRoot (".package\" + [Guid]::NewGuid().ToString("N"))
$folderName = "KAI-5.1-$Version-win-x64"
$packageRoot = Join-Path $workRoot $folderName
$zipPath = Join-Path $releaseRoot ($folderName + ".zip")
$temporaryZip = Join-Path $releaseRoot ($folderName + ".new.zip")
$buildScript = Join-Path $PSScriptRoot "build.ps1"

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

foreach ($path in @($workRoot, $releaseRoot, $temporaryZip, $zipPath)) { Assert-InProject $path }
New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null

try {
    if ($FrameworkDependent) {
        & $buildScript -Configuration Release -Version $Version
    }
    else {
        & $buildScript -Configuration Release -Version $Version -SelfContained
    }

    $buildInfoPath = Join-Path $projectRoot "dist\build-info.json"
    $buildInfo = Get-Content -LiteralPath $buildInfoPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ([string]$buildInfo.version -ne $Version) {
        throw "Release version $Version does not match build-info version $($buildInfo.version)."
    }

    Copy-Item -LiteralPath (Join-Path $projectRoot "dist") -Destination (Join-Path $packageRoot "app") -Recurse
    Copy-Item -LiteralPath (Join-Path $projectRoot "extension") -Destination (Join-Path $packageRoot "extension") -Recurse
    New-Item -ItemType Directory -Path (Join-Path $packageRoot "scripts") -Force | Out-Null
    foreach ($script in @("install.ps1", "uninstall.ps1", "uninstall-launcher.ps1", "uninstall-silent.vbs")) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination (Join-Path $packageRoot "scripts\$script")
    }
    foreach ($document in @("README.md", "SETUP.md", "DEPLOY.md", "TROUBLESHOOTING.md", "ИНСТРУКЦИЯ.txt", "CHANGELOG.md", "SECURITY.md", "CODE_OF_CONDUCT.md", "LICENSE", "NOTICE", "CONTRIBUTING.md")) {
        Copy-Item -LiteralPath (Join-Path $projectRoot $document) -Destination (Join-Path $packageRoot $document)
    }
    Copy-Item -LiteralPath (Join-Path $projectRoot "docs") -Destination (Join-Path $packageRoot "docs") -Recurse
    $legalDestination = Join-Path $packageRoot "LEGAL"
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

    $checksumLines = Get-ChildItem -LiteralPath $packageRoot -Recurse -File |
        Where-Object { $_.Name -ne "checksums.sha256" } |
        Sort-Object FullName |
        ForEach-Object {
            $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            $relative = $_.FullName.Substring($packageRoot.Length + 1).Replace("\", "/")
            "$hash  $relative"
        }
    [IO.File]::WriteAllLines(
        (Join-Path $packageRoot "checksums.sha256"),
        $checksumLines,
        [Text.UTF8Encoding]::new($false))

    New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
    Compress-Archive -LiteralPath $packageRoot -DestinationPath $temporaryZip -CompressionLevel Optimal
    if (-not (Test-Path -LiteralPath $temporaryZip -PathType Leaf)) {
        throw "Temporary release ZIP was not created."
    }
    Move-Item -LiteralPath $temporaryZip -Destination $zipPath -Force
    $zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText(
        $zipPath + ".sha256",
        "$zipHash  $([IO.Path]::GetFileName($zipPath))$([Environment]::NewLine)",
        [Text.UTF8Encoding]::new($false))
    Write-Host "Release package ready: $zipPath" -ForegroundColor Green
    Write-Host "SHA256: $zipHash"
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
