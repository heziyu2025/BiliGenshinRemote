#requires -Version 5.1
# Run on a checkout after build.ps1. This script never contacts the network.
[CmdletBinding()]
param([ValidateSet('Debug','Release')][string] $Configuration = 'Release', [switch] $ShowFileHash)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location -LiteralPath $root
try {
    $release = Join-Path $root "artifacts\$Configuration"
    $binary = @(Get-ChildItem -LiteralPath $release -Filter '*.exe' -File)
    if ($binary.Count -ne 1) { throw 'Expected one desktop executable.' }
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($binary[0].FullName))
    $names = $assembly.GetManifestResourceNames()
    foreach ($asset in 'panel.js','support.js','cue-rules.js','cues.js','panel.css') {
        if ($asset -notin $names) { throw "Missing embedded resource: $asset" }
        $stream = $assembly.GetManifestResourceStream($asset)
        $reader = [IO.StreamReader]::new($stream)
        try {
            $expected = [IO.File]::ReadAllText((Join-Path $root "src\Panel\$asset"))
            if ($reader.ReadToEnd() -cne $expected) { throw "Outdated embedded resource: $asset" }
        } finally { $reader.Dispose() }
    }
    if ($Configuration -eq 'Release' -and @(Get-ChildItem $release -File).Count -ne 1) {
        throw 'Release output contains extra files. Build in a clean checkout.'
    }
    Write-Host "PASS desktop version $($assembly.GetName().Version) and embedded resources"
    if ($ShowFileHash) {
        Write-Host "SHA256 $((Get-FileHash -LiteralPath $binary[0].FullName).Hash)"
    }

    $git = Join-Path $root '.git'
    if (Test-Path -LiteralPath $git) {
        $files = @(git -c core.quotepath=false ls-files --cached)
        if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { throw 'No tracked files.' }
    } else {
        $files = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | ForEach-Object {
            $_.FullName.Substring($root.Length + 1).Replace('\','/')
        } | Where-Object { $_ -notmatch '^(artifacts|tests/node_modules)/' })
    }
    $private = '(^|/)(\.env(?:\..*)?|\.npmrc|DevToolsActivePort|node_modules|artifacts|\.vs|\.git|work|qa|bin|obj|GenshinBiliRemote)(/|$)|\.(exe|dll|log|dump|dmp|pdb|bak|tmp|har|p12|pfx|key|pem|zip|db|sqlite)$|\.invalid-'
    $markers = @(
        '(?i)\b[A-Z]:[\\/]+Users[\\/]+(?!Public[\\/])[^\\/\s]+[\\/]',
        '-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----',
        '\b(?:gh[pousr]_[a-zA-Z0-9]{30,}|github_pat_[a-zA-Z0-9_]{40,})\b',
        '(?i)(?:SESSDATA|bili_jct|DedeUserID)\s*=\s*[^\s;]{4,}',
        '(?i)(?:^|[?&])(?:access_key|auth_key|token|sign)=[a-z0-9%._-]{10,}'
    )
    foreach ($item in $files) {
        if ($item -match $private) { throw "Private file or build output: $item" }
        if ($item -like '*.json' -and $item -notin 'tests/package.json','tests/package-lock.json') {
            throw "Unexpected JSON. Review for private data: $item"
        }
        if ($item -in 'src/remote.ico','docs/preview.png') { continue }
        $content = [IO.File]::ReadAllText((Join-Path $root $item))
        if ($content.IndexOf([char]0) -ge 0) { throw "Unexpected binary file: $item" }
        foreach ($pattern in $markers) {
            if ($content -match $pattern) { throw "Review potential sensitive data in $item" }
        }
    }
    Write-Host "PASS $($files.Count) source files checked for common local artifacts and secrets"
} finally {
    Pop-Location
}
