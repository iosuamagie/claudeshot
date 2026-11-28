# Renders docs/demo.gif, docs/demo.mp4, docs/screenshot.png and docs/toolbar.png with claudeshot's real
# drawing code, on a made-up desktop: your real screen is never used. Needs ffmpeg in PATH.
# Run from the repo after install.ps1:  powershell -ExecutionPolicy Bypass -File .\docs\make-demo.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$docs = $PSScriptRoot
$root = Split-Path $docs
$frames = Join-Path ([IO.Path]::GetTempPath()) 'claudeshot-demo'
Remove-Item $frames -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $frames | Out-Null

$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $root 'claudeshot.exe')))
$OT = $asm.GetType('Overlay')
$bf = [Reflection.BindingFlags]'NonPublic,Instance'
function F($name) { $OT.GetField($name, $bf) }
function C($hex) { [Drawing.ColorTranslator]::FromHtml($hex) }

$W = 1280; $H = 720
$CAP = 60  # caption strip height
$PATH = 'D:\Claude-Projects\claude-screenshots\2026-11-29_14-03-22_118.png'
$ui = New-Object Drawing.Font('Segoe UI', 11)
$uiBold = New-Object Drawing.Font('Segoe UI Semibold', 11)
$mono = New-Object Drawing.Font('Cascadia Mono', 10.5)
if ($mono.Name -ne 'Cascadia Mono') { $mono = New-Object Drawing.Font('Consolas', 10.5) }
$capFont = New-Object Drawing.Font('Segoe UI Semibold', 17)

function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $d = $r * 2
  $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
  $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
  $p.CloseFigure(); $p
}
function Fill($g, $color, $gp) { $b = New-Object Drawing.SolidBrush $color; $g.FillPath($b, $gp); $b.Dispose() }
function Text($g, $s, $font, $color, [float]$x, [float]$y) { $b = New-Object Drawing.SolidBrush $color; $g.DrawString($s, $font, $b, $x, $y); $b.Dispose() }

# ---------- the made-up desktop: a chart window and a Claude Code terminal ----------
function Draw-Desktop($g, [string]$prompt) {
  $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'ClearTypeGridFit'
  $bg = New-Object Drawing.Drawing2D.LinearGradientBrush([Drawing.Rectangle]::new(0, 0, $W, $H), (C '#1f2b4a'), (C '#6b3f5c'), 35)
  $g.FillRectangle($bg, 0, 0, $W, $H); $bg.Dispose()

  # chart window
  Fill $g ([Drawing.Color]::FromArgb(70, 0, 0, 0)) (RoundRect 74 66 720 470 10)
  Fill $g (C '#ffffff') (RoundRect 70 60 720 470 10)
  Fill $g (C '#eef0f4') (RoundRect 70 60 720 36 10)
  $g.FillRectangle((New-Object Drawing.SolidBrush (C '#eef0f4')), 70, 80, 720, 16)
  Text $g 'Sales dashboard' $ui (C '#444') 86 68
  Text $g 'Monthly signups' (New-Object Drawing.Font('Segoe UI Semibold', 18)) (C '#1d1f24') 100 112
  Text $g '2026, all regions' $ui (C '#7a7f8a') 102 146
  $pen = New-Object Drawing.Pen (C '#e3e6ec')
  foreach ($i in 0..4) { $y = 440 - $i * 60; $g.DrawLine($pen, 110, $y, 760, $y) }
  $vals = 120, 165, 140, 210, 190, 250, 235, 300, 280, 330
  $months = 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
  for ($i = 0; $i -lt $vals.Count; $i++) {
    $x = 124 + $i * 63; $bh = $vals[$i] * 0.8
    $col = if ($i -eq 8) { C '#d97757' } else { C '#7da2e8' }
    Fill $g $col (RoundRect $x (440 - $bh) 40 $bh 5)
    Text $g $months[$i] $ui (C '#7a7f8a') ($x + 6) 448
  }
  Text $g 'Nov: -7%' $uiBold (C '#d97757') 620 160

  # terminal
  Fill $g ([Drawing.Color]::FromArgb(70, 0, 0, 0)) (RoundRect 834 126 410 540 10)
  Fill $g (C '#1e1e1e') (RoundRect 830 120 410 540 10)
  Fill $g (C '#2b2b2b') (RoundRect 830 120 410 36 10)
  $g.FillRectangle((New-Object Drawing.SolidBrush (C '#2b2b2b')), 830, 140, 410, 16)
  Text $g 'claude' $ui (C '#cfcfcf') 846 128
  Text $g '* Welcome to Claude Code' $mono (C '#d97757') 846 172
  Text $g '  /help for help' $mono (C '#8a8a8a') 846 194
  $box = RoundRect 842 540 386 104 6
  $bp = New-Object Drawing.Pen (C '#5a5a5a'); $g.DrawPath($bp, $box); $bp.Dispose()
  $rect = [Drawing.RectangleF]::new(852, 550, 368, 90)
  $b = New-Object Drawing.SolidBrush (C '#e8e8e8')
  $g.DrawString('> ' + $prompt, $mono, $b, $rect); $b.Dispose()
}

# ---------- overlay set-up: real Overlay object, fake screen ----------
$o = [Activator]::CreateInstance($OT, $true)   # its constructor grabs the real screen; replaced right below
$VS = $o.ClientSize
$desk = New-Object Drawing.Bitmap $VS.Width, $VS.Height
$g = [Drawing.Graphics]::FromImage($desk); $g.Clear((C '#1f2b4a')); Draw-Desktop $g ''; $g.Dispose()
$dim = New-Object Drawing.Bitmap $desk
$g = [Drawing.Graphics]::FromImage($dim)
$g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(72, 0, 0, 0))), 0, 0, $VS.Width, $VS.Height); $g.Dispose()
(F 'screen').GetValue($o).Dispose(); (F 'dim').GetValue($o).Dispose()
(F 'screen').SetValue($o, $desk); (F 'dim').SetValue($o, $dim)
$scale = (F 'scale').GetValue($o)
$full = New-Object Drawing.Bitmap $VS.Width, $VS.Height

function Overlay-Frame {
  $o.DrawToBitmap($full, [Drawing.Rectangle]::new(0, 0, $VS.Width, $VS.Height))
  $full.Clone([Drawing.Rectangle]::new(0, 0, $W, $H), [Drawing.Imaging.PixelFormat]::Format32bppArgb)
}
function Desktop-Frame([string]$prompt) {
  $b = New-Object Drawing.Bitmap $W, $H
  $g = [Drawing.Graphics]::FromImage($b); Draw-Desktop $g $prompt; $g.Dispose(); $b
}
function Set-Sel([int]$x1, [int]$y1, [int]$x2, [int]$y2) {
  (F 'sel').SetValue($o, [Drawing.Rectangle]::FromLTRB([math]::Min($x1, $x2), [math]::Min($y1, $y2), [math]::Max($x1, $x2), [math]::Max($y1, $y2)))
}
function Bar-Off { (F 'barVisible').SetValue($o, $false) }
function Bar-On { (F 'hover').SetValue($o, -1); $OT.GetMethod('PlaceBar', $bf).Invoke($o, $null) | Out-Null }
function Hover([int]$i) { (F 'hover').SetValue($o, $i) }
function Button-Rect([int]$i) { $OT.GetMethod('BarButton').Invoke($null, @((F 'bar').GetValue($o), $i, $scale)) }

# ---------- decorations drawn on top of each frame ----------
function Cursor($g, [string]$kind, [float]$x, [float]$y) {
  $g.SmoothingMode = 'AntiAlias'
  $black = New-Object Drawing.Pen ([Drawing.Color]::Black), 3; $white = New-Object Drawing.Pen ([Drawing.Color]::White), 1.4
  if ($kind -eq 'cross') {
    foreach ($p in $black, $white) {
      $g.DrawLine($p, $x - 11, $y, $x - 3, $y); $g.DrawLine($p, $x + 3, $y, $x + 11, $y)
      $g.DrawLine($p, $x, $y - 11, $x, $y - 3); $g.DrawLine($p, $x, $y + 3, $x, $y + 11)
    }
  } elseif ($kind -eq 'we') {
    $pts = @(@(-12, 0), @(-6, -5), @(-6, -2), @(6, -2), @(6, -5), @(12, 0), @(6, 5), @(6, 2), @(-6, 2), @(-6, 5)) | ForEach-Object { [Drawing.PointF]::new($x + $_[0], $y + $_[1]) }
    $g.FillPolygon([Drawing.Brushes]::White, $pts); $g.DrawPolygon((New-Object Drawing.Pen ([Drawing.Color]::Black), 1.2), $pts)
  } else {
    $pts = @(@(0, 0), @(0, 18), @(4.5, 14), @(7.5, 21), @(10, 20), @(7, 13), @(13, 13)) | ForEach-Object { [Drawing.PointF]::new($x + $_[0], $y + $_[1]) }
    $g.FillPolygon([Drawing.Brushes]::White, $pts); $g.DrawPolygon((New-Object Drawing.Pen ([Drawing.Color]::Black), 1.2), $pts)
  }
}
function Caption($g, [string]$step, [string]$text) {
  $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'ClearTypeGridFit'
  $g.FillRectangle((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(232, 20, 20, 19))), 0, $H - $CAP, $W, $CAP)
  $g.FillEllipse((New-Object Drawing.SolidBrush (C '#d97757')), 24, $H - $CAP + 14, 32, 32)
  $sz = $g.MeasureString($step, $capFont)
  Text $g $step $capFont (C '#1a1a1a') (40 - $sz.Width / 2) ($H - $CAP + 15)
  Text $g $text $capFont (C '#f2f2f2') 70 ($H - $CAP + 14)
}
function Tooltip($g, [string]$s, [float]$x, [float]$y) {
  $sz = $g.MeasureString($s, $ui)
  $g.FillRectangle((New-Object Drawing.SolidBrush (C '#f9f9f9')), $x, $y, $sz.Width + 10, $sz.Height + 6)
  $g.DrawRectangle((New-Object Drawing.Pen (C '#767676')), $x, $y, $sz.Width + 10, $sz.Height + 6)
  Text $g $s $ui (C '#1a1a1a') ($x + 5) ($y + 3)
}
function Toast($g) {
  $x = $W - 420; $y = $H - $CAP - 120
  Fill $g ([Drawing.Color]::FromArgb(90, 0, 0, 0)) (RoundRect ($x + 3) ($y + 4) 400 104 8)
  Fill $g (C '#2b2b2b') (RoundRect $x $y 400 104 8)
  $ico = New-Object Drawing.Icon((Join-Path $root 'claudeshot.ico'), 32, 32)
  $g.DrawIcon($ico, $x + 16, $y + 16); $ico.Dispose()
  Text $g 'claudeshot' $ui (C '#a0a0a0') ($x + 60) ($y + 12)
  Text $g 'Path copied, press Ctrl+V' $uiBold (C '#ffffff') ($x + 60) ($y + 36)
  $g.DrawString($PATH, (New-Object Drawing.Font('Segoe UI', 9)), (New-Object Drawing.SolidBrush (C '#c8c8c8')), [Drawing.RectangleF]::new($x + 60, $y + 60, 330, 40))
}

$script:n = 0
function Emit($bmp, [int]$count, [scriptblock]$decorate) {
  $g = [Drawing.Graphics]::FromImage($bmp)
  & $decorate $g
  $g.Dispose()
  for ($i = 0; $i -lt $count; $i++) { $bmp.Save((Join-Path $frames ('f{0:D4}.png' -f $script:n)), [Drawing.Imaging.ImageFormat]::Png); $script:n++ }
  $bmp.Dispose()
}
function Ease([double]$t) { 1 - [math]::Pow(1 - $t, 3) }

$tips = $OT.GetField('Tips', [Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
$sx = 100; $sy = 100; $ex = 700; $ey = 450   # selection drag

# 1. desktop
Emit (Desktop-Frame '') 14 { param($g) Cursor $g 'arrow' 640 300; Caption $g '1' 'Press PrtSc' }
# 2. overlay, start dragging
(F 'sel').SetValue($o, [Drawing.Rectangle]::Empty); Bar-Off
Emit (Overlay-Frame) 6 { param($g) Cursor $g 'cross' $sx $sy; Caption $g '2' 'Drag over the area you want' }
for ($k = 1; $k -le 14; $k++) {
  $te = Ease ($k / 14); $cx = [int]($sx + ($ex - $sx) * $te); $cy = [int]($sy + ($ey - $sy) * $te)
  Set-Sel $sx $sy $cx $cy
  Emit (Overlay-Frame) 1 { param($g) Cursor $g 'cross' $cx $cy; Caption $g '2' 'Drag over the area you want' }
}
# 3. release, then resize the right edge
Bar-On
Emit (Overlay-Frame) 8 { param($g) Cursor $g 'cross' $ex $ey; Caption $g '3' 'Fine-tune it: drag the round handles or move it' }
Bar-Off
for ($k = 1; $k -le 8; $k++) {
  $rx = [int]($ex + 70 * (Ease ($k / 8)))
  Set-Sel $sx $sy $rx $ey
  Emit (Overlay-Frame) 1 { param($g) Cursor $g 'we' $rx 280; Caption $g '3' 'Fine-tune it: drag the round handles or move it' }
}
$ex = $ex + 70
Bar-On
Emit (Overlay-Frame) 6 { param($g) Cursor $g 'we' $ex 280; Caption $g '3' 'Fine-tune it: drag the round handles or move it' }
# 4. hover every button
$bar = (F 'bar').GetValue($o)
foreach ($i in 0..4) {
  Hover $i
  $r = Button-Rect $i
  Emit (Overlay-Frame) 10 { param($g) Cursor $g 'arrow' ($r.X + $r.Width / 2) ($r.Y + $r.Height / 2); Tooltip $g $tips[$i] $r.Left ($bar.Bottom + 4); Caption $g '4' 'Pick an action (each one has a shortcut)' }
}
Hover 0
$r = Button-Rect 0
Emit (Overlay-Frame) 6 { param($g) Cursor $g 'arrow' ($r.X + $r.Width / 2) ($r.Y + $r.Height / 2); Tooltip $g $tips[0] $r.Left ($bar.Bottom + 4); Caption $g '4' 'Copy path: saves the PNG and copies its path' }
$still = Overlay-Frame   # README screenshot
# 5. back on the desktop with the notification, then paste into Claude Code
Emit (Desktop-Frame '') 14 { param($g) Cursor $g 'arrow' 1000 420; Toast $g; Caption $g '5' 'The file path is on your clipboard' }
Emit (Desktop-Frame $PATH) 10 { param($g) Cursor $g 'arrow' 1000 420; Caption $g '5' 'Ctrl+V in Claude Code: it attaches the image' }
$q = " what's wrong with November?"
for ($k = 2; $k -le $q.Length; $k += 2) {
  Emit (Desktop-Frame ($PATH + $q.Substring(0, $k))) 1 { param($g) Cursor $g 'arrow' 1000 420; Caption $g '5' 'Ctrl+V in Claude Code: it attaches the image' }
}
Emit (Desktop-Frame ($PATH + $q)) 24 { param($g) Cursor $g 'arrow' 1000 420; Caption $g '5' 'Ctrl+V in Claude Code: it attaches the image' }

$still.Save((Join-Path $docs 'screenshot.png'), [Drawing.Imaging.ImageFormat]::Png); $still.Dispose()

# ---------- toolbar.png: the bar at 2x with a label under each button ----------
$plain = New-Object Drawing.Bitmap $VS.Width, $VS.Height
$g = [Drawing.Graphics]::FromImage($plain); $g.Clear((C '#16171b')); $g.Dispose()
(F 'screen').SetValue($o, $plain); (F 'dim').SetValue($o, $plain)
(F 'scale').SetValue($o, [single]2)
$scale = 2
(F 'sel').SetValue($o, [Drawing.Rectangle]::new(-50, -50, 10, 10))   # off-canvas so only the bar shows
(F 'bar').SetValue($o, [Drawing.Rectangle]::new(40, 30, 0, 0))
(F 'bar').SetValue($o, [Drawing.Rectangle]::new([Drawing.Point]::new(40, 30), $OT.GetMethod('BarSize').Invoke($null, @([single]2))))
(F 'barVisible').SetValue($o, $true); Hover -1
$o.DrawToBitmap($full, [Drawing.Rectangle]::new(0, 0, $VS.Width, $VS.Height))
$bar = (F 'bar').GetValue($o)
$img = $full.Clone([Drawing.Rectangle]::new(0, 0, $bar.Right + 40, $bar.Bottom + 90), [Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [Drawing.Graphics]::FromImage($img); $g.TextRenderingHint = 'ClearTypeGridFit'
$labels = @(@('Copy path', 'Enter'), @('Copy image', 'Ctrl+C'), @('Save as', 'Ctrl+S'), @('Pin', 'P'), @('Cancel', 'Esc'))
$f1 = New-Object Drawing.Font('Segoe UI Semibold', 10.5); $f2 = New-Object Drawing.Font('Cascadia Mono', 9.5)
foreach ($i in 0..4) {
  $r = Button-Rect $i; $cx = $r.X + $r.Width / 2
  $s1 = $g.MeasureString($labels[$i][0], $f1); $s2 = $g.MeasureString($labels[$i][1], $f2)
  Text $g $labels[$i][0] $f1 (C '#f2f2f2') ($cx - $s1.Width / 2) ($bar.Bottom + 16)
  Text $g $labels[$i][1] $f2 (C '#d97757') ($cx - $s2.Width / 2) ($bar.Bottom + 42)
}
$g.Dispose()
$img.Save((Join-Path $docs 'toolbar.png'), [Drawing.Imaging.ImageFormat]::Png); $img.Dispose()
$o.Dispose()

# ---------- encode ----------
$in = Join-Path $frames 'f%04d.png'
ffmpeg -v error -y -framerate 10 -i $in -c:v libx264 -pix_fmt yuv420p -crf 20 -movflags +faststart (Join-Path $docs 'demo.mp4')
ffmpeg -v error -y -framerate 10 -i $in -vf 'scale=840:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle' -loop 0 (Join-Path $docs 'demo.gif')
Remove-Item $frames -Recurse -Force
Write-Host "frames: $script:n"
Get-ChildItem $docs -File | Select-Object Name, @{n = 'KB'; e = { [int]($_.Length / 1KB) } } | Format-Table -AutoSize
