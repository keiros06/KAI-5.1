$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$installPath = Join-Path $root "scripts\install.ps1"
$tokens = $null
$errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($installPath, [ref]$tokens, [ref]$errors)
if ($errors.Count -gt 0) { throw "install.ps1 parser error: $($errors[0].Message)" }
$function = $ast.Find({
    param($node)
    $node -is [Management.Automation.Language.FunctionDefinitionAst] -and
    $node.Name -eq "Replace-FileAtomically"
}, $true)
if ($null -eq $function) { throw "Replace-FileAtomically was not found." }
Invoke-Expression $function.Extent.Text

$smokeRoot = Join-Path $root ".atomic-file-smoke"
$fullRoot = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
$fullSmoke = [IO.Path]::GetFullPath($smokeRoot)
if (-not $fullSmoke.StartsWith($fullRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Unsafe smoke path: $fullSmoke"
}
if (Test-Path -LiteralPath $fullSmoke) { Remove-Item -LiteralPath $fullSmoke -Recurse -Force }
try {
    New-Item -ItemType Directory -Path $fullSmoke -Force | Out-Null
    $destination = Join-Path $fullSmoke "config.txt"
    $temporary = Join-Path $fullSmoke "config.txt.new"
    [IO.File]::WriteAllText($destination, "old", [Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText($temporary, "new", [Text.UTF8Encoding]::new($false))
    Replace-FileAtomically $temporary $destination
    if ([IO.File]::ReadAllText($destination) -ne "new") { throw "Atomic replacement did not commit." }
    if (Test-Path -LiteralPath $temporary) { throw "Atomic replacement left its source file." }
    if (Get-ChildItem -LiteralPath $fullSmoke -Filter "*.kai-replace.*.bak" -File) {
        throw "Atomic replacement left a temporary backup."
    }
    Write-Host "installer-atomic-file: ok" -ForegroundColor Green
}
finally {
    if (Test-Path -LiteralPath $fullSmoke) { Remove-Item -LiteralPath $fullSmoke -Recurse -Force }
}
