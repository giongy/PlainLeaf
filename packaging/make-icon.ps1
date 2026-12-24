# Disegna src\app.ico: una foglia bianca su fondo verde. Con -Preview salva anche un'immagine con tutte le misure.
param([string]$Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Draw([int]$side) {
    $k = 4   # disegnata quattro volte piu' grande e poi ridotta: bordi puliti
    $big = New-Object Drawing.Bitmap ($side * $k), ($side * $k)
    $g = [Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($side * $k / 256, $side * $k / 256)
    # Il fondo: un quadrato con gli angoli tondi.
    $m = if ($side -le 24) { 4 } else { 12 }
    $r = 104; $w = 256 - 2 * $m
    $back = New-Object Drawing.Drawing2D.GraphicsPath
    $back.AddArc($m, $m, $r, $r, 180, 90); $back.AddArc($m + $w - $r, $m, $r, $r, 270, 90)
    $back.AddArc($m + $w - $r, $m + $w - $r, $r, $r, 0, 90); $back.AddArc($m, $m + $w - $r, $r, $r, 90, 90); $back.CloseFigure()
    $green = New-Object Drawing.Drawing2D.LinearGradientBrush ([Drawing.Point]::new(0, 0)), ([Drawing.Point]::new(256, 256)), ([Drawing.Color]::FromArgb(58, 145, 104)), ([Drawing.Color]::FromArgb(27, 98, 70))
    $g.FillPath($green, $back)
    # La foglia, con il gambo in basso a sinistra.
    $leaf = New-Object Drawing.Drawing2D.GraphicsPath
    $leaf.AddBezier(80, 180, 34, 104, 96, 46, 204, 52)
    $leaf.AddBezier(204, 52, 212, 160, 156, 226, 80, 180)
    $leaf.CloseFigure()
    $g.FillPath([Drawing.Brushes]::White, $leaf)
    $thick = if ($side -le 24) { 20 } else { 13 }
    $stem = New-Object Drawing.Pen ([Drawing.Color]::White), $thick
    $stem.StartCap = 'Round'; $stem.EndCap = 'Round'
    $g.DrawLine($stem, 54, 206, 84, 176)
    # Le venature: nelle misure piccole resta solo quella centrale.
    $vein = New-Object Drawing.Pen $green, $thick
    $vein.StartCap = 'Round'; $vein.EndCap = 'Round'
    $g.DrawLine($vein, 90, 170, 162, 98)
    if ($side -ge 32) {
        $g.DrawLine($vein, 114, 146, 114, 106)
        $g.DrawLine($vein, 114, 146, 154, 146)
    }
    $g.Dispose()
    $small = New-Object Drawing.Bitmap $side, $side
    $g = [Drawing.Graphics]::FromImage($small)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($big, (New-Object Drawing.Rectangle 0, 0, $side, $side))
    $g.Dispose(); $big.Dispose()
    return $small
}

$sides = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($s in $sides) { $b = Draw $s; $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); , $m.ToArray() }
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sides.Count)
$at = 6 + 16 * $sides.Count
for ($i = 0; $i -lt $sides.Count; $i++) {
    $w.Write([byte]($sides[$i] % 256)); $w.Write([byte]($sides[$i] % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$at); $at += $images[$i].Length
}
foreach ($i in $images) { $w.Write([byte[]]$i) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\app.ico'), $out.ToArray())

# Il riquadro della scheda dello Store.
New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot "..\store\images") | Out-Null
(Draw 300).Save((Join-Path $PSScriptRoot "..\store\images\tile-300.png"), [Drawing.Imaging.ImageFormat]::Png)

if ($Preview) {
    $p = New-Object Drawing.Bitmap 760, 300
    $g = [Drawing.Graphics]::FromImage($p); $g.Clear([Drawing.Color]::White)
    $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(32, 32, 32))), 0, 150, 760, 150)
    $x = 10
    foreach ($s in $sides) { $b = Draw $s; $h = [Math]::Min($s, 130); $g.DrawImage($b, $x, 10, $h, $h); $g.DrawImage($b, $x, 160, $h, $h); $x += $h + 20 }
    $p.Save($Preview, [Drawing.Imaging.ImageFormat]::Png)
}
