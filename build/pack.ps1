<#
.SYNOPSIS
  Builds Peguwire's installer and update packages with Velopack (packId Peguwire) for one OS.

.DESCRIPTION
  1. Publishes the app self-contained for the runtime, in Release, into artifacts/publish/<runtime>.
  2. Writes the third-party notices for that build (build/notices.ps1) into its output; for
     win-x64 also THIRD-PARTY-NOTICES.md at the repository root, the committed copy.
  3. Packs it with vpk (pinned in dotnet-tools.json) into artifacts/releases. Windows:
     Peguwire-win-Setup.exe (per-user, no admin) and a portable zip. Linux: Peguwire.AppImage.
     Every OS: full and delta packages and its feed files (releases.<os>.json) to upload.

  Windows and Linux packages are made from Windows (vpk's [linux] directive). macOS packages are
  made only on a Mac: vpk cannot pack (or sign and notarise) an app bundle from another OS.

  The installers never install, start or update Herdr Core (ADR-0003); the app's settings are
  not touched by install, update or uninstall.

.PARAMETER Runtime
  win-x64 (default), linux-x64, osx-arm64 or osx-x64.
.PARAMETER Version
  Release version; default: <Version> in Directory.Build.props.
.PARAMETER UpdateUrl
  Where installed copies look for updates: a GitHub repository URL (its releases) or a plain feed
  URL or folder. Empty: this build never checks.
.PARAMETER TerminalSrc
  A patched devolutions-terminal clone (input sources, ADR-0004); default: $env:DevolutionsTerminalSrc.
  Without one the published control package is used and the script says so.

.EXAMPLE
  pwsh build/pack.ps1 -UpdateUrl https://github.com/<owner>/<repo>
  pwsh build/pack.ps1 -Runtime linux-x64 -UpdateUrl https://github.com/<owner>/<repo>
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'linux-x64', 'osx-arm64', 'osx-x64')]
    [string]$Runtime = 'win-x64',
    [string]$Version,
    [string]$UpdateUrl = '',
    [string]$TerminalSrc = $env:DevolutionsTerminalSrc
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$os = $Runtime.Split('-')[0]          # win, linux, osx: also vpk's directive and feed suffix
$hostOs = if ($IsMacOS) { 'osx' } elseif ($IsLinux) { 'linux' } else { 'win' }
if ($os -eq 'osx' -and $hostOs -ne 'osx') {
    throw 'macOS packages are made on a Mac: vpk cannot build, sign or notarise an app bundle from another OS.'
}
if (-not $Version) {
    [xml]$props = Get-Content (Join-Path $repo 'Directory.Build.props')
    $Version = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
}
$publish = Join-Path $repo "artifacts/publish/$Runtime"
$releases = Join-Path $repo 'artifacts/releases'
$mainExe = if ($os -eq 'win') { 'Fili.Peguwire.Desktop.exe' } else { 'Fili.Peguwire.Desktop' }

# The releases folder accumulates versions (deltas are made against the previous one), and vpk refuses
# a version it already holds.
$feed = Join-Path $releases "releases.$os.json"
if ((Test-Path $feed) -and ((Get-Content $feed -Raw | ConvertFrom-Json).Assets | Where-Object Version -eq $Version)) {
    throw "artifacts/releases already holds $os ${Version}: raise <Version> in Directory.Build.props, or delete artifacts/releases to start over."
}

Push-Location $repo
try {
    if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
    $publishArgs = @('publish', 'src/Fili.Peguwire.Desktop/Fili.Peguwire.Desktop.csproj', '-c', 'Release', '-r', $Runtime, '--self-contained',
        '-o', $publish, "-p:Version=$Version", "-p:PeguwireUpdateUrl=$UpdateUrl", '-v', 'q', '-nologo')
    if ($TerminalSrc) { $publishArgs += "-p:DevolutionsTerminalSrc=$TerminalSrc" }
    else { Write-Warning 'No patched terminal control (TerminalSrc): packing with the published package, input sources off.' }
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

    # Notices from what this build really ships (same control source, plus files found in the output).
    $notices = Join-Path $publish 'THIRD-PARTY-NOTICES.md'
    & (Join-Path $PSScriptRoot 'notices.ps1') -Runtime $Runtime -TerminalSrc $TerminalSrc -PublishDir $publish -OutFile $notices
    if ($Runtime -eq 'win-x64') { Copy-Item $notices (Join-Path $repo 'THIRD-PARTY-NOTICES.md') -Force }

    & dotnet tool restore | Out-Null
    $vpk = @('vpk')
    if ($os -ne $hostOs) { $vpk += "[$os]" }   # cross-packing directive (Linux from Windows)
    # The installer's and the AppImage's icon (build/icon.ps1); a Mac pack would need an .icns.
    $icon = if ($os -eq 'win') { 'src/Fili.Peguwire.Desktop/peguwire.ico' } else { 'src/Fili.Peguwire/Assets/peguwire.png' }
    & dotnet @vpk pack --packId Peguwire --packVersion $Version --packDir $publish --mainExe $mainExe `
        --packTitle Peguwire --packAuthors FiliArrochada --runtime $Runtime --outputDir $releases --icon $icon
    if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed' }
    Write-Output "Peguwire $Version ($Runtime) packed into $releases (update feed: $(if ($UpdateUrl) { $UpdateUrl } else { 'none' }))"
}
finally {
    Pop-Location
}
