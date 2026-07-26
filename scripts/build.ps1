param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$Version = "1.3.6",
    [switch]$SelfContained,
    [switch]$KeepSymbols
)

$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$projectRoot = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $projectRoot "dist"
$workRoot = Join-Path $projectRoot (".build\" + [Guid]::NewGuid().ToString("N"))
$appPublish = Join-Path $workRoot "app"
$hostPublish = Join-Path $workRoot "host"
$candidate = Join-Path $workRoot "dist"
$appProject = Join-Path $projectRoot "src\SurroundStudio.App\SurroundStudio.App.csproj"
$hostProject = Join-Path $projectRoot "src\SurroundStudio.NativeHost\SurroundStudio.NativeHost.csproj"
$assetScript = Join-Path $PSScriptRoot "generate-assets.ps1"
$selfContainedValue = $SelfContained.IsPresent.ToString().ToLowerInvariant()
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

function Remove-DirectoryWithRetry {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [int]$Attempts = 8
    )

    if (-not (Test-Path -LiteralPath $Path)) { return }
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        try {
            Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
            return
        }
        catch {
            if ($attempt -eq $Attempts) { throw }
            Start-Sleep -Milliseconds (125 * $attempt)
        }
    }
}

Assert-InProject $workRoot
Assert-InProject $dist
New-Item -ItemType Directory -Path $appPublish, $hostPublish, $candidate -Force | Out-Null

try {
    & $assetScript
    & $dotnetCommand publish $appProject -c $Configuration -r win-x64 --self-contained $selfContainedValue -p:Version=$Version -p:FileVersion=$Version.0 -p:AssemblyVersion=$Version.0 -o $appPublish
    if ($LASTEXITCODE -ne 0) { throw "Desktop app publish failed." }

    & $dotnetCommand publish $hostProject -c $Configuration -r win-x64 --self-contained $selfContainedValue -p:Version=$Version -p:FileVersion=$Version.0 -p:AssemblyVersion=$Version.0 -o $hostPublish
    if ($LASTEXITCODE -ne 0) { throw "Native host publish failed." }

    Copy-Item -Path (Join-Path $appPublish "*") -Destination $candidate -Recurse -Force
    Copy-Item -Path (Join-Path $hostPublish "*") -Destination $candidate -Recurse -Force

    if (-not $KeepSymbols) {
        Get-ChildItem -LiteralPath $candidate -Filter "*.pdb" -File |
            Remove-Item -Force
    }

    foreach ($required in @(
        "SurroundStudio.App.exe",
        "SurroundStudio.NativeHost.exe",
        "SurroundStudio.Core.dll"
    )) {
        if (-not (Test-Path -LiteralPath (Join-Path $candidate $required) -PathType Leaf)) {
            throw "Build output is incomplete: $required is missing."
        }
    }

    $buildInfo = [ordered]@{
        product = "KAI 5.1"
        version = $Version
        configuration = $Configuration
        runtime = "win-x64"
        framework = "net10.0-windows"
        selfContained = $SelfContained.IsPresent
        builtUtc = [DateTime]::UtcNow.ToString("O")
    } | ConvertTo-Json
    [IO.File]::WriteAllText(
        (Join-Path $candidate "build-info.json"),
        $buildInfo,
        [Text.UTF8Encoding]::new($false))

    $backup = $null
    if (Test-Path -LiteralPath $dist) {
        $backup = Join-Path $workRoot "previous-dist"
        Move-Item -LiteralPath $dist -Destination $backup
    }
    try {
        Move-Item -LiteralPath $candidate -Destination $dist
    }
    catch {
        if ($null -ne $backup -and (Test-Path -LiteralPath $backup) -and -not (Test-Path -LiteralPath $dist)) {
            Move-Item -LiteralPath $backup -Destination $dist
        }
        throw
    }
    if ($null -ne $backup -and (Test-Path -LiteralPath $backup)) {
        Remove-DirectoryWithRetry -Path $backup
    }

    Write-Host "KAI 5.1 build ready: $dist" -ForegroundColor Green
    Write-Host "Self-contained: $($SelfContained.IsPresent)"
}
finally {
    if (Test-Path -LiteralPath $workRoot) {
        Assert-InProject $workRoot
        Remove-DirectoryWithRetry -Path $workRoot
    }
}
