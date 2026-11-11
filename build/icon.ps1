<#
.SYNOPSIS
  Makes every head's app icon from build/icon/peguwire.svg.

.DESCRIPTION
  Renders the SVG with headless Edge (or Chrome) at 1024 px (512 at scale 2) in three variants, then scales them down
  with System.Drawing (so Windows only, like the Windows package):
    rounded     the desktop's .ico (exe, installer) and window icon, the Linux package, the browser's favicon,
                Android's launcher icon before 8.0
    square      iOS (the system rounds it; no transparency allowed)
    foreground  Android 8.0+'s adaptive icon: the mark alone, inside the safe zone, over a solid colour
  Run it after changing the SVG and commit what it writes.

.EXAMPLE
  pwsh build/icon.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = Split-Path -Parent $PSScriptRoot
$source = Join-Path $PSScriptRoot 'icon/peguwire.svg'
# The adaptive icon's background (values/ic_launcher_background.xml): the ground's middle colour.
$androidBackground = '#594AE2'

$browser = @(
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $browser) { throw 'Edge or Chrome is needed to render the SVG.' }

$work = Join-Path ([IO.Path]::GetTempPath()) "peguwire-icon-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $work | Out-Null

function Render([string]$name, [scriptblock]$edit) {
    $svg = & $edit (Get-Content $source -Raw)
    $svgPath = Join-Path $work "$name.svg"
    $pngPath = Join-Path $work "$name.png"
    [IO.File]::WriteAllText($svgPath, $svg)
    # Its own profile: never hands the job to an Edge someone has open. 512 px at scale 2: a headless
    # window larger than the screen is clipped (a 768 px high screen cut the 1024 px render).
    $browserArgs = @('--headless=new', '--disable-gpu', '--hide-scrollbars', '--default-background-color=00000000',
        '--window-size=512,512', '--force-device-scale-factor=2', "--user-data-dir=$(Join-Path $work 'profile')", "--screenshot=$pngPath", ([Uri]$svgPath).AbsoluteUri)
    & $browser @browserArgs 2>&1 | Out-Null
    if (-not (Test-Path $pngPath)) { throw "Rendering $name failed." }
    return [Drawing.Image]::FromFile($pngPath)
}

function Scaled([Drawing.Image]$image, [int]$size) {
    $bitmap = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.DrawImage($image, 0, 0, $size, $size)
    $g.Dispose()
    return $bitmap
}

function Save-Png([Drawing.Image]$image, [int]$size, [string]$path) {
    New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
    $bitmap = Scaled $image $size
    $bitmap.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    Write-Output "  $($path.Substring($repo.Length + 1)) ($size px)"
}

function PngBytes([Drawing.Image]$image, [int]$size) {
    $bitmap = Scaled $image $size
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    return , $stream.ToArray()
}

# An .ico of PNG entries (Windows Vista and later read them at every size).
function Save-Ico([Drawing.Image]$image, [int[]]$sizes, [string]$path) {
    $entries = @($sizes | ForEach-Object { , (PngBytes $image $_) })
    $out = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $out
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $w.Write([byte]$side); $w.Write([byte]$side); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$entries[$i].Length); $w.Write([uint32]$offset)
        $offset += $entries[$i].Length
    }
    foreach ($e in $entries) { $w.Write($e) }
    $w.Flush()
    [IO.File]::WriteAllBytes($path, $out.ToArray())
    Write-Output "  $($path.Substring($repo.Length + 1)) ($($sizes -join ', ') px)"
}

try {
    $rounded = Render 'rounded' { param($s) $s }
    $square = Render 'square' { param($s) $s -replace 'rx="112"', 'rx="0"' }
    # 512 units become Android's 108 dp; the launcher shows the middle 72 dp and keeps 66 dp safe, so the
    # mark shrinks to fit: no ground, and the colour comes from the background resource.
    $foreground = Render 'foreground' { param($s)
        ($s -replace '<rect id="ground-shape"[^>]*/>', '') -replace '<g id="mark"', '<g id="mark" transform="translate(256 256) scale(0.76) translate(-256 -256)"' }

    Write-Output 'Desktop'
    Save-Ico $rounded @(16, 20, 24, 32, 40, 48, 64, 256) (Join-Path $repo 'src/Fili.Peguwire.Desktop/peguwire.ico')
    # The window icon (every OS; X11 shows it in the task switcher) and the Linux package's icon.
    Save-Png $rounded 256 (Join-Path $repo 'src/Fili.Peguwire/Assets/peguwire.png')

    Write-Output 'Browser'
    Save-Png $rounded 64 (Join-Path $repo 'src/Fili.Peguwire.Browser/wwwroot/favicon.png')
    Save-Png $rounded 192 (Join-Path $repo 'src/Fili.Peguwire.Browser/wwwroot/icon-192.png')

    Write-Output 'Android'
    $res = Join-Path $repo 'src/Fili.Peguwire.Android/Resources'
    foreach ($d in @(@('mdpi', 1.0), @('hdpi', 1.5), @('xhdpi', 2.0), @('xxhdpi', 3.0), @('xxxhdpi', 4.0))) {
        Save-Png $rounded ([int](48 * $d[1])) (Join-Path $res "mipmap-$($d[0])/ic_launcher.png")
        Save-Png $foreground ([int](108 * $d[1])) (Join-Path $res "mipmap-$($d[0])/ic_launcher_foreground.png")
    }
    New-Item -ItemType Directory -Force (Join-Path $res 'mipmap-anydpi-v26'), (Join-Path $res 'values') | Out-Null
    $adaptive = @'
<?xml version="1.0" encoding="utf-8"?>
<!-- Generated by build/icon.ps1. Android 8.0+: the launcher masks this to its own shape. -->
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
  <background android:drawable="@color/ic_launcher_background" />
  <foreground android:drawable="@mipmap/ic_launcher_foreground" />
</adaptive-icon>
'@
    [IO.File]::WriteAllText((Join-Path $res 'mipmap-anydpi-v26/ic_launcher.xml'), $adaptive.Replace("`r`n", "`n") + "`n")
    $colour = @"
<?xml version="1.0" encoding="utf-8"?>
<!-- Generated by build/icon.ps1: the adaptive icon's ground. -->
<resources>
  <color name="ic_launcher_background">$androidBackground</color>
</resources>
"@
    [IO.File]::WriteAllText((Join-Path $res 'values/ic_launcher_background.xml'), $colour.Replace("`r`n", "`n") + "`n")
    Write-Output '  mipmap-anydpi-v26/ic_launcher.xml, values/ic_launcher_background.xml'

    Write-Output 'iOS'
    $set = Join-Path $repo 'src/Fili.Peguwire.iOS/Assets.xcassets/AppIcon.appiconset'
    Save-Png $square 1024 (Join-Path $set 'icon-1024.png')
    $contents = @'
{
  "images" : [
    { "filename" : "icon-1024.png", "idiom" : "universal", "platform" : "ios", "size" : "1024x1024" }
  ],
  "info" : { "author" : "build/icon.ps1", "version" : 1 }
}
'@
    [IO.File]::WriteAllText((Join-Path $set 'Contents.json'), $contents.Replace("`r`n", "`n") + "`n")
    Write-Output '  AppIcon.appiconset/Contents.json'
}
finally {
    foreach ($i in $rounded, $square, $foreground) { if ($i) { $i.Dispose() } }
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
