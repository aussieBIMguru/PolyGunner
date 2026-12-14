# Draws the PolyGunner icon: a flat-shaded fighter seen from behind, over a perspective checker floor under a starry
# sky, with the targeting reticle above it. Writes a multi-size .ico (16-256, the exe and installer icon), a 256 px
# PNG (for docs) and raw RGBA window icons (32-128 px) the game embeds.
#
#   powershell -ExecutionPolicy Bypass -File tools\icon\make-icon.ps1
param(
    [string]$OutDir = (Join-Path $PSScriptRoot '..\..\src\PolyGunner\Assets')
)

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $OutDir | Out-Null

function C([string]$hex, [int]$a = 255) {
    $v = [Convert]::ToInt32($hex.TrimStart('#'), 16)
    [System.Drawing.Color]::FromArgb($a, ($v -shr 16) -band 255, ($v -shr 8) -band 255, $v -band 255)
}

function P([double[]]$xy) {
    $pts = New-Object 'System.Drawing.PointF[]' ($xy.Count / 2)
    for ($i = 0; $i -lt $pts.Count; $i++) { $pts[$i] = New-Object System.Drawing.PointF ([float]$xy[2 * $i]), ([float]$xy[2 * $i + 1]) }
    , $pts
}

function Fill($g, [string]$hex, [double[]]$xy) {
    $brush = New-Object System.Drawing.SolidBrush (C $hex)
    $g.FillPolygon($brush, (P $xy))
    $brush.Dispose()
}

function Draw-Icon([int]$size) {
    $s = 256
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Rounded tile: night sky fading to deep blue at the horizon.
    $r = 44
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $tile.AddArc(8, 8, $r, $r, 180, 90); $tile.AddArc(248 - $r, 8, $r, $r, 270, 90)
    $tile.AddArc(248 - $r, 248 - $r, $r, $r, 0, 90); $tile.AddArc(8, 248 - $r, $r, $r, 90, 90); $tile.CloseFigure()
    $sky = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 8), (New-Object System.Drawing.Point 0, 160), (C '#070A1E'), (C '#24307A')
    $g.FillPath($sky, $tile)
    $g.SetClip($tile)

    # Stars.
    $rand = New-Object System.Random 7
    $star = New-Object System.Drawing.SolidBrush (C '#E8F0FF')
    for ($i = 0; $i -lt 26; $i++) {
        $x = 16 + $rand.Next(224); $y = 14 + $rand.Next(120); $d = 2 + $rand.Next(2)
        $g.FillRectangle($star, $x, $y, $d, $d)
    }

    # Checker floor in perspective, from the horizon down.
    $horizon = 150.0
    $rows = @(0.0) + (1..12 | ForEach-Object { [math]::Pow($_ / 12.0, 1.9) })
    for ($row = 0; $row -lt 12; $row++) {
        $y0 = $horizon + 106 * $rows[$row]; $y1 = $horizon + 106 * $rows[$row + 1]
        $w0 = 0.15 + 2.3 * $rows[$row]; $w1 = 0.15 + 2.3 * $rows[$row + 1]
        for ($col = -9; $col -lt 9; $col++) {
            $hex = if ((($row + $col) % 2 + 2) % 2 -eq 0) { '#2E8A3E' } else { '#1E6A2E' }
            Fill $g $hex @((128 + $col * 16 * $w0), $y0, (128 + ($col + 1) * 16 * $w0), $y0, (128 + ($col + 1) * 16 * $w1), $y1, (128 + $col * 16 * $w1), $y1)
        }
    }

    $haze = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 148), (New-Object System.Drawing.Point 0, 176), (C '#24307A' 200), (C '#24307A' 0)
    $g.FillRectangle($haze, 0, 148, 256, 28)
    $g.ResetClip()

    # Engine glow behind the ship.
    $glow = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glow.AddEllipse(98, 128, 60, 44)
    $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
    $glowBrush.CenterColor = C '#9FE8FF'
    $glowBrush.SurroundColors = @((C '#3080FF' 0))
    $g.FillPath($glowBrush, $glow)

    # The fighter, flat-shaded: swept wings dipping at the tips, an orange hull, twin yellow fins.
    Fill $g '#C8D0DC' @(126, 128, 22, 160, 14, 176, 120, 150)
    Fill $g '#7A8294' @(120, 150, 14, 176, 26, 178, 122, 158)
    Fill $g '#C8D0DC' @(130, 128, 234, 160, 242, 176, 136, 150)
    Fill $g '#7A8294' @(136, 150, 242, 176, 230, 178, 134, 158)
    Fill $g '#F0B020' @(116, 132, 92, 76, 104, 78, 124, 130)
    Fill $g '#F0B020' @(140, 132, 164, 76, 152, 78, 132, 130)
    Fill $g '#FF9A28' @(128, 92, 100, 152, 128, 160)
    Fill $g '#C85E12' @(128, 92, 156, 152, 128, 160)
    Fill $g '#7FE0FF' @(128, 150, 120, 160, 128, 166, 136, 160)

    # The reticle, as in the HUD.
    $pen = New-Object System.Drawing.Pen (C '#6CF07C'), 7
    $cx = 128; $cy = 52; $h = 26; $k = 12
    foreach ($sx in -1, 1) {
        foreach ($sy in -1, 1) {
            $g.DrawLines($pen, (P @(($cx + $sx * $h), ($cy + $sy * ($h - $k)), ($cx + $sx * $h), ($cy + $sy * $h), ($cx + $sx * ($h - $k)), ($cy + $sy * $h))))
        }
    }
    $g.FillRectangle((New-Object System.Drawing.SolidBrush (C '#6CF07C')), $cx - 5, $cy - 5, 10, 10)
    $g.Dispose()

    if ($size -eq $s) { return $bmp }
    $small = New-Object System.Drawing.Bitmap $size, $size
    $sg = [System.Drawing.Graphics]::FromImage($small)
    $sg.InterpolationMode = 'HighQualityBicubic'
    $sg.PixelOffsetMode = 'HighQuality'
    $sg.DrawImage($bmp, 0, 0, $size, $size)
    $sg.Dispose(); $bmp.Dispose()
    return $small
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($size in $sizes) {
    $img = Draw-Icon $size
    $ms = New-Object System.IO.MemoryStream
    $img.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($size -eq 256) { $img.Save((Join-Path $OutDir 'icon-256.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    if ($size -in 32, 48, 64, 128) {
        # Raw RGBA (no header) for the window icon: the game has no PNG decoder.
        $raw = New-Object byte[] ($size * $size * 4)
        for ($y = 0; $y -lt $size; $y++) {
            for ($x = 0; $x -lt $size; $x++) {
                $px = $img.GetPixel($x, $y); $o = ($y * $size + $x) * 4
                $raw[$o] = $px.R; $raw[$o + 1] = $px.G; $raw[$o + 2] = $px.B; $raw[$o + 3] = $px.A
            }
        }
        [System.IO.File]::WriteAllBytes((Join-Path $OutDir "window-icon-$size.rgba"), $raw)
    }
    $img.Dispose()
    , $ms.ToArray()
}

# .ico: a header, one directory entry per size, then the PNG images.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($png in $pngs) { $w.Write($png) }
[System.IO.File]::WriteAllBytes((Join-Path $OutDir 'PolyGunner.ico'), $out.ToArray())
Write-Host "wrote $(Join-Path $OutDir 'PolyGunner.ico') and icon-256.png"
