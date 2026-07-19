$ErrorActionPreference = "Stop"
$uninstaller = Join-Path $PSScriptRoot "uninstall.ps1"
$logPath = Join-Path $env:LOCALAPPDATA "SurroundStudio\uninstaller.log"
try {
    if (-not (Test-Path -LiteralPath $uninstaller -PathType Leaf)) {
        throw "KAI 5.1 uninstaller was not found."
    }
    $argumentLine = "-NoProfile -ExecutionPolicy Bypass -File `"$uninstaller`""
    $process = Start-Process -FilePath (Join-Path $PSHOME "powershell.exe") `
        -ArgumentList $argumentLine `
        -Verb RunAs `
        -WindowStyle Hidden `
        -Wait `
        -PassThru
    if ($process.ExitCode -ne 0) {
        throw "The uninstaller returned exit code $($process.ExitCode)."
    }
    Add-Type -AssemblyName System.Windows.Forms
    [Windows.Forms.MessageBox]::Show(
        "KAI 5.1 удалён. Equalizer APO оставлен в безопасном bypass.",
        "KAI 5.1",
        [Windows.Forms.MessageBoxButtons]::OK,
        [Windows.Forms.MessageBoxIcon]::Information) | Out-Null
}
catch {
    Add-Type -AssemblyName System.Windows.Forms
    [Windows.Forms.MessageBox]::Show(
        "Удаление не завершено: $($_.Exception.Message)`n`nЖурнал: $logPath",
        "KAI 5.1",
        [Windows.Forms.MessageBoxButtons]::OK,
        [Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    exit 1
}
