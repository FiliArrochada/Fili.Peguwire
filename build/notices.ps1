<#
.SYNOPSIS
  Writes a head's THIRD-PARTY-NOTICES.md: every package that build ships, with its licence, copyright
  and project page, the licence and notice files the package carries, and the .NET runtime's notices
  (every head carries its runtime). The desktop's is at the repository root (shipped beside the
  executable); a single-view head's is in its project folder, embedded in the app (About reads it).

.DESCRIPTION
  Reads the release restore of the head (its obj/project.assets.json for the runtime), keeps only
  packages that put files into the app (runtime or native assets), and reads each package's nuspec
  and files from the NuGet cache. A package with only a licence expression gets the SPDX text of
  that licence (fetched once per licence). Identical texts are written once. Run it after any
  dependency change and commit the result; build/pack.ps1 runs it too.

.EXAMPLE
  pwsh build/notices.ps1
  pwsh build/notices.ps1 -Head Browser     # also Android, iOS: run all four after a dependency change
#>
[CmdletBinding()]
param(
    [ValidateSet('Desktop', 'Browser', 'Android', 'iOS')]
    [string]$Head = 'Desktop',
    # Desktop: win-x64 (the committed copy), linux-x64, osx-*. The other heads have one each.
    [string]$Runtime,
    # The same terminal-control source the build uses (a patched clone ships its own files and notices).
    [string]$TerminalSrc = $env:DevolutionsTerminalSrc,
    # A publish folder: notice and licence files found there (shipped by a dependency's build) are added too.
    [string]$PublishDir,
    # Where to write; default the head's committed copy (the desktop's, win-x64, at the repository root).
    [string]$OutFile
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$headDir = Join-Path $repo "src/Fili.Peguwire.$Head"
$project = Join-Path $headDir "Fili.Peguwire.$Head.csproj"
if (-not $Runtime) {
    $Runtime = @{ Desktop = 'win-x64'; Browser = 'browser-wasm'; Android = 'android-arm64'; iOS = 'ios-arm64' }[$Head]
}
# The runtime packs the head carries: .NET's (CoreCLR on the desktop, Mono elsewhere), and on a phone
# the platform's own (name pattern, title, licence, copyright, project page).
$runtimePacks = @(, @(
    $(if ($Head -eq 'Desktop') { "microsoft.netcore.app.runtime.$Runtime" } else { "microsoft.netcore.app.runtime.mono.$Runtime" }),
    'Microsoft .NET runtime', 'MIT', '.NET Foundation and Contributors', 'https://github.com/dotnet/runtime'))
if ($Head -eq 'Android') { $runtimePacks += , @("microsoft.android.runtime.mono.*.$Runtime", '.NET for Android runtime', 'MIT', 'Microsoft Corporation', 'https://github.com/dotnet/android') }
if ($Head -eq 'iOS') { $runtimePacks += , @("microsoft.ios.runtime.$Runtime.*", '.NET for iOS runtime', 'MIT', 'Microsoft Corporation', 'https://github.com/dotnet/macios') }

$restoreArgs = @('restore', $project, '-p:Configuration=Release', '-r', $Runtime, '-v', 'q')
if ($TerminalSrc) { $restoreArgs += "-p:DevolutionsTerminalSrc=$TerminalSrc" }
& dotnet @restoreArgs | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'restore failed' }
$assets = Get-Content (Join-Path $headDir 'obj/project.assets.json') -Raw | ConvertFrom-Json
$cache = @($assets.packageFolders.PSObject.Properties.Name)[0]
$target = $assets.targets.PSObject.Properties | Where-Object { $_.Name -like "*/$Runtime" } | Select-Object -First 1
if (-not $target) { throw "no $Runtime target in the assets file" }

function Test-Ships($id, $entry) {
    # Native libraries a build target links into the app (SkiaSharp and HarfBuzz for WebAssembly).
    if ($Runtime -eq 'browser-wasm' -and $id -like '*.NativeAssets.WebAssembly' -and $entry.build) { return $true }
    foreach ($key in 'runtime', 'native', 'runtimeTargets') {
        $group = $entry.$key
        if ($group) { foreach ($f in $group.PSObject.Properties.Name) { if (-not $f.EndsWith('_._')) { return $true } } }
    }
    return $false
}

function Read-Text($path) { (Get-Content $path -Raw -Encoding UTF8).Trim() -replace "`r`n", "`n" }

$texts = [ordered]@{}   # hash -> @{ Title; Text }
function Add-Text($title, $text) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $hash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-', '').Substring(0, 12)
    if (-not $texts.Contains($hash)) { $texts[$hash] = @{ Title = $title; Text = $text } }
    return $hash
}

$spdx = @{}
function Get-Spdx($id) {
    if (-not $spdx.ContainsKey($id)) {
        $url = "https://raw.githubusercontent.com/spdx/license-list-data/main/text/$id.txt"
        $spdx[$id] = (Invoke-WebRequest -Uri $url -UseBasicParsing).Content.Trim() -replace "`r`n", "`n"
    }
    return $spdx[$id]
}

$entries = @()
foreach ($lib in $target.Value.PSObject.Properties | Sort-Object Name) {
    $id, $version = $lib.Name.Split('/')
    $entry = $lib.Value
    # The app's own projects (the shared base, the translations) are not third-party.
    if ($entry.type -eq 'project' -and $id -like 'Fili.Peguwire*') { continue }
    if ($entry.type -eq 'project') {
        # A project reference (a library not on nuget.org yet): its repository's LICENSE.
        $dir = Split-Path -Parent (Join-Path $headDir $assets.libraries.($lib.Name).path)
        while ($dir -and -not (Test-Path (Join-Path $dir 'LICENSE'))) { $dir = Split-Path -Parent $dir }
        if (-not $dir) { throw "no LICENSE above project $id" }
        $text = Read-Text (Join-Path $dir 'LICENSE')
        $kind = if ($text -match '(?m)^\s*(The )?MIT License') { 'MIT' } else { 'see text' }
        $copyright = if ($text -match '(?m)^Copyright[^\n]*') { $Matches[0] } else { '' }
        $entries += @{ Id = $id; Version = $version; Licence = $kind; Copyright = $copyright; Url = ''; Texts = @(Add-Text "$id licence" $text) }
        continue
    }
    if (-not (Test-Ships $id $entry)) { continue }

    $dir = Join-Path $cache $assets.libraries.($lib.Name).path
    [xml]$nuspec = Get-Content (Get-ChildItem $dir -Filter *.nuspec | Select-Object -First 1).FullName
    $meta = $nuspec.package.metadata
    $licence = if ($meta.license) { $meta.license.'#text' } else { $meta.licenseUrl }
    $files = @()
    if ($meta.license -and $meta.license.type -eq 'file') { $files += Join-Path $dir $meta.license.'#text' }
    $files += Get-ChildItem $dir -File | Where-Object { $_.Name -match '^(licen[cs]e|third[-_]?party)' } | ForEach-Object FullName
    $hashes = @()
    foreach ($f in ($files | Select-Object -Unique)) { $hashes += Add-Text "$id $(Split-Path -Leaf $f)" (Read-Text $f) }
    if ($hashes.Count -eq 0 -and $meta.license -and $meta.license.type -eq 'expression') {
        foreach ($spdxId in ($licence -split '\s+(?:AND|OR|WITH)\s+')) { $hashes += Add-Text "$spdxId (SPDX text)" (Get-Spdx $spdxId.Trim('()')) }
    }
    $entries += @{ Id = $id; Version = $version; Licence = $licence; Copyright = "$($meta.copyright)"; Url = "$($meta.projectUrl)"; Texts = $hashes }
}

# The runtime ships inside every head's build: a runtime pack from the NuGet cache (a self-contained
# publish) or the dotnet install's packs folder (a workload's).
$dotnetPacks = Join-Path (Split-Path -Parent (Get-Command dotnet).Source) 'packs'
foreach ($pack in $runtimePacks) {
    $name, $title, $licence, $copyright, $url = $pack
    $dir = @($cache, $dotnetPacks) | ForEach-Object { Get-ChildItem $_ -Directory -Filter $name -ErrorAction SilentlyContinue } |
        Select-Object -First 1
    $version = if ($dir) {
        Get-ChildItem $dir.FullName -Directory | Where-Object { $_.Name -match '^\d' -and ($name -notlike 'microsoft.netcore.*' -or $_.Name -like '10.*') } |
            Sort-Object { [version]($_.Name -replace '-.*$', '') } | Select-Object -Last 1
    }
    if (-not $version) {
        Write-Warning "No $name in the NuGet cache or $($dotnetPacks): build the head for $Runtime once (the desktop: build/pack.ps1), then run this again."
        continue
    }
    $hashes = @(Get-ChildItem $version.FullName -File | Where-Object { $_.Name -match '^(licen[cs]e|third[-_]?party)' } |
        ForEach-Object { Add-Text "$title $($_.Name)" (Read-Text $_.FullName) })
    $entries += @{ Id = $title; Version = $version.Name; Licence = $licence; Copyright = $copyright; Url = $url; Texts = $hashes }
}

if ($PublishDir) {
    # Notice files a dependency's build drops into the output (not in any package root).
    $own = 'LICENSE.txt', 'THIRD-PARTY-NOTICES.md'
    $found = @(Get-ChildItem $PublishDir -File | Where-Object { $_.Name -match '(?i)(notice|licen[cs]e)' -and $own -notcontains $_.Name } |
        ForEach-Object { Add-Text $_.Name (Read-Text $_.FullName) })
    if ($found.Count -gt 0) {
        $entries += @{ Id = 'Notice files shipped in the build'; Version = ''; Licence = 'see text'; Copyright = ''; Url = ''; Texts = $found }
    }
}

$out = New-Object Text.StringBuilder
[void]$out.AppendLine('# Third-party notices')
[void]$out.AppendLine()
[void]$out.AppendLine('Peguwire is copyright (c) FiliArrochada, all rights reserved (see LICENSE). It ships the')
[void]$out.AppendLine('components below, each under its own licence. Herdr Core is a separate program and is not shipped.')
[void]$out.AppendLine("Generated by build/notices.ps1 for the $Head head, $Runtime; do not edit by hand.")
[void]$out.AppendLine()
[void]$out.AppendLine('| Component | Version | Licence | Copyright |')
[void]$out.AppendLine('|---|---|---|---|')
foreach ($e in $entries) {
    $name = if ($e.Url) { "[$($e.Id)]($($e.Url))" } else { $e.Id }
    [void]$out.AppendLine("| $name | $($e.Version) | $($e.Licence) | $($e.Copyright -replace '\|', '/') |")
}
[void]$out.AppendLine()
[void]$out.AppendLine('## Licence and notice texts')
foreach ($hash in $texts.Keys) {
    $users = ($entries | Where-Object { $_.Texts -contains $hash } | ForEach-Object Id) -join ', '
    [void]$out.AppendLine()
    [void]$out.AppendLine("### $($texts[$hash].Title)")
    [void]$out.AppendLine()
    [void]$out.AppendLine("Applies to: $users")
    [void]$out.AppendLine()
    [void]$out.AppendLine('```text')
    [void]$out.AppendLine($texts[$hash].Text)
    [void]$out.AppendLine('```')
}
$path = if ($OutFile) { $OutFile } elseif ($Head -eq 'Desktop') { Join-Path $repo 'THIRD-PARTY-NOTICES.md' } else { Join-Path $headDir 'THIRD-PARTY-NOTICES.md' }
[IO.File]::WriteAllText($path, $out.ToString().Replace("`r`n", "`n"), (New-Object Text.UTF8Encoding $false))
Write-Output "Wrote $path ($($entries.Count) components, $($texts.Count) texts)"
