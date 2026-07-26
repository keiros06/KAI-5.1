param(
    [string]$ApoConfigPath = "",
    [switch]$PurgeData
)

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$OutputEncoding = [Text.UTF8Encoding]::new($false)
$userStateRoot = Join-Path $env:LOCALAPPDATA "SurroundStudio"
$machineStateRoot = Join-Path $env:ProgramData "KAI 5.1"
$metadataPath = Join-Path $machineStateRoot "install.json"
$legacyMetadataPath = Join-Path $userStateRoot "install.json"
$nativeManifestPath = Join-Path $machineStateRoot "native-host.json"
$legacyNativeManifestPath = Join-Path $userStateRoot "native-host.json"
$nativeRegistryPath = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.andrew.surround_studio"
$installStateRegistryPath = "HKLM:\Software\KAI\KAI 5.1"
$uninstallRegistryPath = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\KAI51"
$startupRegistryPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$shortcutPath = Join-Path ([Environment]::GetFolderPath("Programs")) "KAI 5.1.lnk"
$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath("Desktop")) "KAI 5.1.lnk"
$utf8 = [Text.UTF8Encoding]::new($false)

function Replace-FileAtomically {
    param(
        [Parameter(Mandatory = $true)][string]$TemporaryPath,
        [Parameter(Mandatory = $true)][string]$DestinationPath
    )
    if (-not (Test-Path -LiteralPath $TemporaryPath -PathType Leaf)) {
        throw "Atomic replacement source is missing: $TemporaryPath"
    }
    if (-not (Test-Path -LiteralPath $DestinationPath -PathType Leaf)) {
        [IO.File]::Move($TemporaryPath, $DestinationPath)
        return
    }

    $replaceBackup = "$DestinationPath.kai-replace.$([Guid]::NewGuid().ToString('N')).bak"
    try {
        [IO.File]::Replace($TemporaryPath, $DestinationPath, $replaceBackup, $true)
    }
    finally {
        if (Test-Path -LiteralPath $replaceBackup) {
            Remove-Item -LiteralPath $replaceBackup -Force
        }
    }
}

function Write-UninstallLog {
    param([string]$Message)
    try {
        New-Item -ItemType Directory -Path $userStateRoot -Force | Out-Null
        [IO.File]::AppendAllText(
            (Join-Path $userStateRoot "uninstaller.log"),
            "$([DateTime]::UtcNow.ToString("O")) $Message$([Environment]::NewLine)",
            $utf8)
    }
    catch { }
}

function Test-IsSameOrChildPath {
    param([string]$Path, [string]$Root)
    $fullPath = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $fullRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    if ($fullPath.Equals($fullRoot, [StringComparison]::OrdinalIgnoreCase)) { return $true }
    return $fullPath.StartsWith(
        $fullRoot + [IO.Path]::DirectorySeparatorChar,
        [StringComparison]::OrdinalIgnoreCase)
}

function Assert-ChildPath {
    param([string]$Path, [string]$Root)
    $fullPath = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $fullRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    if ($fullPath.Equals($fullRoot, [StringComparison]::OrdinalIgnoreCase) -or
        -not $fullPath.StartsWith(
            $fullRoot + [IO.Path]::DirectorySeparatorChar,
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to remove an unsafe path: $fullPath"
    }
}

function Assert-SafeDestination {
    param([string]$Root, [string]$App, [string]$Extension)
    $fullRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $driveRoot = [IO.Path]::GetPathRoot($fullRoot).TrimEnd('\', '/')
    $windows = [IO.Path]::GetFullPath([Environment]::GetFolderPath("Windows")).TrimEnd('\', '/')
    if ($fullRoot.Equals($driveRoot, [StringComparison]::OrdinalIgnoreCase) -or
        (Test-IsSameOrChildPath $fullRoot $windows)) {
        throw "Stored KAI installation path is unsafe: $fullRoot"
    }
    $expectedApp = Join-Path $fullRoot "app"
    $expectedExtension = Join-Path $fullRoot "extension"
    if (-not ([IO.Path]::GetFullPath($App).TrimEnd('\', '/')).Equals(
            [IO.Path]::GetFullPath($expectedApp).TrimEnd('\', '/'),
            [StringComparison]::OrdinalIgnoreCase) -or
        -not ([IO.Path]::GetFullPath($Extension).TrimEnd('\', '/')).Equals(
            [IO.Path]::GetFullPath($expectedExtension).TrimEnd('\', '/'),
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "Stored KAI component paths do not match the installation root."
    }
}

function Get-ApoRegistryValue {
    param([string]$Name)
    foreach ($view in @(
        [Microsoft.Win32.RegistryView]::Registry64,
        [Microsoft.Win32.RegistryView]::Registry32
    )) {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey(
            [Microsoft.Win32.RegistryHive]::LocalMachine,
            $view)
        try {
            $key = $base.OpenSubKey("SOFTWARE\EqualizerAPO")
            if ($null -ne $key) {
                try {
                    $value = $key.GetValue($Name)
                    if ($value -is [string] -and -not [string]::IsNullOrWhiteSpace($value)) { return $value }
                }
                finally { $key.Dispose() }
            }
        }
        finally { $base.Dispose() }
    }
    return $null
}

Write-UninstallLog "Uninstall started."
$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Administrator rights are required to safely disconnect Equalizer APO."
}

$destinationRoot = ""
$installDirectory = ""
$installedExtensionDirectory = ""
if (Test-Path -LiteralPath $installStateRegistryPath) {
    $state = Get-ItemProperty -LiteralPath $installStateRegistryPath
    $destinationRoot = [string]$state.DestinationRoot
    $installDirectory = [string]$state.InstallDirectory
    $installedExtensionDirectory = [string]$state.ExtensionDirectory
    if ([string]::IsNullOrWhiteSpace($ApoConfigPath)) { $ApoConfigPath = [string]$state.ApoConfigPath }
}
elseif (Test-Path -LiteralPath $metadataPath -PathType Leaf) {
    $metadata = Get-Content -LiteralPath $metadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $destinationRoot = [string]$metadata.destinationRoot
    $installDirectory = [string]$metadata.installDirectory
    $installedExtensionDirectory = [string]$metadata.extensionDirectory
    if ([string]::IsNullOrWhiteSpace($ApoConfigPath)) { $ApoConfigPath = [string]$metadata.apoConfigPath }
}
else {
    # Upgrade-compatible fallback for pre-Setup builds.
    $destinationRoot = $userStateRoot
    $installDirectory = Join-Path $destinationRoot "app"
    $installedExtensionDirectory = Join-Path $destinationRoot "extension"
    if ([string]::IsNullOrWhiteSpace($ApoConfigPath) -and
        (Test-Path -LiteralPath $legacyMetadataPath -PathType Leaf)) {
        try {
            $legacy = Get-Content $legacyMetadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
            $ApoConfigPath = [string]$legacy.apoConfigPath
        }
        catch { }
    }
}
Assert-SafeDestination $destinationRoot $installDirectory $installedExtensionDirectory

# Prevent Chrome from respawning the host while the APO configuration is being detached.
if (Test-Path -LiteralPath $nativeRegistryPath) {
    Remove-Item -LiteralPath $nativeRegistryPath -Recurse -Force
}
if (Test-Path -LiteralPath $startupRegistryPath) {
    Remove-ItemProperty -LiteralPath $startupRegistryPath -Name "KAI51" -Force -ErrorAction SilentlyContinue
}
Get-Process -Name "SurroundStudio.App", "SurroundStudio.NativeHost" -ErrorAction SilentlyContinue |
    Stop-Process -Force -ErrorAction SilentlyContinue

if ([string]::IsNullOrWhiteSpace($ApoConfigPath)) { $ApoConfigPath = Get-ApoRegistryValue "ConfigPath" }
if (-not [string]::IsNullOrWhiteSpace($ApoConfigPath) -and
    (Test-Path -LiteralPath $ApoConfigPath -PathType Container)) {
    $ApoConfigPath = (Resolve-Path -LiteralPath $ApoConfigPath).Path
    $studioDirectory = Join-Path $ApoConfigPath "SurroundStudio"
    $activePath = Join-Path $studioDirectory "active.txt"
    $configPath = Join-Path $ApoConfigPath "config.txt"
    if (Test-Path -LiteralPath $activePath) {
        [IO.File]::WriteAllLines($activePath, @(
            "# KAI 5.1",
            "Device: all",
            "Channel: ALL",
            "Stage: post-mix",
            "# BYPASS: KAI 5.1 is uninstalled."
        ), $utf8)
    }
    if (Test-Path -LiteralPath $configPath -PathType Leaf) {
        $text = [IO.File]::ReadAllText($configPath)
        $pattern = "(?im)^\s*(?:#\s*KAI 5\.1 integration\s*\r?\n)?\s*Include\s*:\s*SurroundStudio[\\/]active\.txt\s*\r?\n?"
        $updated = [Text.RegularExpressions.Regex]::Replace($text, $pattern, "")
        if ($updated -ne $text) {
            $backup = "$configPath.kai-uninstall.$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
            Copy-Item -LiteralPath $configPath -Destination $backup -Force
            $temporaryConfig = "$configPath.kai-uninstall-new.$([Guid]::NewGuid().ToString('N'))"
            try {
                [IO.File]::WriteAllText($temporaryConfig, $updated, $utf8)
                Replace-FileAtomically $temporaryConfig $configPath
            }
            catch {
                Copy-Item -LiteralPath $backup -Destination $configPath -Force
                throw "Cannot remove the KAI Include from Equalizer APO. $($_.Exception.Message)"
            }
            finally {
                if (Test-Path -LiteralPath $temporaryConfig) { Remove-Item $temporaryConfig -Force }
            }
        }
    }
}

foreach ($path in @($shortcutPath, $desktopShortcutPath)) {
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}
foreach ($directory in @($installDirectory, $installedExtensionDirectory)) {
    if (Test-Path -LiteralPath $directory) {
        Assert-ChildPath $directory $destinationRoot
        Remove-Item -LiteralPath $directory -Recurse -Force
    }
}
if (Test-Path -LiteralPath $destinationRoot -PathType Container) {
    $remaining = Get-ChildItem -LiteralPath $destinationRoot -Force
    if ($remaining.Count -eq 0) { Remove-Item -LiteralPath $destinationRoot -Force }
}
foreach ($manifest in @($nativeManifestPath, $legacyNativeManifestPath)) {
    if (Test-Path -LiteralPath $manifest) { Remove-Item -LiteralPath $manifest -Force }
}

if ($PurgeData) {
    if (-not [string]::IsNullOrWhiteSpace($ApoConfigPath)) {
        $studioDirectory = Join-Path $ApoConfigPath "SurroundStudio"
        if (Test-Path -LiteralPath $studioDirectory) {
            Assert-ChildPath $studioDirectory $ApoConfigPath
            Remove-Item -LiteralPath $studioDirectory -Recurse -Force
        }
    }
    if (Test-Path -LiteralPath $userStateRoot) {
        Assert-ChildPath $userStateRoot $env:LOCALAPPDATA
        Remove-Item -LiteralPath $userStateRoot -Recurse -Force
    }
}

# Leave removal registration until all critical cleanup has succeeded, so uninstall can be retried.
if (Test-Path -LiteralPath $installStateRegistryPath) { Remove-Item $installStateRegistryPath -Recurse -Force }
if (Test-Path -LiteralPath $uninstallRegistryPath) { Remove-Item $uninstallRegistryPath -Recurse -Force }
Write-UninstallLog "Uninstall completed. Destination=$destinationRoot"
try {
    if (Test-Path -LiteralPath $machineStateRoot) {
        Remove-Item -LiteralPath $machineStateRoot -Recurse -Force
    }
}
catch { }

Write-Output "KAI 5.1 uninstalled. Equalizer APO is in bypass and the Include was removed."
if (-not $PurgeData) {
    Write-Output "Calibration and logs were kept in: $userStateRoot"
}
