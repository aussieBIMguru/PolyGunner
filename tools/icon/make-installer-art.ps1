# Draws the installer's wizard artwork from the icon (run tools\icon\make-icon.ps1 first):
#   WizardImage.bmp (164x314) and @2x (328x628): the tall picture on the welcome and finish pages
#   WizardSmallImage.bmp (55x58) and @2x (110x116): the corner picture on the other pages
#
#   powershell -ExecutionPolicy Bypass -File tools\icon\make-installer-art.ps1
param(
    [string]$Icon = (Join-Path $PSScriptRoot '..\..\src\PolyGunner\Assets\icon-256.png'),
    [string]$OutDir = (Join-Path $PSScriptRoot '..\..\installer')
)

Add-Type -AssemblyName System.Drawing
$art = [System.Drawing.Image]::FromFile((Resolve-Path $Icon))

function C([string]$hex) {
    $v = [Convert]::ToInt32($hex.TrimStart('#'), 16)
    [System.Drawing.Color]::FromArgb(255, ($v -shr 16) -band 255, ($v -shr 8) -band 255, $v -band 255)
}

function Save-Bmp($bmp, [string]$name) {
    $bmp.Save((Join-Path $OutDir $name), [System.Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}

function Tall([int]$k) {
    $w = 164 * $k; $h = 314 * $k
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $sky = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point 0, $h), (C '#070A1E'), (C '#24307A')
    $g.FillRectangle($sky, 0, 0, $w, $h)
    $rand = New-Object System.Random 3
    $star = New-Object System.Drawing.SolidBrush (C '#E8F0FF')
    for ($i = 0; $i -lt 40; $i++) { $g.FillRectangle($star, $rand.Next($w), $rand.Next([int]($h * 0.7)), $k + $rand.Next(2) * $k, $k + $rand.Next(2) * $k) }
    $size = 132 * $k
    $g.DrawImage($art, [int](($w - $size) / 2), [int](70 * $k), $size, $size)
    $font = New-Object System.Drawing.Font 'Segoe UI', (15 * $k), ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $small = New-Object System.Drawing.Font 'Segoe UI', (9 * $k), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
    $centre = New-Object System.Drawing.StringFormat; $centre.Alignment = 'Center'
    $g.DrawString('POLYGUNNER', $font, (New-Object System.Drawing.SolidBrush (C '#FFD84A')), (New-Object System.Drawing.RectangleF 0, (220 * $k), $w, (24 * $k)), $centre)
    $g.DrawString("Rail shooter`nand campaign editor", $small, (New-Object System.Drawing.SolidBrush (C '#C8D4FF')), (New-Object System.Drawing.RectangleF 0, (246 * $k), $w, (40 * $k)), $centre)
    $g.Dispose()
    $bmp
}

function Small([int]$k) {
    $w = 55 * $k; $h = 58 * $k
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([System.Drawing.Color]::White)
    $size = 52 * $k
    $g.DrawImage($art, [int](($w - $size) / 2), [int](($h - $size) / 2), $size, $size)
    $g.Dispose()
    $bmp
}

Save-Bmp (Tall 1) 'WizardImage.bmp'
Save-Bmp (Tall 2) 'WizardImage@2x.bmp'
Save-Bmp (Small 1) 'WizardSmallImage.bmp'
Save-Bmp (Small 2) 'WizardSmallImage@2x.bmp'
$art.Dispose()
Write-Host "wrote the wizard artwork to $OutDir"
