# Generates the original Shop art (item icons, decor) as PNG files in
# Assets/KnowledgeIsland/Resources/ShopArt. Cartoon style matching the Jungle GUI: thick dark
# outline, gradient body, white gloss highlight. Run again after editing to regenerate:
#   powershell -ExecutionPolicy Bypass -File Tools/GenerateShopArt.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\Assets\KnowledgeIsland\Resources\ShopArt'
New-Item -ItemType Directory -Force $out | Out-Null

function C([int]$r, [int]$g, [int]$b, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }
$Ink = C 58 34 18

function New-Canvas([int]$w = 256, [int]$h = 256) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    return @($bmp, $g)
}
function Save($pair, $name) { $pair[1].Dispose(); $pair[0].Save((Join-Path $out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $pair[0].Dispose(); Write-Host "  $name.png" }

function Grad($rect, $top, $bottom, [float]$angle = 90) { New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $top, $bottom, $angle }
function Pen($color, [float]$w) { $p = New-Object System.Drawing.Pen $color, $w; $p.LineJoin = 'Round'; $p.StartCap = 'Round'; $p.EndCap = 'Round'; return $p }
function RectF([float]$x, [float]$y, [float]$w, [float]$h) { New-Object System.Drawing.RectangleF $x, $y, $w, $h }
function Pt([float]$x, [float]$y) { New-Object System.Drawing.PointF $x, $y }

# Fills a path with a vertical gradient and a thick cartoon outline.
function Body($g, $path, $top, $bottom, [float]$outline = 9) {
    $b = $path.GetBounds()
    $r = RectF $b.X ($b.Y - 1) $b.Width ($b.Height + 2)
    $brush = Grad $r $top $bottom
    $g.FillPath($brush, $path); $brush.Dispose()
    $p = Pen $Ink $outline; $g.DrawPath($p, $path); $p.Dispose()
}
function Gloss($g, [float]$x, [float]$y, [float]$w, [float]$h, [int]$alpha = 150) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddEllipse((RectF $x $y $w $h))
    $brush = Grad (RectF $x $y $w $h) (C 255 255 255 $alpha) (C 255 255 255 0)
    $g.FillPath($brush, $path); $brush.Dispose(); $path.Dispose()
}
function Ellipse($x, $y, $w, $h) { $p = New-Object System.Drawing.Drawing2D.GraphicsPath; $p.AddEllipse((RectF $x $y $w $h)); return $p }
function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}
function Poly($points) { $p = New-Object System.Drawing.Drawing2D.GraphicsPath; $p.AddPolygon([System.Drawing.PointF[]]$points); return $p }
function StarPath([float]$cx, [float]$cy, [float]$outer, [float]$inner, [int]$n = 5, [float]$rot = -90) {
    $pts = @()
    for ($i = 0; $i -lt $n * 2; $i++) {
        $r = if ($i % 2 -eq 0) { $outer } else { $inner }
        $a = ($rot + $i * 180 / $n) * [Math]::PI / 180
        $pts += Pt ($cx + [Math]::Cos($a) * $r) ($cy + [Math]::Sin($a) * $r)
    }
    return Poly $pts
}
function Sparkle($g, [float]$cx, [float]$cy, [float]$s, $color) {
    $path = StarPath $cx $cy $s ($s * .28) 4 -90
    $brush = New-Object System.Drawing.SolidBrush $color
    $g.FillPath($brush, $path); $brush.Dispose(); $path.Dispose()
}
function SoftGlow($g, [float]$cx, [float]$cy, [float]$r, $color) {
    $path = Ellipse ($cx - $r) ($cy - $r) ($r * 2) ($r * 2)
    $brush = New-Object System.Drawing.Drawing2D.PathGradientBrush $path
    $brush.CenterColor = $color
    $brush.SurroundColors = [System.Drawing.Color[]]@((C $color.R $color.G $color.B 0))
    $g.FillPath($brush, $path); $brush.Dispose(); $path.Dispose()
}

Write-Host "Shop art -> $out"

# ------------------------------------------------------------------ coin (Gold)
$c = New-Canvas; $g = $c[1]
$p = Ellipse 22 22 212 212; Body $g $p (C 255 226 92) (C 226 140 22) 10; $p.Dispose()
$p = Ellipse 50 50 156 156; Body $g $p (C 238 168 32) (C 255 214 80) 6; $p.Dispose()
$p = StarPath 128 132 58 25; Body $g $p (C 255 244 170) (C 250 196 50) 6; $p.Dispose()
Gloss $g 52 34 110 60 170
Sparkle $g 196 58 18 (C 255 255 255 230)
Save $c 'coin'

# ------------------------------------------------------------------ clock (Đồng hồ thời gian)
$c = New-Canvas; $g = $c[1]
SoftGlow $g 128 140 124 (C 120 220 255 110)
foreach ($x in 52, 204) { $p = Ellipse ($x - 30) 26 60 46; Body $g $p (C 255 220 90) (C 214 140 30) 8; $p.Dispose() }
$pen = Pen $Ink 12; $g.DrawLine($pen, 70, 214, 56, 238); $g.DrawLine($pen, 186, 214, 200, 238); $pen.Dispose()
$p = Ellipse 34 44 188 188; Body $g $p (C 92 196 236) (C 26 104 170) 10; $p.Dispose()
$p = Ellipse 58 68 140 140; Body $g $p (C 255 255 250) (C 222 236 240) 6; $p.Dispose()
$pen = Pen (C 90 120 140) 6
for ($i = 0; $i -lt 12; $i++) { $a = $i * 30 * [Math]::PI / 180; $g.DrawLine($pen, 128 + [Math]::Cos($a) * 56, 138 + [Math]::Sin($a) * 56, 128 + [Math]::Cos($a) * 62, 138 + [Math]::Sin($a) * 62) }
$pen.Dispose()
$pen = Pen $Ink 10; $g.DrawLine($pen, 128, 138, 128, 92); $pen.Dispose()
$pen = Pen (C 220 60 50) 8; $g.DrawLine($pen, 128, 138, 162, 156); $pen.Dispose()
$p = Ellipse 118 128 20 20; Body $g $p (C 255 210 70) (C 210 140 30) 4; $p.Dispose()
Gloss $g 60 54 90 50 160
Sparkle $g 214 112 16 (C 255 255 255 240); Sparkle $g 34 198 11 (C 200 245 255 240)
Save $c 'clock'

# ------------------------------------------------------------------ shield (Khiên bảo vệ)
$c = New-Canvas; $g = $c[1]
SoftGlow $g 128 128 126 (C 140 210 255 90)
$shield = Poly @((Pt 128 18), (Pt 222 50), (Pt 214 140), (Pt 128 238), (Pt 42 140), (Pt 34 50))
Body $g $shield (C 255 222 110) (C 206 132 30) 10
$inner = Poly @((Pt 128 42), (Pt 198 66), (Pt 192 136), (Pt 128 210), (Pt 64 136), (Pt 58 66))
Body $g $inner (C 96 176 246) (C 30 82 176) 6
$pen = Pen (C 255 255 255 90) 10; $g.DrawLine($pen, 128, 48, 128, 204); $pen.Dispose()
$p = StarPath 128 124 40 17; Body $g $p (C 255 246 180) (C 250 196 60) 5; $p.Dispose()
Gloss $g 64 46 70 70 140
Sparkle $g 210 34 16 (C 255 255 255 240)
Save $c 'shield'

# ------------------------------------------------------------------ book (Sách thông thái)
$c = New-Canvas; $g = $c[1]
SoftGlow $g 150 70 90 (C 255 236 140 120)
$p = RoundRect 56 40 156 186 16; Body $g $p (C 250 244 222) (C 220 204 170) 8; $p.Dispose()   # pages
$p = RoundRect 34 30 160 192 18; Body $g $p (C 168 92 214) (C 96 40 150) 10; $p.Dispose()      # cover
$pen = Pen (C 255 214 90) 8
$g.DrawLine($pen, 56, 34, 56, 218); $pen.Dispose()
foreach ($pt in @(@(40, 36), @(166, 36), @(40, 194), @(166, 194))) { $p = Poly @((Pt $pt[0] $pt[1]), (Pt ($pt[0] + 24) $pt[1]), (Pt $pt[0] ($pt[1] + 24))); $brush = New-Object System.Drawing.SolidBrush (C 255 206 80); $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose() }
$p = Ellipse 92 92 72 72; Body $g $p (C 255 230 120) (C 230 150 30) 7; $p.Dispose()
$p = Poly @((Pt 128 100), (Pt 154 128), (Pt 128 156), (Pt 102 128)); Body $g $p (C 140 240 255) (C 40 140 220) 5; $p.Dispose()
Gloss $g 50 42 70 90 110
Sparkle $g 214 52 20 (C 255 250 200 255); Sparkle $g 230 108 12 (C 255 255 255 240); Sparkle $g 192 22 10 (C 255 255 255 220)
Save $c 'book'

# ------------------------------------------------------------------ charm (Bùa may mắn): golden clover medallion
$c = New-Canvas; $g = $c[1]
SoftGlow $g 128 140 120 (C 160 255 140 100)
$pen = Pen (C 196 60 60) 9; $g.DrawBezier($pen, 70, 20, 90, 60, 166, 60, 186, 20); $pen.Dispose()
$p = Ellipse 34 52 188 188; Body $g $p (C 255 226 96) (C 214 136 26) 10; $p.Dispose()
$p = Ellipse 54 72 148 148; Body $g $p (C 255 248 214) (C 240 214 150) 6; $p.Dispose()
foreach ($a in 0, 90, 180, 270) {
    $r = $a * [Math]::PI / 180
    $cx = 128 + [Math]::Cos($r) * 28; $cy = 146 + [Math]::Sin($r) * 28
    $p = Ellipse ($cx - 26) ($cy - 26) 52 52; Body $g $p (C 120 220 90) (C 40 140 50) 6; $p.Dispose()
}
$p = Ellipse 116 134 24 24; Body $g $p (C 255 236 120) (C 220 160 40) 4; $p.Dispose()
Gloss $g 62 66 90 50 150
Sparkle $g 204 80 18 (C 255 255 255 240); Sparkle $g 46 200 12 (C 230 255 200 240)
Save $c 'charm'

# ------------------------------------------------------------------ potion (Bình hồi phục): green
$c = New-Canvas; $g = $c[1]
SoftGlow $g 128 160 120 (C 120 255 150 110)
$p = RoundRect 100 16 56 40 10; Body $g $p (C 210 160 110) (C 150 100 60) 8; $p.Dispose()      # cork
$flask = New-Object System.Drawing.Drawing2D.GraphicsPath
$flask.AddLine(106, 52, 106, 92); $flask.AddArc(30, 76, 196, 170, 250, 400); $flask.AddLine(150, 92, 150, 52); $flask.CloseFigure()
Body $g $flask (C 220 250 255) (C 170 220 236) 10
$liquid = New-Object System.Drawing.Drawing2D.GraphicsPath
$liquid.AddArc(38, 84, 180, 156, -12, 204); $liquid.CloseFigure()
$brush = Grad (RectF 38 120 180 120) (C 110 236 120) (C 20 150 70); $g.FillPath($brush, $liquid); $brush.Dispose()
$pen = Pen (C 255 255 255 130) 5; $g.DrawArc($pen, 52, 100, 152, 128, 20, 140); $pen.Dispose()
foreach ($b in @(@(96, 190, 16), @(140, 176, 22), @(158, 206, 12), @(114, 214, 10))) { $p = Ellipse $b[0] $b[1] $b[2] $b[2]; $brush = New-Object System.Drawing.SolidBrush (C 220 255 220 200); $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose() }
$pen = Pen $Ink 10; $g.DrawPath($pen, $flask); $pen.Dispose()
Gloss $g 62 100 54 90 170
# plus sign (healing)
$p = RoundRect 116 128 24 60 6; $brush = New-Object System.Drawing.SolidBrush (C 255 255 255 230); $g.FillPath($brush, $p); $p.Dispose()
$p = RoundRect 98 146 60 24 6; $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
Sparkle $g 206 70 16 (C 255 255 255 240)
Save $c 'potion'

# ------------------------------------------------------------------ crystal (Tinh thể sức mạnh)
$c = New-Canvas; $g = $c[1]
SoftGlow $g 128 128 126 (C 255 120 255 120)
$p = Poly @((Pt 60 120), (Pt 84 88), (Pt 104 128), (Pt 92 226), (Pt 58 214)); Body $g $p (C 140 220 255) (C 50 100 210) 8; $p.Dispose()
$p = Poly @((Pt 196 116), (Pt 176 92), (Pt 152 132), (Pt 166 226), (Pt 200 214)); Body $g $p (C 140 220 255) (C 50 100 210) 8; $p.Dispose()
$main = Poly @((Pt 128 14), (Pt 170 70), (Pt 160 232), (Pt 96 232), (Pt 86 70))
Body $g $main (C 255 160 255) (C 150 40 200) 10
$p = Poly @((Pt 128 14), (Pt 128 232), (Pt 96 232), (Pt 86 70)); $brush = New-Object System.Drawing.SolidBrush (C 255 255 255 60); $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
$pen = Pen (C 255 230 255 160) 5; $g.DrawLine($pen, 128, 24, 128, 222); $g.DrawLine($pen, 90, 72, 128, 92); $g.DrawLine($pen, 166, 72, 128, 92); $pen.Dispose()
$pen = Pen $Ink 10; $g.DrawPath($pen, $main); $pen.Dispose()
$p = RoundRect 50 214 156 30 12; Body $g $p (C 170 120 80) (C 110 70 40) 8; $p.Dispose()
Sparkle $g 200 44 20 (C 255 255 255 250); Sparkle $g 52 60 14 (C 255 220 255 240); Sparkle $g 222 150 10 (C 255 255 255 230)
Save $c 'crystal'

# ------------------------------------------------------------------ bag (Túi đồ)
$c = New-Canvas; $g = $c[1]
$pen = Pen $Ink 22; $g.DrawArc($pen, 70, 18, 116, 110, 180, 180); $pen.Dispose()
$pen = Pen (C 170 104 54) 12; $g.DrawArc($pen, 70, 18, 116, 110, 180, 180); $pen.Dispose()
$p = RoundRect 26 70 204 166 40; Body $g $p (C 206 136 70) (C 140 80 36) 10; $p.Dispose()
$p = RoundRect 26 70 204 82 36; Body $g $p (C 226 160 90) (C 176 108 52) 8; $p.Dispose()
$p = RoundRect 106 128 44 46 10; Body $g $p (C 255 222 100) (C 210 140 30) 6; $p.Dispose()
$p = Ellipse 120 144 16 16; $brush = New-Object System.Drawing.SolidBrush $Ink; $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
$pen = Pen (C 120 70 30) 4; $pen.DashStyle = 'Dash'; $g.DrawLine($pen, 46, 206, 210, 206); $pen.Dispose()
Gloss $g 50 78 90 40 120
Save $c 'bag'

# ------------------------------------------------------------------ shop stall (Tiệm đồ button)
$c = New-Canvas; $g = $c[1]
$p = RoundRect 40 120 176 114 10; Body $g $p (C 196 132 74) (C 132 80 40) 10; $p.Dispose()
$p = RoundRect 74 150 108 84 8; Body $g $p (C 110 70 40) (C 70 40 20) 6; $p.Dispose()
$p = Ellipse 104 176 48 48; Body $g $p (C 255 226 92) (C 226 140 22) 6; $p.Dispose()
$p = StarPath 128 201 15 7; $brush = New-Object System.Drawing.SolidBrush (C 255 246 190); $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
for ($i = 0; $i -lt 5; $i++) {
    $x = 22 + $i * 42.4
    $col = if ($i % 2 -eq 0) { @((C 240 80 70), (C 190 40 40)) } else { @((C 255 250 236), (C 230 214 190)) }
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddLine($x + 8, 40, $x + 34, 40); $p.AddLine($x + 42.4, 118, $x + 42.4, 118); $p.AddArc($x, 98, 42.4, 40, 0, 180); $p.CloseFigure()
    Body $g $p $col[0] $col[1] 7; $p.Dispose()
}
$p = RoundRect 30 22 196 30 12; Body $g $p (C 140 90 50) (C 100 60 30) 8; $p.Dispose()
Sparkle $g 222 150 14 (C 255 255 255 240)
Save $c 'shop'

# ------------------------------------------------------------------ outfit (tab Trang phục)
$c = New-Canvas; $g = $c[1]
$shirt = Poly @((Pt 92 30), (Pt 164 30), (Pt 226 72), (Pt 200 122), (Pt 178 108), (Pt 178 228), (Pt 78 228), (Pt 78 108), (Pt 56 122), (Pt 30 72))
Body $g $shirt (C 90 190 240) (C 30 100 180) 10
$p = Poly @((Pt 92 30), (Pt 128 70), (Pt 164 30)); Body $g $p (C 255 226 96) (C 220 150 30) 7; $p.Dispose()
$p = RoundRect 78 156 100 22 4; Body $g $p (C 255 222 100) (C 210 140 30) 6; $p.Dispose()
$p = StarPath 128 116 24 10; Body $g $p (C 255 246 180) (C 250 196 60) 5; $p.Dispose()
Gloss $g 70 40 70 60 120
Save $c 'outfit'

# ------------------------------------------------------------------ chest (rương kho báu)
$c = New-Canvas 320 256; $g = $c[1]
SoftGlow $g 160 90 120 (C 255 220 110 140)
foreach ($coin in @(@(96, 60), @(140, 44), @(186, 56), @(120, 74), @(166, 76))) { $p = Ellipse $coin[0] $coin[1] 40 40; Body $g $p (C 255 230 100) (C 220 140 24) 5; $p.Dispose() }
$p = RoundRect 34 104 252 136 18; Body $g $p (C 196 120 60) (C 128 70 30) 10; $p.Dispose()
$lid = New-Object System.Drawing.Drawing2D.GraphicsPath; $lid.AddArc(34, 50, 252, 120, 180, 180); $lid.AddLine(286, 110, 34, 110); $lid.CloseFigure()
$p = RoundRect 34 92 252 30 10; Body $g $p (C 210 136 70) (C 150 84 40) 8; $p.Dispose()
foreach ($x in 64, 236) { $p = RoundRect ($x - 12) 92 24 148 6; Body $g $p (C 255 222 100) (C 200 130 30) 6; $p.Dispose() }
$p = RoundRect 136 118 48 56 10; Body $g $p (C 255 226 100) (C 210 140 30) 7; $p.Dispose()
$p = Ellipse 152 134 16 16; $brush = New-Object System.Drawing.SolidBrush $Ink; $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
Sparkle $g 270 40 18 (C 255 255 255 250); Sparkle $g 50 60 12 (C 255 250 200 240)
Save $c 'chest'

# ------------------------------------------------------------------ lantern
$c = New-Canvas 192 256; $g = $c[1]
$pen = Pen $Ink 8; $g.DrawLine($pen, 96, 0, 96, 30); $g.DrawArc($pen, 70, 14, 52, 40, 180, 180); $pen.Dispose()
$p = RoundRect 52 40 88 26 8; Body $g $p (C 120 80 50) (C 80 50 30) 7; $p.Dispose()
$p = RoundRect 46 64 100 140 22; Body $g $p (C 255 240 170) (C 255 180 70) 9; $p.Dispose()
$p = Ellipse 72 110 48 64; $brush = New-Object System.Drawing.SolidBrush (C 255 255 230 230); $g.FillPath($brush, $p); $brush.Dispose(); $p.Dispose()
$pen = Pen (C 120 80 50) 7; $g.DrawLine($pen, 96, 66, 96, 202); $pen.Dispose()
$p = RoundRect 52 200 88 26 8; Body $g $p (C 120 80 50) (C 80 50 30) 7; $p.Dispose()
Save $c 'lantern'

# ------------------------------------------------------------------ glow (soft radial, tinted at runtime)
$c = New-Canvas 128 128; $g = $c[1]
SoftGlow $g 64 64 64 (C 255 255 255 255)
Save $c 'glow'

# ------------------------------------------------------------------ sparkle
$c = New-Canvas 96 96; $g = $c[1]
Sparkle $g 48 48 46 (C 255 255 255 255)
Save $c 'sparkle'

# ------------------------------------------------------------------ shelf plank (wood, 9-slice horizontally)
$c = New-Canvas 512 72; $g = $c[1]
$p = RoundRect 6 6 500 44 10; Body $g $p (C 196 128 70) (C 140 84 40) 6; $p.Dispose()
$pen = Pen (C 120 70 34 120) 3
foreach ($y in 20, 32) { $g.DrawBezier($pen, 20, $y, 160, ($y - 6), 300, ($y + 6), 492, $y) }
$pen.Dispose()
$p = RoundRect 6 44 500 20 6; Body $g $p (C 120 74 36) (C 90 52 24) 5; $p.Dispose()
Save $c 'shelf'

# ------------------------------------------------------------------ crystal ball decor
$c = New-Canvas 192 192; $g = $c[1]
SoftGlow $g 96 80 90 (C 140 220 255 130)
$p = RoundRect 50 140 92 40 12; Body $g $p (C 196 130 70) (C 130 76 36) 8; $p.Dispose()
$p = Ellipse 34 18 124 124; Body $g $p (C 190 240 255 230) (C 80 140 230 230) 9; $p.Dispose()
Gloss $g 52 30 60 40 190
Sparkle $g 120 96 12 (C 255 255 255 230); Sparkle $g 82 70 8 (C 255 255 255 200)
Save $c 'orb'

Write-Host 'Done.'
