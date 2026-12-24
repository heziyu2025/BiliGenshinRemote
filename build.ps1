#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release',
    [switch] $Test,
    [switch] $BrowserTest,
    [string] $WindowsMetadata,
    [string] $MSBuild
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitOperatingSystem -or $env:OS -ne 'Windows_NT') {
    throw 'Build on Windows x64 with Visual Studio 2022 Build Tools.'
}

if (-not $MSBuild) {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path -LiteralPath $vswhere) {
        foreach ($install in (& $vswhere -products '*' -prerelease -version '[17.0,)' -property installationPath)) {
            $candidate = Join-Path $install 'MSBuild\Current\Bin\MSBuild.exe'
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $MSBuild = $candidate; break }
        }
    }
    if (-not $MSBuild) {
        $command = Get-Command MSBuild.exe -ErrorAction SilentlyContinue
        if ($command) { $MSBuild = $command.Source }
    }
}
if (-not $MSBuild) { throw 'Install Visual Studio 2022 Build Tools with .NET desktop build tools or provide -MSBuild.' }
$MSBuild = (Get-Item -LiteralPath $MSBuild).FullName

if (-not $WindowsMetadata) {
    $roots = foreach ($reg in 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows Kits\Installed Roots') {
        Get-ItemPropertyValue -LiteralPath $reg -Name KitsRoot10 -ErrorAction SilentlyContinue
    }
    $default = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10'
    $versions = foreach ($root in (@($roots) + $default | Select-Object -Unique)) {
        if (-not $root) { continue }
        Get-ChildItem -LiteralPath (Join-Path $root 'UnionMetadata') -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^10\.0\.\d+\.\d+$' -and [version]$_.Name -ge [version]'10.0.17763.0' -and (Test-Path -LiteralPath (Join-Path $_.FullName 'Windows.winmd')) }
    }
    $sdk = $versions | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if (-not $sdk) { throw 'Windows SDK 10.0.17763+ is required. You may specify -WindowsMetadata path\to\Windows.winmd.' }
    $WindowsMetadata = Join-Path $sdk.FullName 'Windows.winmd'
}
$WindowsMetadata = (Get-Item -LiteralPath $WindowsMetadata).FullName
$buildTests = $Test -or $BrowserTest
$project = if ($buildTests) { 'tests\BiliGenshinRemote.Tests.csproj' } else { 'src\BiliGenshinRemote.csproj' }
Push-Location -LiteralPath $PSScriptRoot
try {
    Write-Host "MSBuild $MSBuild"
    Write-Host "SDK $WindowsMetadata"
    & $MSBuild $project /nologo /verbosity:minimal /t:Build /nodeReuse:false "/p:Configuration=$Configuration" "/p:WindowsMetadata=$WindowsMetadata"
    if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }
    if ($buildTests) {
        & ".\artifacts\tests\$Configuration\BiliGenshinRemote.Tests.exe"
        if ($LASTEXITCODE -ne 0) { throw "Desktop tests failed ($LASTEXITCODE)" }
        & node.exe tests/cuewords.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Cue tests failed' }
    }
    if ($BrowserTest) {
        & node.exe tests/player.cjs $Configuration
        if ($LASTEXITCODE -ne 0) { throw 'Browser tests failed' }
    }
} finally {
    Pop-Location
}
