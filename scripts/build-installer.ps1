#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the RetroCleaner Windows installer with Inno Setup.

.DESCRIPTION
    Publishes the portable GUI/CLI (unless -SkipPublish is used) and compiles
    installer/RetroCleaner.iss into a per-user setup executable.

    Output:
        publish/<runtime>/installer/RetroCleaner-<version>-<runtime>-setup.exe
        publish/<runtime>/installer/RetroCleaner-<version>-<runtime>-setup.exe.sha256

.PARAMETER Version
    Version override (MAJOR.MINOR.PATCH). Defaults to the version in
    Directory.Build.props (falling back to the app csproj).

.PARAMETER Runtime
    Runtime identifier used by publish.ps1. Default: win-x64.
    The installer wizard is currently x64-compatible only.

.PARAMETER Configuration
    Build configuration. Default: Release.

.PARAMETER OutputRoot
    Root folder for the publish output. Default: <repo>/publish.

.PARAMETER Iscc
    Explicit path to ISCC.exe. When omitted, common install locations and the
    registry are checked.

.PARAMETER SkipPublish
    Reuses the existing publish/<runtime> output instead of publishing again.

.PARAMETER SkipTests
    Skips the test run performed by publish.ps1.

.PARAMETER KeepOld
    Keeps previous publish files instead of cleaning the output folder.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -SkipPublish -SkipTests
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release',
    [string]$OutputRoot,
    [string]$Iscc,
    [switch]$SkipPublish,
    [switch]$SkipTests,
    [switch]$KeepOld
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutputRoot) {
    $OutputRoot = Join-Path $repoRoot 'publish'
}
$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)

$appProject = Join-Path $repoRoot 'src\RetroCleaner.App\RetroCleaner.App.csproj'
$propsFile = Join-Path $repoRoot 'Directory.Build.props'
$issPath = Join-Path $repoRoot 'installer\RetroCleaner.iss'
$publishRoot = Join-Path $OutputRoot $Runtime
$appExe = Join-Path $publishRoot "app\RetroCleaner.App.exe"
$cliExe = Join-Path $publishRoot "cli\RetroCleaner.Cli.exe"
$installerDir = Join-Path $publishRoot 'installer'

function Get-ProjectVersion {
    param([string]$Path)

    [xml]$xml = Get-Content -LiteralPath $Path
    foreach ($group in @($xml.Project.PropertyGroup)) {
        if ($group.Version) {
            return [string]$group.Version
        }
    }

    throw "No <Version> found in $Path"
}

function Find-Iscc {
    param([string]$Explicit)

    if ($Explicit) {
        if (-not (Test-Path -LiteralPath $Explicit)) {
            throw "ISCC.exe not found at '$Explicit'."
        }
        return (Resolve-Path -LiteralPath $Explicit).Path
    }

    if ($env:INNO_SETUP_ISCC -and (Test-Path -LiteralPath $env:INNO_SETUP_ISCC)) {
        return (Resolve-Path -LiteralPath $env:INNO_SETUP_ISCC).Path
    }

    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
    )

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
    }

    $uninstallKeys = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1'
    )

    foreach ($key in $uninstallKeys) {
        $entry = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        if ($entry -and $entry.InstallLocation) {
            $candidate = Join-Path $entry.InstallLocation 'ISCC.exe'
            if (Test-Path -LiteralPath $candidate) {
                return (Resolve-Path -LiteralPath $candidate).Path
            }
        }
    }

    throw "ISCC.exe not found. Install Inno Setup 6 first: winget install JRSoftware.InnoSetup"
}

function Format-Size {
    param([long]$Bytes)

    $units = @('B', 'KB', 'MB', 'GB')
    $value = [double]$Bytes
    $index = 0
    while ($value -ge 1024 -and $index -lt ($units.Count - 1)) {
        $value = $value / 1024
        $index++
    }

    return ('{0:N1} {1}' -f $value, $units[$index])
}

if ($Runtime -ne 'win-x64') {
    throw "The installer is currently x64-compatible only (runtime: $Runtime). Use scripts/publish.ps1 for other runtimes."
}

if (-not $Version) {
    $versionFile = if (Test-Path -LiteralPath $propsFile) { $propsFile } else { $appProject }
    $Version = Get-ProjectVersion -Path $versionFile
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid version '$Version'. Use MAJOR.MINOR.PATCH (for example 0.3.4)."
}

Write-Host ''
Write-Host 'RetroCleaner installer' -ForegroundColor Cyan
Write-Host "  version       : $Version"
Write-Host "  runtime       : $Runtime"
Write-Host "  configuration : $Configuration"
Write-Host "  publish dir   : $publishRoot"
Write-Host ''

if (-not $SkipPublish) {
    $publishArgs = @{
        Runtime       = $Runtime
        Configuration = $Configuration
        Version       = $Version
        OutputRoot    = $OutputRoot
    }
    if ($SkipTests) { $publishArgs.SkipTests = $true }
    if ($KeepOld) { $publishArgs.KeepOld = $true }

    & (Join-Path $PSScriptRoot 'publish.ps1') @publishArgs
}

foreach ($path in @($appExe, $cliExe)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing publish output: $path. Run scripts/publish.ps1 first."
    }
}

$isccPath = Find-Iscc -Explicit $Iscc

if (Test-Path -LiteralPath $installerDir) {
    Write-Host 'Cleaning previous installer output...' -ForegroundColor DarkGray
    Remove-Item -LiteralPath $installerDir -Recurse -Force
}
New-Item -ItemType Directory -Path $installerDir -Force | Out-Null

Write-Host ''
Write-Host 'Compiling installer...' -ForegroundColor Cyan
Write-Host "  iscc          : $isccPath" -ForegroundColor DarkGray

$isccArgs = @(
    "/DMyAppVersion=$Version",
    "/DMyRuntime=$Runtime",
    "/DMySourceDir=$publishRoot",
    "/DMyOutputDir=$installerDir",
    $issPath
)

& $isccPath @isccArgs
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed with exit code $LASTEXITCODE."
}

$setupName = "RetroCleaner-$Version-$Runtime-setup.exe"
$setupPath = Join-Path $installerDir $setupName
if (-not (Test-Path -LiteralPath $setupPath)) {
    throw "Expected installer not found: $setupPath"
}

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $setupPath).Hash.ToLower()
$hashPath = "$setupPath.sha256"
"$hash  $setupName" | Set-Content -LiteralPath $hashPath -Encoding ASCII

Write-Host ''
Write-Host 'Installer finished' -ForegroundColor Green
Write-Host ("  {0,-52} {1,10}" -f $setupName, (Format-Size (Get-Item -LiteralPath $setupPath).Length))
Write-Host "  $hashPath"
Write-Host ''
