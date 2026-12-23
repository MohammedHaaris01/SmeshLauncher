# Generates a crisp multi-size Minecraft-inspired emerald/grass-block style .ico file
param(
    [string]$OutputPath = "src\MinecraftServerLauncher\Assets\app.ico"
)

Add-Type -AssemblyName System.Drawing

$dir = Split-Path -Parent $OutputPath
if ($dir -and !(Test-Path $dir)) {
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
}

function New-LauncherIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [math]::Max(1, [int]($size * 0.06))
    $w = $size - ($pad * 2)
    $radius = [math]::Max(2, [int]($size * 0.2))

    # Rounded dark slate background
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($pad, $pad, $d, $d, 180, 90)
    $path.AddArc($pad + $w - $d, $pad, $d, $d, 270, 90)
    $path.AddArc($pad + $w - $d, $pad + $w - $d, $d, $d, 0, 90)
    $path.AddArc($pad, $pad + $w - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)),
        (New-Object System.Drawing.Point($size, $size)),
        [System.Drawing.Color]::FromArgb(255, 22, 30, 38),
        [System.Drawing.Color]::FromArgb(255, 13, 17, 22)
    )
    $g.FillPath($bgBrush, $path)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(190, 34, 197, 94), [math]::Max(1, $size * 0.035))
    $g.DrawPath($borderPen, $path)

    # Isometric Minecraft block in the center
    $cx = $size / 2.0
    $cy = $size / 2.0
    $r = $size * 0.30

    $top = @(
        (New-Object System.Drawing.PointF($cx, ($cy - $r))),
        (New-Object System.Drawing.PointF(($cx + $r * 0.866), ($cy - $r * 0.5))),
        (New-Object System.Drawing.PointF($cx, $cy)),
        (New-Object System.Drawing.PointF(($cx - $r * 0.866), ($cy - $r * 0.5)))
    )
    $left = @(
        (New-Object System.Drawing.PointF(($cx - $r * 0.866), ($cy - $r * 0.5))),
        (New-Object System.Drawing.PointF($cx, $cy)),
        (New-Object System.Drawing.PointF($cx, ($cy + $r))),
        (New-Object System.Drawing.PointF(($cx - $r * 0.866), ($cy + $r * 0.5)))
    )
    $right = @(
        (New-Object System.Drawing.PointF(($cx + $r * 0.866), ($cy - $r * 0.5))),
        (New-Object System.Drawing.PointF($cx, $cy)),
        (New-Object System.Drawing.PointF($cx, ($cy + $r))),
        (New-Object System.Drawing.PointF(($cx + $r * 0.866), ($cy + $r * 0.5)))
    )

    # Grass top (vibrant emerald)
    $topBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 52, 211, 102))
    # Earth / dark emerald shaded sides
    $leftBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 118, 86, 58))
    $rightBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 88, 63, 41))

    $g.FillPolygon($topBrush, $top)
    $g.FillPolygon($leftBrush, $left)
    $g.FillPolygon($rightBrush, $right)

    # Grass lip on left and right sides
    $lipH = $r * 0.28
    $leftLip = @(
        (New-Object System.Drawing.PointF(($cx - $r * 0.866), ($cy - $r * 0.5))),
        (New-Object System.Drawing.PointF($cx, $cy)),
        (New-Object System.Drawing.PointF($cx, ($cy + $lipH))),
        (New-Object System.Drawing.PointF(($cx - $r * 0.866), ($cy - $r * 0.5 + $lipH)))
    )
    $rightLip = @(
        (New-Object System.Drawing.PointF(($cx + $r * 0.866), ($cy - $r * 0.5))),
        (New-Object System.Drawing.PointF($cx, $cy)),
        (New-Object System.Drawing.PointF($cx, ($cy + $lipH))),
        (New-Object System.Drawing.PointF(($cx + $r * 0.866), ($cy - $r * 0.5 + $lipH)))
    )
    $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 34, 197, 94))), $leftLip)
    $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 22, 163, 74))), $rightLip)

    $edgePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 0, 0, 0), [math]::Max(1, $size * 0.015))
    $g.DrawPolygon($edgePen, $top)
    $g.DrawPolygon($edgePen, $left)
    $g.DrawPolygon($edgePen, $right)

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 64, 128, 256)
$pngDatas = @()

foreach ($s in $sizes) {
    $bmp = New-LauncherIconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngDatas += ,$ms.ToArray()
    $ms.Dispose()
    $bmp.Dispose()
}

# Write standard PNG-compressed multi-resolution ICO file
$fs = New-Object System.IO.FileStream($OutputPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $data = $pngDatas[$i]
    $dimByte = if ($s -ge 256) { [byte]0 } else { [byte]$s }
    $bw.Write($dimByte)          # width
    $bw.Write($dimByte)          # height
    $bw.Write([byte]0)           # color palette
    $bw.Write([byte]0)           # reserved
    $bw.Write([uint16]1)         # color planes
    $bw.Write([uint16]32)        # bits per pixel
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($data in $pngDatas) {
    $bw.Write($data)
}

$bw.Dispose()
$fs.Dispose()
Write-Host "Generated icon: $OutputPath"
