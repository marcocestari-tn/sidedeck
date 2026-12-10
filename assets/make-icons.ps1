# Disegna l'icona di SideDeck ("schermo a fianco": un monitor e, accanto, un piccolo schermo blu)
# e ne scrive tutte le misure che il progetto usa. Il disegno sta tutto qui: per cambiarlo si cambia
# Draw-Glyph e si rilancia lo script. Usa solo System.Drawing di Windows, nessun pacchetto.
#
#   .\assets\make-icons.ps1            scrive i file al loro posto nel progetto
#   .\assets\make-icons.ps1 -To <dir>  li scrive tutti in una cartella, per guardarli prima
#
# Dopo: ricompilare le pagine e i due programmi (vedi AGENTS.md), perche' l'icona finisce anche negli eseguibili.

param([string]$To)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$dark = [Drawing.Color]::FromArgb(0x16, 0x16, 0x16)
$blue = [Drawing.Color]::FromArgb(0x33, 0x8C, 0xED)

function New-RoundRect([double]$x, [double]$y, [double]$w, [double]$h, [double]$r) {
    $p = [Drawing.Drawing2D.GraphicsPath]::new()
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    $p
}

# Il disegno, in un quadrato di 120 unita'. Nelle misure piccole il tratto e' piu' spesso, cosi' il monitor non sparisce.
function Draw-Glyph([Drawing.Graphics]$g, [double]$stroke) {
    $pen = [Drawing.Pen]::new([Drawing.Color]::White, $stroke)
    $pen.LineJoin = 'Round'
    $screen = New-RoundRect 14 30 62 44 6
    $g.DrawPath($pen, $screen)                 # il monitor del PC
    $g.DrawLine($pen, 45, 74, 45, 90)          # il piede
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawLine($pen, 32, 90, 58, 90)          # la base
    $side = New-RoundRect 84 44 24 46 6
    $brush = [Drawing.SolidBrush]::new($blue)
    $g.FillPath($brush, $side)                 # lo schermo a fianco
    $pen.Dispose(); $brush.Dispose(); $screen.Dispose(); $side.Dispose()
}

# Una misura dell'icona.
function New-Icon([int]$size) {
    $ss = [Math]::Min(8, [Math]::Max(1, [Math]::Floor(2048 / $size)))   # si disegna in grande e poi si riduce: bordi puliti
    $px = $size * $ss
    $big = [Drawing.Bitmap]::new($px, $px, [Drawing.Imaging.PixelFormat]::Format32bppPArgb)
    $g = [Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([Drawing.Color]::Transparent)
    $u = $px / 120.0
    $fill = [Drawing.SolidBrush]::new($dark)
    $g.ScaleTransform($u, $u)
    $back = New-RoundRect 0 0 120 120 28
    $g.FillPath($fill, $back)
    $back.Dispose()
    $stroke = if ($size -le 20) { 10 } elseif ($size -le 32) { 9 } elseif ($size -le 48) { 8 } else { 7 }
    Draw-Glyph $g $stroke
    $fill.Dispose(); $g.Dispose()

    $out = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'HighQuality'
    $g.CompositingMode = 'SourceCopy'
    $attr = [Drawing.Imaging.ImageAttributes]::new()
    $attr.SetWrapMode('TileFlipXY')
    $g.DrawImage($big, [Drawing.Rectangle]::new(0, 0, $size, $size), 0, 0, $px, $px, 'Pixel', $attr)
    $attr.Dispose(); $g.Dispose(); $big.Dispose()
    $out
}

function Get-PngBytes([Drawing.Bitmap]$bmp) {
    $ms = [IO.MemoryStream]::new()
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    $ms.ToArray()
}

# Una voce di un file .ico nel formato classico (bitmap a 32 bit con trasparenza, righe dal basso).
function Get-IcoBitmapBytes([Drawing.Bitmap]$bmp) {
    $n = $bmp.Width
    $rect = [Drawing.Rectangle]::new(0, 0, $n, $n)
    $data = $bmp.LockBits($rect, 'ReadOnly', [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $pixels = [byte[]]::new($n * $n * 4)
    for ($y = 0; $y -lt $n; $y++) {
        [Runtime.InteropServices.Marshal]::Copy([IntPtr]::Add($data.Scan0, $y * $data.Stride), $pixels, ($n - 1 - $y) * $n * 4, $n * 4)
    }
    $bmp.UnlockBits($data)
    $maskRow = [int]([Math]::Floor(($n + 31) / 32) * 4)
    $mask = [byte[]]::new($maskRow * $n)
    for ($y = 0; $y -lt $n; $y++) {
        for ($x = 0; $x -lt $n; $x++) {
            if ($pixels[($y * $n + $x) * 4 + 3] -eq 0) { $mask[$y * $maskRow + ($x -shr 3)] = $mask[$y * $maskRow + ($x -shr 3)] -bor (0x80 -shr ($x -band 7)) }
        }
    }
    $ms = [IO.MemoryStream]::new()
    $w = [IO.BinaryWriter]::new($ms)
    $w.Write([uint32]40); $w.Write([int32]$n); $w.Write([int32]($n * 2)); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]0); $w.Write([uint32]($pixels.Length + $mask.Length)); $w.Write([int32]0); $w.Write([int32]0); $w.Write([uint32]0); $w.Write([uint32]0)
    $w.Write($pixels); $w.Write($mask); $w.Flush()
    $ms.ToArray()
}

# Il file .ico: 256 px come PNG, le misure piccole come bitmap (cosi' lo leggono tutti i programmi di Windows).
function Get-IcoBytes([int[]]$sizes) {
    $entries = foreach ($s in $sizes) {
        $bmp = New-Icon $s
        [byte[]]$bytes = if ($s -ge 256) { Get-PngBytes $bmp } else { Get-IcoBitmapBytes $bmp }
        $bmp.Dispose()
        [pscustomobject]@{ Size = $s; Bytes = $bytes }
    }
    $ms = [IO.MemoryStream]::new()
    $w = [IO.BinaryWriter]::new($ms)
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$entries.Count)
    $offset = 6 + 16 * $entries.Count
    foreach ($e in $entries) {
        $b = [byte]($e.Size -band 0xFF)      # 256 si scrive 0
        $w.Write($b); $w.Write($b); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$e.Bytes.Length); $w.Write([uint32]$offset)
        $offset += $e.Bytes.Length
    }
    foreach ($e in $entries) { $w.Write($e.Bytes) }
    $w.Flush()
    $ms.ToArray()
}

$root = Split-Path $PSScriptRoot -Parent
function Save([string]$projectPath, [byte[]]$bytes) {
    $path = if ($To) { Join-Path $To (Split-Path $projectPath -Leaf) } else { Join-Path $root $projectPath }
    [IO.File]::WriteAllBytes($path, $bytes)
    Write-Host ('{0,8}  {1}' -f $bytes.Length, $path)
}
function Save-Png([string]$projectPath, [int]$size) {
    $bmp = New-Icon $size
    Save $projectPath (Get-PngBytes $bmp)
    $bmp.Dispose()
}

if ($To) { $null = New-Item -ItemType Directory -Force $To }

$ico = Get-IcoBytes 256, 64, 48, 40, 32, 24, 20, 16
Save 'assets\sidedeck.ico' $ico
if (-not $To) {
    Save 'src\SideDeck.Service\sidedeck.ico' $ico    # quella che finisce nei due eseguibili
    Save 'web\public\favicon.ico' $ico
}
Save-Png 'assets\icon-1024.png' 1024
Save-Png 'web\public\icon-192.png' 192
