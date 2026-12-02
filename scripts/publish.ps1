#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the portable RetroCleaner binaries (self-contained, single-file).

.DESCRIPTION
    Publishes both the WPF GUI and the CLI for the requested runtime, each into
    its own folder under publish/<runtime>/. Results are self-contained, so the
    target machine does not need the .NET runtime installed.

    Output layout:
        publish/<runtime>/app/RetroCleaner.App.exe
        publish/<runtime>/cli/RetroCleaner.Cli.exe
        publish/<runtime>/publish-info.txt

.PARAMETER Runtime
    Runtime identifier to publish for. Default: win-x64.

.PARAMETER Configuration
    Build configuration. Default: Release.

.PARAMETER Version
    Optional version override (for example 0.3.0). Defaults to the version
    declared in RetroCleaner.App.csproj.

.PARAMETER OutputRoot
    Root folder for the publish output. Default: <repo>/publish.

.PARAMETER SkipTests
    Skips the test run that happens before publishing.

.PARAMETER KeepOld
    Keeps previous files in the output folder instead of cleaning it first.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/publish.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/publish.ps1 -Version 0.4.0 -SkipTests
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$Version,

    [string]$OutputRoot,

    [switch]$SkipTests,

    [switch]$KeepOld
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutputRoot) {
    $OutputRoot = Join-Path $repoRoot 'publish'
}

$solution = Join-Path $repoRoot 'RetroCleaner.slnx'
$appProject = Join-Path $repoRoot 'src\RetroCleaner.App\RetroCleaner.App.csproj'
$cliProject = Join-Path $repoRoot 'src\RetroCleaner.Cli\RetroCleaner.Cli.csproj'

$targetRoot = Join-Path $OutputRoot $Runtime
$appOutput = Join-Path $targetRoot 'app'
$cliOutput = Join-Path $targetRoot 'cli'

function Invoke-DotNet {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    Write-Host "> dotnet $($Arguments -join ' ')" -ForegroundColor DarkGray
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE."
    }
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

Write-Host ''
Write-Host 'RetroCleaner portable publish' -ForegroundColor Cyan
Write-Host "  runtime       : $Runtime"
Write-Host "  configuration : $Configuration"
Write-Host "  output        : $targetRoot"
Write-Host ''

if (Test-Path -LiteralPath $targetRoot) {
    if ($KeepOld) {
        Write-Host 'Keeping previous output (-KeepOld).' -ForegroundColor Yellow
    }
    else {
        Write-Host 'Cleaning previous output...' -ForegroundColor DarkGray
        Remove-Item -LiteralPath $targetRoot -Recurse -Force
    }
}

New-Item -ItemType Directory -Path $appOutput -Force | Out-Null
New-Item -ItemType Directory -Path $cliOutput -Force | Out-Null

if (-not $SkipTests) {
    Write-Host ''
    Write-Host 'Running tests...' -ForegroundColor Cyan
    Invoke-DotNet -Arguments @('test', $solution, '-c', $Configuration, '--nologo')
}

$publishArgs = @(
    'publish',
    '-c', $Configuration,
    '-r', $Runtime,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none',
    '-p:DebugSymbols=false',
    '-p:SatelliteResourceLanguages=en',
    '--nologo'
)

if ($Version) {
    $publishArgs += "-p:Version=$Version"
}

Write-Host ''
Write-Host 'Publishing GUI...' -ForegroundColor Cyan
Invoke-DotNet -Arguments ($publishArgs + @($appProject, '--output', $appOutput))

Write-Host ''
Write-Host 'Publishing CLI...' -ForegroundColor Cyan
Invoke-DotNet -Arguments ($publishArgs + @($cliProject, '--output', $cliOutput))

# publish-info.txt helps identify a build later, when attaching it to a release.
$appExe = Join-Path $appOutput 'RetroCleaner.App.exe'
$cliExe = Join-Path $cliOutput 'RetroCleaner.Cli.exe'

$appVersion = ''
if (Test-Path -LiteralPath $appExe) {
    $appVersion = (Get-Item -LiteralPath $appExe).VersionInfo.FileVersion
}

$gitCommit = 'unknown'
$gitBranch = 'unknown'
Push-Location $repoRoot
try {
    $commit = & git rev-parse --short HEAD 2>$null
    if ($LASTEXITCODE -eq 0 -and $commit) { $gitCommit = $commit.Trim() }
    $branch = & git rev-parse --abbrev-ref HEAD 2>$null
    if ($LASTEXITCODE -eq 0 -and $branch) { $gitBranch = $branch.Trim() }
}
finally {
    Pop-Location
}

$info = @(
    "RetroCleaner portable build",
    "built:         $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
    "runtime:       $Runtime",
    "configuration: $Configuration",
    "version:       $appVersion",
    "commit:        $gitCommit",
    "branch:        $gitBranch",
    "gui:           app\RetroCleaner.App.exe",
    "cli:           cli\RetroCleaner.Cli.exe"
)
$infoPath = Join-Path $targetRoot 'publish-info.txt'
$info | Set-Content -LiteralPath $infoPath -Encoding ASCII

Write-Host ''
Write-Host 'Publish finished' -ForegroundColor Green

foreach ($path in @($appExe, $cliExe)) {
    if (Test-Path -LiteralPath $path) {
        $size = (Get-Item -LiteralPath $path).Length
        Write-Host ("  {0,-28} {1,10}" -f $path.Replace($targetRoot + '\', ''), (Format-Size $size))
    }
    else {
        throw "Expected output not found: $path"
    }
}

Write-Host "  publish-info.txt             $infoPath"
Write-Host ''
Write-Host 'Run the GUI with: ' -NoNewline -ForegroundColor DarkGray
Write-Host $appExe
Write-Host 'Run the CLI with: ' -NoNewline -ForegroundColor DarkGray
Write-Host "$cliExe --help"
Write-Host ''
