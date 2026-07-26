$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

function Parse-Script {
    param([string]$Path)
    $tokens = $null
    $errors = $null
    $ast = [Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($errors.Count -gt 0) {
        throw "$Path has parser errors: $($errors[0].Message)"
    }
    return $ast
}

$installPath = Join-Path $root "scripts\install.ps1"
$uninstallPath = Join-Path $root "scripts\uninstall.ps1"
$packagePath = Join-Path $root "scripts\package.ps1"
$releasePath = Join-Path $root "scripts\build-release.ps1"
$launcherPath = Join-Path $root "scripts\uninstall-launcher.ps1"
$silentLauncherPath = Join-Path $root "scripts\uninstall-silent.vbs"
$legalDialogPath = Join-Path $root "src\KAI.Installer\LegalDialog.cs"

$installAst = Parse-Script $installPath
foreach ($path in @($uninstallPath, $packagePath, $releasePath, $launcherPath)) {
    [void](Parse-Script $path)
}
$parameters = $installAst.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath }
Assert-True ($parameters -contains "DestinationRoot") "install.ps1 does not accept DestinationRoot."
Assert-True ($parameters -contains "CreateDesktopShortcut") "install.ps1 does not accept CreateDesktopShortcut."
Assert-True ($parameters -contains "ApoConfigPath") "install.ps1 does not accept ApoConfigPath."
Assert-True ($parameters -contains "AcceptedLicenseVersion") "install.ps1 does not require legal acceptance."

$install = Get-Content -LiteralPath $installPath -Raw -Encoding UTF8
$uninstall = Get-Content -LiteralPath $uninstallPath -Raw -Encoding UTF8
$package = Get-Content -LiteralPath $packagePath -Raw -Encoding UTF8
$release = Get-Content -LiteralPath $releasePath -Raw -Encoding UTF8
$legalDialog = Get-Content -LiteralPath $legalDialogPath -Raw -Encoding UTF8
$installerForm = Get-Content -LiteralPath (Join-Path $root "src\KAI.Installer\InstallerForm.cs") -Raw -Encoding UTF8

foreach ($marker in @(
    "KAI_PROGRESS|",
    "CurrentVersion\Uninstall\KAI51",
    "ProgramData",
    "uninstall-launcher.ps1",
    "uninstall-silent.vbs",
    "destinationRoot",
    "extensionDirectory"
)) {
    Assert-True ($install.Contains($marker)) "install.ps1 is missing marker: $marker"
}
Assert-True ($uninstall.Contains("Assert-SafeDestination")) "uninstall path validation is missing."
Assert-True ($uninstall.Contains("CurrentVersion\Uninstall\KAI51")) "uninstall registry cleanup is missing."
Assert-True ($package.Contains("uninstall-launcher.ps1")) "Package omits uninstall launcher."
Assert-True ($package.Contains("uninstall-silent.vbs")) "Package omits silent uninstall bootstrap."
Assert-True ((Test-Path -LiteralPath $silentLauncherPath -PathType Leaf)) "Silent uninstall bootstrap is missing."
Assert-True ($install.Contains('System32\wscript.exe')) "Windows uninstall still starts through a console host."
Assert-True ($package.Contains("ИНСТРУКЦИЯ.txt")) "Package omits Russian instruction."
Assert-True ($release.Contains("KAI-5.1-Setup.exe")) "Final archive omits generic Setup name."
Assert-True ($release.Contains('Join-Path $projectRoot "extension"')) "Final archive omits extension directory."
Assert-True (-not $install.Contains('[IO.File]::Replace($temporaryConfig, $configPath, $null)')) "install.ps1 still uses a null File.Replace backup path."
Assert-True (-not $uninstall.Contains('[IO.File]::Replace($temporaryConfig, $configPath, $null)')) "uninstall.ps1 still uses a null File.Replace backup path."
Assert-True ($install.Contains('Replace-FileAtomically $temporaryConfig $configPath')) "install.ps1 does not use the PS 5.1-compatible atomic replacement helper."
Assert-True ($uninstall.Contains('Replace-FileAtomically $temporaryConfig $configPath')) "uninstall.ps1 does not use the PS 5.1-compatible atomic replacement helper."
Assert-True ($install.Contains('function Stop-KaiProcessesAndWait')) "Installer does not wait for KAI processes to release files."
Assert-True ($install.Contains('function Move-DirectoryWithRetry')) "Installer file swap retry helper is missing."
Assert-True ($install.Contains('Move-DirectoryWithRetry $installDirectory $previousApp')) "Existing app update does not use the retrying file swap."
Assert-True ($legalDialog.Contains("item.FullName.Replace('\\', '/')")) "Legal document lookup does not normalize Windows ZIP separators."
Assert-True ($legalDialog.Contains('normalized.EndsWith("/" + expected')) "Legal document lookup does not support a versioned ZIP root."
Assert-True (-not $legalDialog.Contains("new TabControl")) "Legal dialog still uses native TabControl navigation."
Assert-True ($legalDialog.Contains("LegalNavButton")) "Legal dialog custom document navigation is missing."
Assert-True ($legalDialog.Contains("LegalRtfFormatter")) "Legal dialog document typography formatter is missing."
Assert-True ($installerForm.Contains('start.ArgumentList.Add("--new-tab")')) "Chrome launcher does not request a new tab."
Assert-True ($installerForm.Contains('start.ArgumentList.Add("chrome://extensions/")')) "Chrome launcher omits the internal extensions URL."
Assert-True ($installerForm.Contains('UseShellExecute = false')) "Chrome launcher still delegates the internal URL to Windows Shell."
Assert-True ($installerForm.Contains('FlowDirection = FlowDirection.RightToLeft')) "Installer navigation is not pinned to the safe right edge."
Assert-True ($installerForm.Contains('WrapContents = false')) "Installer navigation can still wrap below the footer."
Assert-True (-not $installerForm.Contains('MaximumSize = new Size(520, 100)')) "Installer footer still has the clipping-prone fixed action width."
Assert-True ($release.Contains('build-installer.ps1')) "Final release no longer rebuilds Setup."
$buildInstaller = Get-Content -LiteralPath (Join-Path $root "scripts\build-installer.ps1") -Raw -Encoding UTF8
Assert-True ($buildInstaller.Contains('[IO.File]::Replace($temporaryTarget, $targetPath, $previousTarget, $true)')) "Setup artifact replacement is not atomic."

Write-Host "installer-static: ok" -ForegroundColor Green
