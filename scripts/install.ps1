param(
    [ValidatePattern("^$|^[a-p]{32}$")]
    [string]$ExtensionId = "",
    [string]$ApoConfigPath = "",
    [string]$DestinationRoot = "",
    [string]$AcceptedLicenseVersion = "",
    [switch]$CreateDesktopShortcut
)

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$OutputEncoding = [Text.UTF8Encoding]::new($false)
$packageRoot = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $PSScriptRoot "build.ps1"
$extensionDirectory = Join-Path $packageRoot "extension"
$extensionManifestPath = Join-Path $extensionDirectory "manifest.json"
$appSource = if (Test-Path -LiteralPath (Join-Path $packageRoot "app")) {
    Join-Path $packageRoot "app"
}
else {
    Join-Path $packageRoot "dist"
}

$userStateRoot = Join-Path $env:LOCALAPPDATA "SurroundStudio"
$machineStateRoot = Join-Path $env:ProgramData "KAI 5.1"
$nativeManifestPath = Join-Path $machineStateRoot "native-host.json"
$installMetadataPath = Join-Path $machineStateRoot "install.json"
$storedUninstallerPath = Join-Path $machineStateRoot "uninstall.ps1"
$storedLauncherPath = Join-Path $machineStateRoot "uninstall-launcher.ps1"
$storedSilentLauncherPath = Join-Path $machineStateRoot "uninstall-silent.vbs"
$nativeRegistryPath = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.andrew.surround_studio"
$installStateRegistryPath = "HKLM:\Software\KAI\KAI 5.1"
$uninstallRegistryPath = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\KAI51"
$shortcutPath = Join-Path ([Environment]::GetFolderPath("Programs")) "KAI 5.1.lnk"
$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath("Desktop")) "KAI 5.1.lnk"
$utf8 = [Text.UTF8Encoding]::new($false)

function Write-ProgressEvent {
    param([int]$Percent, [string]$Code, [string]$Message)
    Write-Output "KAI_PROGRESS|$Percent|$Code|$Message"
}

function Write-InstallLog {
    param([string]$Message)
    try {
        New-Item -ItemType Directory -Path $userStateRoot -Force | Out-Null
        [IO.File]::AppendAllText(
            (Join-Path $userStateRoot "installer.log"),
            "$([DateTime]::UtcNow.ToString("O")) $Message$([Environment]::NewLine)",
            $utf8)
    }
    catch {
        # Logging must never hide the installer result.
    }
}

function Test-IsSameOrChildPath {
    param([string]$Path, [string]$Root)
    $fullPath = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $fullRoot = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    if ($fullPath.Equals($fullRoot, [StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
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
        throw "Refusing to modify a path outside the selected KAI directory: $fullPath"
    }
}

function Get-SafeDestination {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) {
        $Value = Join-Path ([Environment]::GetFolderPath("ProgramFiles")) "KAI 5.1"
    }
    $full = [IO.Path]::GetFullPath([Environment]::ExpandEnvironmentVariables($Value.Trim())).TrimEnd('\', '/')
    $driveRoot = [IO.Path]::GetPathRoot($full).TrimEnd('\', '/')
    if ($full.Equals($driveRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "KAI 5.1 cannot be installed into a drive root."
    }
    foreach ($broadRoot in @(
        [Environment]::GetFolderPath("ProgramFiles"),
        [Environment]::GetFolderPath("ProgramFilesX86"),
        [Environment]::GetFolderPath("CommonApplicationData"),
        [Environment]::GetFolderPath("UserProfile"),
        [Environment]::GetFolderPath("LocalApplicationData")
    )) {
        if (-not [string]::IsNullOrWhiteSpace($broadRoot) -and
            $full.Equals([IO.Path]::GetFullPath($broadRoot).TrimEnd('\', '/'), [StringComparison]::OrdinalIgnoreCase)) {
            throw "Select a dedicated KAI 5.1 subdirectory, not a shared system or profile root."
        }
    }
    $windows = [IO.Path]::GetFullPath([Environment]::GetFolderPath("Windows")).TrimEnd('\', '/')
    if ((Test-IsSameOrChildPath $full $windows)) {
        throw "KAI 5.1 cannot be installed inside the Windows directory."
    }
    if ((Test-IsSameOrChildPath $machineStateRoot $full) -or (Test-IsSameOrChildPath $full $machineStateRoot)) {
        throw "Select a directory outside the KAI service-state directory."
    }
    return $full
}

function Initialize-MachineStateRoot {
    New-Item -ItemType Directory -Path $machineStateRoot -Force | Out-Null
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false)
    $inheritance = [Security.AccessControl.InheritanceFlags]::ContainerInherit -bor
        [Security.AccessControl.InheritanceFlags]::ObjectInherit
    $propagation = [Security.AccessControl.PropagationFlags]::None
    foreach ($entry in @(
        @("S-1-5-18", [Security.AccessControl.FileSystemRights]::FullControl),
        @("S-1-5-32-544", [Security.AccessControl.FileSystemRights]::FullControl),
        @("S-1-5-32-545", [Security.AccessControl.FileSystemRights]::ReadAndExecute)
    )) {
        $identity = [Security.Principal.SecurityIdentifier]::new($entry[0])
        $rule = [Security.AccessControl.FileSystemAccessRule]::new(
            $identity,
            $entry[1],
            $inheritance,
            $propagation,
            [Security.AccessControl.AccessControlType]::Allow)
        [void]$acl.AddAccessRule($rule)
    }
    Set-Acl -LiteralPath $machineStateRoot -AclObject $acl
}

function Get-RegistrySnapshot {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        return $null
    }
    $snapshot = [ordered]@{}
    $item = Get-ItemProperty -LiteralPath $Path
    foreach ($property in $item.PSObject.Properties) {
        if ($property.Name -notmatch '^PS(Path|ParentPath|ChildName|Drive|Provider)$') {
            $snapshot[$property.Name] = $property.Value
        }
    }
    return $snapshot
}

function Restore-RegistrySnapshot {
    param([string]$Path, $Snapshot)
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Recurse -Force
    }
    if ($null -eq $Snapshot) {
        return
    }
    New-Item -Path $Path -Force | Out-Null
    foreach ($name in $Snapshot.Keys) {
        Set-ItemProperty -LiteralPath $Path -Name $name -Value $Snapshot[$name]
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
                    if ($value -is [string] -and -not [string]::IsNullOrWhiteSpace($value)) {
                        return $value
                    }
                }
                finally { $key.Dispose() }
            }
        }
        finally { $base.Dispose() }
    }
    return $null
}

function Get-BundledExtensionId {
    if (-not (Test-Path -LiteralPath $extensionManifestPath -PathType Leaf)) {
        throw "Extension manifest not found: $extensionManifestPath"
    }
    $manifest = Get-Content -LiteralPath $extensionManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($manifest.key)) {
        throw "The bundled extension manifest has no stable key."
    }
    $keyBytes = [Convert]::FromBase64String($manifest.key)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hash = $sha.ComputeHash($keyBytes) }
    finally { $sha.Dispose() }
    $alphabet = "abcdefghijklmnop"
    $builder = [Text.StringBuilder]::new(32)
    for ($index = 0; $index -lt 16; $index++) {
        [void]$builder.Append($alphabet[($hash[$index] -shr 4) -band 15])
        [void]$builder.Append($alphabet[$hash[$index] -band 15])
    }
    return $builder.ToString()
}

function Assert-AppPackage {
    foreach ($required in @(
        "SurroundStudio.App.exe",
        "SurroundStudio.NativeHost.exe",
        "SurroundStudio.Core.dll",
        "build-info.json"
    )) {
        if (-not (Test-Path -LiteralPath (Join-Path $appSource $required) -PathType Leaf)) {
            throw "Application package is incomplete: $required is missing."
        }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $appSource "hostfxr.dll"))) {
        $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($null -eq $dotnet) {
            throw "Install .NET 10 Desktop Runtime x64 or use the self-contained release."
        }
        $runtimes = & $dotnet.Source --list-runtimes
        if (-not ($runtimes -match "^Microsoft\.WindowsDesktop\.App 10\.")) {
            throw ".NET 10 Desktop Runtime x64 is required."
        }
    }
}

function Backup-FileBytes {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        return [IO.File]::ReadAllBytes($Path)
    }
    return $null
}

function Restore-FileBytes {
    param([string]$Path, [byte[]]$Bytes)
    if ($null -eq $Bytes) {
        if (Test-Path -LiteralPath $Path) { Remove-Item -LiteralPath $Path -Force }
    }
    else {
        [IO.File]::WriteAllBytes($Path, $Bytes)
    }
}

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

    # Windows PowerShell 5.1 rejects a null backup path in File.Replace.
    # Keep the backup beside config.txt so source, destination and backup
    # are guaranteed to be on the same volume, then remove it after commit.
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

function Stop-KaiProcessesAndWait {
    $names = @("SurroundStudio.App", "SurroundStudio.NativeHost")
    Get-Process -Name $names -ErrorAction SilentlyContinue |
        Stop-Process -Force -ErrorAction SilentlyContinue

    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        $remaining = @(Get-Process -Name $names -ErrorAction SilentlyContinue)
        if ($remaining.Count -eq 0) {
            Start-Sleep -Milliseconds 250
            return
        }
        Start-Sleep -Milliseconds 250
    } while ([DateTime]::UtcNow -lt $deadline)

    $processList = ($remaining | ForEach-Object { "$($_.ProcessName) ($($_.Id))" }) -join ", "
    throw "KAI 5.1 is still running and its files cannot be updated: $processList"
}

function Move-DirectoryWithRetry {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [int]$Attempts = 6
    )
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        try {
            Move-Item -LiteralPath $Source -Destination $Destination
            return
        }
        catch {
            if ($attempt -eq $Attempts) {
                throw "KAI could not safely replace '$Source' because a file is still in use. Close KAI 5.1 and try again. $($_.Exception.Message)"
            }
            Write-InstallLog "File swap retry $attempt/$Attempts for $Source"
            Start-Sleep -Milliseconds (250 * $attempt)
        }
    }
}

Write-InstallLog "Install started."
Write-ProgressEvent 2 "PREFLIGHT" "Проверка системы и пакета"

if (-not [Environment]::Is64BitOperatingSystem) {
    throw "KAI 5.1 requires 64-bit Windows."
}
$principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "Administrator rights are required to connect Equalizer APO."
}
if ($AcceptedLicenseVersion -ne "1.1.0") {
    throw "KAI 5.1 terms, audio-risk warning and Privacy Notice must be accepted in Setup."
}
$DestinationRoot = Get-SafeDestination $DestinationRoot
$installDirectory = Join-Path $DestinationRoot "app"
$installedExtensionDirectory = Join-Path $DestinationRoot "extension"
$stagedApp = Join-Path $DestinationRoot ("app.new." + [Guid]::NewGuid().ToString("N"))
$previousApp = Join-Path $DestinationRoot ("app.previous." + [Guid]::NewGuid().ToString("N"))
$stagedExtension = Join-Path $DestinationRoot ("extension.new." + [Guid]::NewGuid().ToString("N"))
$previousExtension = Join-Path $DestinationRoot ("extension.previous." + [Guid]::NewGuid().ToString("N"))

if (-not (Test-Path -LiteralPath (Join-Path $appSource "SurroundStudio.App.exe"))) {
    if (Test-Path -LiteralPath $buildScript) {
        & $buildScript -Configuration Release
        $appSource = Join-Path $packageRoot "dist"
    }
}
Assert-AppPackage
foreach ($requiredScript in @("uninstall.ps1", "uninstall-launcher.ps1", "uninstall-silent.vbs")) {
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $requiredScript) -PathType Leaf)) {
        throw "Installer package is incomplete: scripts\$requiredScript is missing."
    }
}

$bundledExtensionId = Get-BundledExtensionId
if ([string]::IsNullOrWhiteSpace($ExtensionId)) {
    $ExtensionId = $bundledExtensionId
}
elseif ($ExtensionId -ne $bundledExtensionId) {
    throw "Extension ID mismatch. Expected: $bundledExtensionId"
}

if ([string]::IsNullOrWhiteSpace($ApoConfigPath)) {
    $ApoConfigPath = Get-ApoRegistryValue "ConfigPath"
}
if ([string]::IsNullOrWhiteSpace($ApoConfigPath) -or
    -not (Test-Path -LiteralPath $ApoConfigPath -PathType Container)) {
    throw "Equalizer APO was not found. Install it and attach it to the target 5.1 output first."
}
$ApoConfigPath = (Resolve-Path -LiteralPath $ApoConfigPath).Path
$writeProbe = Join-Path $ApoConfigPath (".kai-write-test-" + [Guid]::NewGuid().ToString("N") + ".tmp")
try { [IO.File]::WriteAllText($writeProbe, "KAI write test", $utf8) }
catch { throw "KAI cannot write to Equalizer APO. $($_.Exception.Message)" }
finally { if (Test-Path -LiteralPath $writeProbe) { Remove-Item -LiteralPath $writeProbe -Force } }

$studioConfigDirectory = Join-Path $ApoConfigPath "SurroundStudio"
$activeConfigPath = Join-Path $studioConfigDirectory "active.txt"
$configPath = Join-Path $ApoConfigPath "config.txt"
$peacePath = Join-Path $ApoConfigPath "peace.txt"
$includeLine = "Include: SurroundStudio\active.txt"
$includePattern = "(?im)^\s*Include\s*:\s*SurroundStudio[\\/]active\.txt\s*$"

$configBackup = $null
$configChanged = $false
$configCreated = $false
$activeCreated = $false
$peaceCreated = $false
$appSwapped = $false
$extensionSwapped = $false
$oldNativeManifest = Backup-FileBytes $nativeManifestPath
$oldMetadata = Backup-FileBytes $installMetadataPath
$oldUninstaller = Backup-FileBytes $storedUninstallerPath
$oldLauncher = Backup-FileBytes $storedLauncherPath
$oldSilentLauncher = Backup-FileBytes $storedSilentLauncherPath
$oldNativeRegistry = Get-RegistrySnapshot $nativeRegistryPath
$oldNativeRegistryDefault = if (Test-Path -LiteralPath $nativeRegistryPath) {
    (Get-Item -LiteralPath $nativeRegistryPath).GetValue("")
}
else { $null }
$oldInstallStateRegistry = Get-RegistrySnapshot $installStateRegistryPath
$oldUninstallRegistry = Get-RegistrySnapshot $uninstallRegistryPath
$shortcutBackup = Join-Path $machineStateRoot ("start-shortcut." + [Guid]::NewGuid().ToString("N") + ".lnk")
$desktopShortcutBackup = Join-Path $machineStateRoot ("desktop-shortcut." + [Guid]::NewGuid().ToString("N") + ".lnk")
$shortcutsTouched = $false

try {
    Initialize-MachineStateRoot
    New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
    foreach ($path in @($stagedApp, $previousApp, $stagedExtension, $previousExtension)) {
        Assert-ChildPath $path $DestinationRoot
    }

    Write-ProgressEvent 14 "COPY" "Копирование файлов приложения и расширения"
    Copy-Item -LiteralPath $appSource -Destination $stagedApp -Recurse
    Copy-Item -LiteralPath $extensionDirectory -Destination $stagedExtension -Recurse

    if (Test-Path -LiteralPath $nativeRegistryPath) {
        Remove-Item -LiteralPath $nativeRegistryPath -Recurse -Force
    }
    Stop-KaiProcessesAndWait

    Write-ProgressEvent 34 "COMMIT" "Безопасное обновление файлов"
    if (Test-Path -LiteralPath $installDirectory) {
        Move-DirectoryWithRetry $installDirectory $previousApp
    }
    Move-DirectoryWithRetry $stagedApp $installDirectory
    $appSwapped = $true
    if (Test-Path -LiteralPath $installedExtensionDirectory) {
        Move-DirectoryWithRetry $installedExtensionDirectory $previousExtension
    }
    Move-DirectoryWithRetry $stagedExtension $installedExtensionDirectory
    $extensionSwapped = $true

    Write-ProgressEvent 54 "APO" "Подключение Equalizer APO в безопасном режиме"
    New-Item -ItemType Directory -Path (Join-Path $studioConfigDirectory "eq") -Force | Out-Null
    if (-not (Test-Path -LiteralPath $activeConfigPath)) {
        [IO.File]::WriteAllLines($activeConfigPath, @(
            "# KAI 5.1",
            "Device: all",
            "Channel: ALL",
            "Stage: post-mix",
            "# BYPASS: enable processing from the desktop app or extension."
        ), $utf8)
        $activeCreated = $true
    }
    if (-not (Test-Path -LiteralPath $configPath)) {
        [IO.File]::WriteAllText($configPath, [string]::Empty, $utf8)
        $configCreated = $true
    }
    $configText = [IO.File]::ReadAllText($configPath)
    if ($configText -notmatch $includePattern) {
        $configBackup = "$configPath.kai.$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
        Copy-Item -LiteralPath $configPath -Destination $configBackup -Force
        $separator = if ($configText.Length -gt 0 -and -not $configText.EndsWith([Environment]::NewLine)) {
            [Environment]::NewLine
        }
        else { "" }
        $configText += "$separator# KAI 5.1 integration$([Environment]::NewLine)$includeLine$([Environment]::NewLine)"
        $temporaryConfig = "$configPath.kai-new.$([Guid]::NewGuid().ToString('N'))"
        $configChanged = $true
        try {
            [IO.File]::WriteAllText($temporaryConfig, $configText, $utf8)
            Replace-FileAtomically $temporaryConfig $configPath
        }
        finally {
            if (Test-Path -LiteralPath $temporaryConfig) { Remove-Item -LiteralPath $temporaryConfig -Force }
        }
    }
    if ($configText -match "(?im)^\s*Include\s*:\s*peace\.txt\s*$" -and
        -not (Test-Path -LiteralPath $peacePath)) {
        [IO.File]::WriteAllText(
            $peacePath,
            "# Empty Peace compatibility file. Peace can replace it later.$([Environment]::NewLine)",
            $utf8)
        $peaceCreated = $true
    }

    Write-ProgressEvent 70 "NATIVE" "Регистрация защищённой связи с Chrome"
    $installedHost = Join-Path $installDirectory "SurroundStudio.NativeHost.exe"
    $nativeManifest = [ordered]@{
        name = "com.andrew.surround_studio"
        description = "KAI 5.1 controller for Equalizer APO"
        path = $installedHost
        type = "stdio"
        allowed_origins = @("chrome-extension://$ExtensionId/")
    }
    [IO.File]::WriteAllText($nativeManifestPath, ($nativeManifest | ConvertTo-Json -Depth 5), $utf8)
    New-Item -Path $nativeRegistryPath -Force | Out-Null
    Set-Item -Path $nativeRegistryPath -Value $nativeManifestPath

    Write-ProgressEvent 82 "SHORTCUTS" "Создание ярлыков и параметров запуска"
    if (Test-Path -LiteralPath $shortcutPath) { Copy-Item $shortcutPath $shortcutBackup -Force }
    if (Test-Path -LiteralPath $desktopShortcutPath) { Copy-Item $desktopShortcutPath $desktopShortcutBackup -Force }
    $shortcutsTouched = $true
    $shell = New-Object -ComObject WScript.Shell
    foreach ($target in @($shortcutPath)) {
        $shortcut = $shell.CreateShortcut($target)
        $shortcut.TargetPath = Join-Path $installDirectory "SurroundStudio.App.exe"
        $shortcut.WorkingDirectory = $installDirectory
        $shortcut.IconLocation = (Join-Path $installDirectory "SurroundStudio.App.exe") + ",0"
        $shortcut.Description = "KAI 5.1"
        $shortcut.Save()
    }
    if ($CreateDesktopShortcut) {
        $shortcut = $shell.CreateShortcut($desktopShortcutPath)
        $shortcut.TargetPath = Join-Path $installDirectory "SurroundStudio.App.exe"
        $shortcut.WorkingDirectory = $installDirectory
        $shortcut.IconLocation = (Join-Path $installDirectory "SurroundStudio.App.exe") + ",0"
        $shortcut.Description = "KAI 5.1"
        $shortcut.Save()
    }
    elseif (Test-Path -LiteralPath $desktopShortcutPath) {
        Remove-Item -LiteralPath $desktopShortcutPath -Force
    }

    Write-ProgressEvent 92 "UNINSTALL" "Регистрация обновления и удаления в Windows"
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "uninstall.ps1") -Destination $storedUninstallerPath -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "uninstall-launcher.ps1") -Destination $storedLauncherPath -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "uninstall-silent.vbs") -Destination $storedSilentLauncherPath -Force
    $buildInfo = Get-Content -LiteralPath (Join-Path $installDirectory "build-info.json") -Raw -Encoding UTF8 |
        ConvertFrom-Json
    $metadataObject = [ordered]@{
        product = "KAI 5.1"
        version = $buildInfo.version
        destinationRoot = $DestinationRoot
        installDirectory = $installDirectory
        extensionDirectory = $installedExtensionDirectory
        extensionId = $ExtensionId
        apoConfigPath = $ApoConfigPath
        desktopShortcut = [bool]$CreateDesktopShortcut
        acceptedLicenseVersion = $AcceptedLicenseVersion
        acceptedLicenseUtc = [DateTime]::UtcNow.ToString("O")
        installedUtc = [DateTime]::UtcNow.ToString("O")
    }
    [IO.File]::WriteAllText(
        $installMetadataPath,
        ($metadataObject | ConvertTo-Json -Depth 5),
        $utf8)

    New-Item -Path $installStateRegistryPath -Force | Out-Null
    foreach ($entry in @{
        DestinationRoot = $DestinationRoot
        InstallDirectory = $installDirectory
        ExtensionDirectory = $installedExtensionDirectory
        ApoConfigPath = $ApoConfigPath
        Version = [string]$buildInfo.version
        AcceptedLicenseVersion = $AcceptedLicenseVersion
        AcceptedLicenseUtc = [DateTime]::UtcNow.ToString("O")
    }.GetEnumerator()) {
        New-ItemProperty -LiteralPath $installStateRegistryPath -Name $entry.Key -Value $entry.Value -PropertyType String -Force | Out-Null
    }

    $wscript = Join-Path $env:WINDIR "System32\wscript.exe"
    $uninstallCommand = '"' + $wscript + '" "' + $storedSilentLauncherPath + '"'
    $sizeBytes = (Get-ChildItem -LiteralPath $installDirectory, $installedExtensionDirectory -Recurse -File |
        Measure-Object -Property Length -Sum).Sum
    New-Item -Path $uninstallRegistryPath -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "DisplayName" -Value "KAI 5.1" -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "DisplayVersion" -Value ([string]$buildInfo.version) -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "Publisher" -Value "KAI 5.1 contributors" -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "InstallLocation" -Value $DestinationRoot -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "DisplayIcon" -Value ((Join-Path $installDirectory "SurroundStudio.App.exe") + ",0") -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "UninstallString" -Value $uninstallCommand -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "QuietUninstallString" -Value $uninstallCommand -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "InstallDate" -Value (Get-Date -Format "yyyyMMdd") -PropertyType String -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "EstimatedSize" -Value ([int][Math]::Ceiling($sizeBytes / 1KB)) -PropertyType DWord -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "NoModify" -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -LiteralPath $uninstallRegistryPath -Name "NoRepair" -Value 1 -PropertyType DWord -Force | Out-Null
}
catch {
    Write-InstallLog ("Install failed: " + $_.Exception.Message)
    if ($configChanged -and $null -ne $configBackup -and (Test-Path -LiteralPath $configBackup)) {
        if ($configCreated) { Remove-Item -LiteralPath $configPath -Force -ErrorAction SilentlyContinue }
        else { Copy-Item -LiteralPath $configBackup -Destination $configPath -Force }
    }
    elseif ($configCreated -and (Test-Path -LiteralPath $configPath)) {
        Remove-Item -LiteralPath $configPath -Force
    }
    if ($peaceCreated -and (Test-Path -LiteralPath $peacePath)) { Remove-Item $peacePath -Force }
    if ($activeCreated -and (Test-Path -LiteralPath $activeConfigPath)) { Remove-Item $activeConfigPath -Force }
    Restore-RegistrySnapshot $nativeRegistryPath $oldNativeRegistry
    if ($null -ne $oldNativeRegistryDefault) {
        New-Item -Path $nativeRegistryPath -Force | Out-Null
        Set-Item -Path $nativeRegistryPath -Value $oldNativeRegistryDefault
    }
    Restore-RegistrySnapshot $installStateRegistryPath $oldInstallStateRegistry
    Restore-RegistrySnapshot $uninstallRegistryPath $oldUninstallRegistry
    Restore-FileBytes $nativeManifestPath $oldNativeManifest
    Restore-FileBytes $installMetadataPath $oldMetadata
    Restore-FileBytes $storedUninstallerPath $oldUninstaller
    Restore-FileBytes $storedLauncherPath $oldLauncher
    Restore-FileBytes $storedSilentLauncherPath $oldSilentLauncher
    if ($shortcutsTouched) {
        if (Test-Path $shortcutPath) { Remove-Item $shortcutPath -Force }
        if (Test-Path $desktopShortcutPath) { Remove-Item $desktopShortcutPath -Force }
        if (Test-Path $shortcutBackup) { Copy-Item $shortcutBackup $shortcutPath -Force }
        if (Test-Path $desktopShortcutBackup) { Copy-Item $desktopShortcutBackup $desktopShortcutPath -Force }
    }
    if ($appSwapped -and (Test-Path -LiteralPath $installDirectory)) {
        Assert-ChildPath $installDirectory $DestinationRoot
        Remove-Item -LiteralPath $installDirectory -Recurse -Force
    }
    if (Test-Path -LiteralPath $previousApp) { Move-Item $previousApp $installDirectory }
    if ($extensionSwapped -and (Test-Path -LiteralPath $installedExtensionDirectory)) {
        Assert-ChildPath $installedExtensionDirectory $DestinationRoot
        Remove-Item -LiteralPath $installedExtensionDirectory -Recurse -Force
    }
    if (Test-Path -LiteralPath $previousExtension) { Move-Item $previousExtension $installedExtensionDirectory }
    foreach ($staged in @($stagedApp, $stagedExtension)) {
        if (Test-Path -LiteralPath $staged) {
            Assert-ChildPath $staged $DestinationRoot
            Remove-Item -LiteralPath $staged -Recurse -Force
        }
    }
    throw
}

# The transaction is committed. Old backups are now only best-effort cleanup.
foreach ($oldPath in @($previousApp, $previousExtension, $shortcutBackup, $desktopShortcutBackup)) {
    try {
        if (Test-Path -LiteralPath $oldPath) {
            if ((Get-Item -LiteralPath $oldPath).PSIsContainer) {
                Assert-ChildPath $oldPath $DestinationRoot
                Remove-Item -LiteralPath $oldPath -Recurse -Force
            }
            else {
                Remove-Item -LiteralPath $oldPath -Force
            }
        }
    }
    catch { Write-InstallLog ("Cleanup warning for ${oldPath}: " + $_.Exception.Message) }
}

Write-ProgressEvent 100 "COMPLETE" "KAI 5.1 установлен"
Write-InstallLog "Install completed. Destination=$DestinationRoot; ExtensionId=$ExtensionId; ApoConfig=$ApoConfigPath"
Write-Output "KAI 5.1 installed successfully."
Write-Output "Install directory: $DestinationRoot"
Write-Output "Extension directory: $installedExtensionDirectory"
Write-Output "Extension ID: $ExtensionId"
