$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Color([string] $hex) {
    [Drawing.ColorTranslator]::FromHtml($hex)
}

function Tile($graphics, [Drawing.RectangleF] $bounds, [float] $radius, [Drawing.Brush] $brush) {
    $diameter = $radius * 2
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $path.AddArc($bounds.Left, $bounds.Top, $diameter, $diameter, 180, 90)
        $path.AddArc($bounds.Right - $diameter, $bounds.Top, $diameter, $diameter, 270, 90)
        $path.AddArc($bounds.Right - $diameter, $bounds.Bottom - $diameter, $diameter, $diameter, 0, 90)
        $path.AddArc($bounds.Left, $bounds.Bottom - $diameter, $diameter, $diameter, 90, 90)
        $path.CloseFigure()
        $graphics.FillPath($brush, $path)
    } finally { $path.Dispose() }
}

function Paint-Icon([int] $size) {
    $bitmap = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $tile = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0, 0, 256, 256),
        (Color '#243D70'), (Color '#10223E'), 43.0)
    $aqua = [Drawing.SolidBrush]::new((Color '#57E3CC'))
    $white = [Drawing.SolidBrush]::new((Color '#EDF8FF'))
    $blue = [Drawing.SolidBrush]::new((Color '#254773'))
    $dark = [Drawing.SolidBrush]::new((Color '#132A4D'))
    try {
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.ScaleTransform($size / 256.0, $size / 256.0)
        Tile $graphics ([Drawing.RectangleF]::new(4, 4, 248, 248)) 52 $tile
        Tile $graphics ([Drawing.RectangleF]::new(110, 87, 109, 111)) 13 $aqua
        Tile $graphics ([Drawing.RectangleF]::new(120, 97, 89, 91)) 7 $dark
        Tile $graphics ([Drawing.RectangleF]::new(183, 155, 14, 14)) 3 $aqua
        Tile $graphics ([Drawing.RectangleF]::new(183, 131, 14, 14)) 3 $aqua
        Tile $graphics ([Drawing.RectangleF]::new(37, 57, 132, 101)) 14 $white
        Tile $graphics ([Drawing.RectangleF]::new(48, 68, 110, 78)) 7 $blue
        Tile $graphics ([Drawing.RectangleF]::new(94, 151, 18, 30)) 5 $white
        Tile $graphics ([Drawing.RectangleF]::new(72, 174, 63, 11)) 5 $white
        foreach ($x in 62, 88) {
            foreach ($y in 82, 108) {
                Tile $graphics ([Drawing.RectangleF]::new($x, $y, 15, 15)) 3 $white
            }
        }
        return $bitmap
    } finally {
        $graphics.Dispose()
        $tile.Dispose()
        $aqua.Dispose()
        $white.Dispose()
        $blue.Dispose()
        $dark.Dispose()
    }
}

function Encode-Frame([Drawing.Bitmap] $bitmap) {
    $stream = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($stream)
    try {
        $n = $bitmap.Width
        if ($n -eq 256) {
            $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
        } else {
            $writer.Write([int]40)
            $writer.Write([int]$n)
            $writer.Write([int]($n * 2))
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([byte[]]::new(24))
            for ($y = $n - 1; $y -ge 0; $y--) {
                for ($x = 0; $x -lt $n; $x++) {
                    $pixel = $bitmap.GetPixel($x, $y)
                    $writer.Write([byte[]]@($pixel.B, $pixel.G, $pixel.R, $pixel.A))
                }
            }
            $maskStride = [int]([Math]::Ceiling($n / 32.0) * 4)
            for ($y = $n - 1; $y -ge 0; $y--) {
                $mask = [byte[]]::new($maskStride)
                for ($x = 0; $x -lt $n; $x++) {
                    if ($bitmap.GetPixel($x, $y).A -eq 0) {
                        $index = $x -shr 3
                        $mask[$index] = $mask[$index] -bor (128 -shr ($x -band 7))
                    }
                }
                $writer.Write($mask)
            }
        }
        return ,$stream.ToArray()
    } finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

$assets = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets'
New-Item -Path $assets -ItemType Directory -Force | Out-Null
$frames = foreach ($size in 16, 20, 24, 32, 40, 48, 64, 256) {
    $bitmap = Paint-Icon $size
    try {
        $bytes = Encode-Frame $bitmap
        if ($size -eq 256) { [IO.File]::WriteAllBytes((Join-Path $assets 'desktop-layouts.png'), $bytes) }
        [pscustomobject]@{ Size = $size; Bytes = $bytes }
    } finally { $bitmap.Dispose() }
}

$ico = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $assets 'desktop-layouts.ico')))
try {
    $ico.Write([uint16]0)
    $ico.Write([uint16]1)
    $ico.Write([uint16]$frames.Count)
    $offset = 6 + $frames.Count * 16
    foreach ($frame in $frames) {
        $dimension = [byte]($frame.Size % 256)
        $ico.Write([byte[]]@($dimension, $dimension, 0, 0))
        $ico.Write([uint16]1)
        $ico.Write([uint16]32)
        $ico.Write([int]$frame.Bytes.Length)
        $ico.Write([int]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $ico.Write([byte[]]$frame.Bytes) }
} finally { $ico.Dispose() }
