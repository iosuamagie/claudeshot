# Draws claudeshot.ico from the pixel map below (orange critter holding a camera).
# Run it only after editing the map; install.ps1 uses the committed claudeshot.ico.
Add-Type -AssemblyName System.Drawing
$map = @(
  '................'
  '................'
  '...OOOOOOOOOO...'
  '...OOOOOOOOOO...'
  '...OOKKOOKKOO...'
  '...OOKKOOKKOO...'
  '...OOOOOOOOOOR..'
  '..OOOOOOOGGGGG..'
  '..OOOOOOOGGSGG..'
  '...OOOOOOGSKSGO.'
  '...OOOOOOGGSGGO.'
  '...OOOOOOGGGGG..'
  '....O.O..O.O....'
  '....O.O..O.O....'
  '................'
  '................'
)
$colors = @{ O = '#D97757'; K = '#1A1A1A'; G = '#3A3A3A'; S = '#8C8C8C'; R = '#E53935' }

$sizes = 16, 32, 48, 256
$pngs = foreach ($s in $sizes) {
  $k = $s / 16  # whole-pixel scaling keeps the pixel art sharp
  $bmp = New-Object Drawing.Bitmap $s, $s
  $g = [Drawing.Graphics]::FromImage($bmp)
  for ($y = 0; $y -lt 16; $y++) {
    for ($x = 0; $x -lt 16; $x++) {
      $c = [string]$map[$y][$x]
      if ($c -ne '.') {
        $br = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($colors[$c]))
        $g.FillRectangle($br, $x * $k, $y * $k, $k, $k)
        $br.Dispose()
      }
    }
  }
  $g.Dispose()
  $ms = New-Object IO.MemoryStream
  if ($s -eq 256) {
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
  } else {
    # Small sizes as classic 32-bit DIB: .NET's Icon class can't read PNG frames at these sizes.
    $bw = New-Object IO.BinaryWriter $ms
    $mask = [int]([math]::Ceiling($s / 32) * 4 * $s)
    $bw.Write([int]40); $bw.Write([int]$s); $bw.Write([int]($s * 2)); $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]0); $bw.Write([int]($s * $s * 4 + $mask)); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)
    for ($y = $s - 1; $y -ge 0; $y--) {  # bottom-up rows, BGRA
      for ($x = 0; $x -lt $s; $x++) {
        $c = $bmp.GetPixel($x, $y)
        $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
      }
    }
    $bw.Write((New-Object byte[] $mask))  # AND mask unused: alpha does the transparency
  }
  $bmp.Dispose()
  , $ms.ToArray()
}

# ICO file: header, one 16-byte entry per size, then the PNG images.
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $w.Write([byte]($sizes[$i] % 256)); $w.Write([byte]($sizes[$i] % 256))  # 256 is stored as 0
  $w.Write([byte]0); $w.Write([byte]0)
  $w.Write([uint16]1); $w.Write([uint16]32)
  $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
  $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'claudeshot.ico'), $out.ToArray())
Write-Host 'claudeshot.ico written'
