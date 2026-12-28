# Draws app.ico: the three chevrons of a sergeant, for the one who gives the orders. The plate is the one of the sister apps.
# ASCII only. Run again only when the drawing changes.
#   -To <file>          the icon                        -Preview <file.png>  also pictures of the largest and the smallest size
param([string]$To = (Join-Path $PSScriptRoot 'app.ico'), [string]$Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

# The icon in the middle of a picture of $w by $h, taking up a share of its height
function Get-Frame([int]$w, [int]$h = $w, [double]$share = 1) {
    $n = [math]::Round([math]::Min($w, $h) * $share)
    # small sizes get a bolder drawing, so that it stays clear
    $small = $n -le 24
    $plate = 'M 8,8 L 198,8 248,58 248,248 58,248 8,198 Z'
    $tops = if ($small) { 28, 88, 148 } else { 35, 89, 143 }
    $thick = if ($small) { 34 } else { 32 }
    $half = if ($small) { 92 } else { 84 }
    $rise = if ($small) { 42 } else { 46 }
    $v = New-Object Windows.Media.DrawingVisual
    $d = $v.RenderOpen()
    $d.PushTransform((New-Object Windows.Media.TranslateTransform ([math]::Floor(($w - $n) / 2)), ([math]::Floor(($h - $n) / 2))))
    $d.PushTransform((New-Object Windows.Media.ScaleTransform ($n / 256), ($n / 256)))
    $ink = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString('#02101C'))
    $hot = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString('#38A8FF'))
    $d.DrawGeometry($hot, $null, [Windows.Media.Geometry]::Parse($plate))
    foreach ($t in $tops) { $l = 128 - $half; $r = 128 + $half; $d.DrawGeometry($ink, $null, [Windows.Media.Geometry]::Parse("M 128,$t L $r,$($t + $rise) $r,$($t + $rise + $thick) 128,$($t + $thick) $l,$($t + $rise + $thick) $l,$($t + $rise) Z")) }
    $d.Close()
    $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $w, $h, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $b.Render($v)
    , $b
}

function Get-Png($b) {
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $m = New-Object IO.MemoryStream
    $e.Save($m)
    , $m.ToArray()
}

# 32-bit picture, upside down, followed by an empty mask: what every part of Windows can read
function Get-Bmp($b) {
    $n = $b.PixelWidth
    $c = New-Object Windows.Media.Imaging.FormatConvertedBitmap $b, ([Windows.Media.PixelFormats]::Bgra32), $null, 0
    $px = New-Object byte[] ($n * $n * 4)
    $c.CopyPixels($px, $n * 4, 0)
    $m = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $m
    $w.Write([int]40); $w.Write([int]$n); $w.Write([int]($n * 2)); $w.Write([int16]1); $w.Write([int16]32)
    1..6 | ForEach-Object { $w.Write([int]0) }
    for ($y = $n - 1; $y -ge 0; $y--) { $w.Write($px, $y * $n * 4, $n * 4) }
    $w.Write((New-Object byte[] ([int]([math]::Ceiling($n / 32) * 4) * $n)))
    , $m.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$parts = @{}
foreach ($n in $sizes) { $f = Get-Frame $n; $parts[$n] = if ($n -eq 256) { Get-Png $f } else { Get-Bmp $f } }
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
$at = 6 + 16 * $sizes.Count
foreach ($n in $sizes) {
    $w.Write([byte]($n % 256)); $w.Write([byte]($n % 256)); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]$parts[$n].Length); $w.Write([int]$at)
    $at += $parts[$n].Length
}
foreach ($n in $sizes) { $w.Write([byte[]]$parts[$n]) }
[IO.File]::WriteAllBytes($To, $out.ToArray())
if ($Preview) { [IO.File]::WriteAllBytes($Preview, (Get-Png (Get-Frame 256))); [IO.File]::WriteAllBytes("$Preview.16.png", (Get-Png (Get-Frame 16))) }
"drew $To"
