# Vaziyet uygulama simgesini (saat göstergesi) çizer ve çok boyutlu .ico olarak kaydeder.
# Kullanım: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\src\Vaziyet.Desktop\Assets\vaziyet.ico"))

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"

function New-GaugeBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = "AntiAlias"
    $g.Clear([System.Drawing.Color]::Transparent)
    $c = $s / 2.0; $r = $s / 2.0 - [Math]::Max(0.5, $s * 0.02)

    # kasa
    $rect = New-Object System.Drawing.RectangleF ($c - $r), ($c - $r), (2 * $r), (2 * $r)
    $bezel = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x5A, 0x62, 0x74)), ([System.Drawing.Color]::FromArgb(255, 0x14, 0x16, 0x1B)), 60
    $g.FillEllipse($bezel, $rect)
    # kadran
    $fr = $r * 0.86
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0x12, 0x16, 0x20))), ($c - $fr), ($c - $fr), (2 * $fr), (2 * $fr))

    # yay: iz + değer (%70)
    $ar = $r * 0.66
    $arcRect = New-Object System.Drawing.RectangleF ($c - $ar), ($c - $ar), (2 * $ar), (2 * $ar)
    $w = [Math]::Max(1.5, $s * 0.085)
    $track = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 0x34, 0x3B, 0x4C)), $w
    $track.StartCap = "Round"; $track.EndCap = "Round"
    $g.DrawArc($track, $arcRect, 135, 270)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x69, 0xF0, 0xAE)), ([System.Drawing.Color]::FromArgb(255, 0x4F, 0xC3, 0xF7)), 0
    $val = New-Object System.Drawing.Pen $grad, $w
    $val.StartCap = "Round"; $val.EndCap = "Round"
    $g.DrawArc($val, $arcRect, 135, 189)

    # çizgiler (yalnızca büyük boyutlarda)
    if ($s -ge 48) {
        $tick = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(200, 0x8A, 0x93, 0xA6)), ([Math]::Max(1, $s * 0.012))
        for ($i = 0; $i -le 10; $i++) {
            $a = (135 + 27 * $i) * [Math]::PI / 180
            $g.DrawLine($tick, [float]($c + $r * 0.78 * [Math]::Cos($a)), [float]($c + $r * 0.78 * [Math]::Sin($a)),
                               [float]($c + $r * 0.84 * [Math]::Cos($a)), [float]($c + $r * 0.84 * [Math]::Sin($a)))
        }
    }

    # ibre (%70 yönünde)
    $a = (135 + 189) * [Math]::PI / 180
    $dx = [Math]::Cos($a); $dy = [Math]::Sin($a); $nx = -$dy; $ny = $dx
    $hw = [Math]::Max(1.2, $s * 0.045)
    $tipL = $r * 0.72; $tail = $r * 0.16
    $pts = @(
        (New-Object System.Drawing.PointF ([float]($c - $dx * $tail + $nx * $hw * 0.6)), ([float]($c - $dy * $tail + $ny * $hw * 0.6))),
        (New-Object System.Drawing.PointF ([float]($c + $nx * $hw)), ([float]($c + $ny * $hw))),
        (New-Object System.Drawing.PointF ([float]($c + $dx * $tipL)), ([float]($c + $dy * $tipL))),
        (New-Object System.Drawing.PointF ([float]($c - $nx * $hw)), ([float]($c - $ny * $hw))),
        (New-Object System.Drawing.PointF ([float]($c - $dx * $tail - $nx * $hw * 0.6)), ([float]($c - $dy * $tail - $ny * $hw * 0.6)))
    )
    $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0xEC, 0xEF, 0xF4))), $pts)

    # göbek
    $hr = [Math]::Max(1.5, $r * 0.12)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0x4F, 0xC3, 0xF7))), ($c - $hr), ($c - $hr), (2 * $hr), (2 * $hr))
    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $b = New-GaugeBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
    , $ms.ToArray()
}

# ICO: başlık + dizin + PNG verileri
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$fs = [System.IO.File]::Create($Out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Close()
Write-Host "Icon created: $Out"
