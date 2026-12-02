# Draws Phil's Observatory's toolbar icon in the look Phil's mods share ("C with tags", picked
# 2026-11-22): the small white rocket P top left, and the mod's own symbol big in PIP orange (here a
# telescope on a tripod). Same 64-unit box and P as the other mods' icons.
# Writes GameData/PhilsObservatory/Textures/ToolbarIcon.png (76 px) and art/ToolbarIcon-38.png + art/icon-check.png.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
function C([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
function PF([float]$x, [float]$y) { New-Object System.Drawing.PointF($x, $y) }
function RoundPen([string]$hex, [float]$w) {
    $p = New-Object System.Drawing.Pen((C $hex), $w)
    $p.StartCap = 'Round'; $p.EndCap = 'Round'; $p.LineJoin = 'Round'; $p
}
$amber = '#ffa62b'; $ink = '#e8ecf5'; $nozzle = '#9ba7c0'

function Draw-Telescope($g) {
    $state = $g.Save()
    $g.TranslateTransform(17, 17); $g.ScaleTransform(2.5, 2.5); $g.TranslateTransform(9, 9)
    $fill = New-Object System.Drawing.SolidBrush((C $amber))
    # Tripod legs from the mount.
    $legs = RoundPen $amber 1.6
    $g.DrawLine($legs, 0.5, 1.5, -4.5, 8.5)
    $g.DrawLine($legs, 0.5, 1.5, 5.5, 8.5)
    $g.DrawLine($legs, 0.5, 1.5, 0.5, 8.5)
    # The tube, tilted up to the right: a body, a wider sun shade at the top end, an eyepiece below.
    $g.TranslateTransform(0.5, -0.5); $g.RotateTransform(-32)
    $g.FillRectangle($fill, -7.5, -2.1, 12.5, 4.2)
    $g.FillRectangle($fill, 5.2, -2.9, 3.3, 5.8)
    $g.FillRectangle($fill, -9.3, -1.2, 1.6, 2.4)
    $g.Restore($state)
}

function Draw-P($g) {
    $state = $g.Save()
    $g.ScaleTransform(0.453125, 0.453125)
    $white = New-Object System.Drawing.SolidBrush((C $ink))
    $flame = New-Object System.Drawing.Drawing2D.GraphicsPath
    $flame.AddBezier((PF 19 56), (PF 21.6667 62.6667), (PF 24.3333 62.6667), (PF 27 56)); $flame.CloseFigure()
    $fb = New-Object System.Drawing.Drawing2D.LinearGradientBrush((PF 0 56), (PF 0 61), (C '#fff1c2'), (C '#ff5a1f'))
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend(3)
    $blend.Colors = [System.Drawing.Color[]]@((C '#fff1c2'), (C '#ffb347'), (C '#ff5a1f'))
    $blend.Positions = [single[]]@(0, 0.45, 1)
    $fb.InterpolationColors = $blend; $fb.WrapMode = 'TileFlipXY'
    $g.FillPath($fb, $flame)
    $g.FillPolygon($white, [System.Drawing.PointF[]]@((PF 17.5 44), (PF 9 52), (PF 9 57), (PF 17.5 53)))
    $g.FillPolygon($white, [System.Drawing.PointF[]]@((PF 28.5 44), (PF 37 52), (PF 37 57), (PF 28.5 53)))
    $body = New-Object System.Drawing.Drawing2D.GraphicsPath('Alternate')
    $body.AddLine(17, 53, 17, 18)
    $body.AddBezier((PF 17 18), (PF 17 12), (PF 19 7), (PF 23 3))
    $body.AddBezier((PF 23 3), (PF 27 7), (PF 29 12), (PF 29 18))
    $body.AddLine(29, 18, 29, 53); $body.CloseFigure()
    $body.AddEllipse(19.8, 21.8, 6.4, 6.4)
    $g.FillPath($white, $body)
    $g.FillPolygon((New-Object System.Drawing.SolidBrush((C $nozzle))), [System.Drawing.PointF[]]@((PF 19 53), (PF 27 53), (PF 28 56), (PF 18 56)))
    $bowl = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bowl.AddLine(28, 15, 41, 15)
    $bowl.AddArc(31, 15, 20, 20, 270, 180)
    $bowl.AddLine(41, 35, 37, 35)
    $g.DrawPath((RoundPen $ink 4.5), $bowl)
    $g.FillPolygon($white, [System.Drawing.PointF[]]@((PF 30.5 35), (PF 38.5 29.5), (PF 38.5 40.5)))
    $g.Restore($state)
}

$files = @{}
foreach ($n in 76, 38) {
    $bmp = New-Object System.Drawing.Bitmap($n, $n, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
    $g.ScaleTransform($n / 64, $n / 64)
    Draw-Telescope $g
    Draw-P $g
    $g.Dispose()
    $file = if ($n -eq 76) { "$repo\GameData\PhilsObservatory\Textures\ToolbarIcon.png" } else { "$repo\art\ToolbarIcon-38.png" }
    New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $files[$n] = $file; $file
}
# A check picture: the icon on a KSP-like button, at game size and 3x.
$sheet = New-Object System.Drawing.Bitmap(200, 140, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($sheet)
$g.Clear((C '#111725')); $g.InterpolationMode = 'NearestNeighbor'
$small = [System.Drawing.Image]::FromFile($files[38]); $big = [System.Drawing.Image]::FromFile($files[76])
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C '#404040'))), 10, 10, 46, 44); $g.DrawImage($small, 14, 13, 38, 38)
$g.FillRectangle((New-Object System.Drawing.SolidBrush((C '#404040'))), 70, 10, 120, 120); $g.DrawImage($big, 72, 12, 116, 116)
$small.Dispose(); $big.Dispose(); $g.Dispose()
$sheet.Save("$repo\art\icon-check.png", [System.Drawing.Imaging.ImageFormat]::Png); $sheet.Dispose()
"$repo\art\icon-check.png"
