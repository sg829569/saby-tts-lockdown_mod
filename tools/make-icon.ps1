# Draws the installer icon: a green plus with "jr" in the middle.
#
#   powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
#
# Writes installer\LpTTsInstaller\jr.ico with 16-256 px frames. The icon is
# referenced by LpTTsInstaller.csproj (ApplicationIcon), so it also becomes the
# icon of LpTTs-Setup.exe in Explorer and on the taskbar body.

[CmdletBinding()]
param([string]$OutFile)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutFile) {
    $OutFile = Join-Path $root 'installer\LpTTsInstaller\jr.ico'
}

function New-PlusFrame {
    param([int]$Size)

    $bmp = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $bmp.SetResolution(96, 96)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    # Plus on the left, "jr" big and immediately to the right of it.
    $plusSize = [Math]::Round($Size * 0.42)
    $thickness = [Math]::Round($plusSize * 0.36)
    $left = [single]([Math]::Round($Size * 0.03))
    $right = [single]($left + $plusSize)
    $top = [single](($Size - $plusSize) / 2.0)
    $bottom = [single]($top + $plusSize)
    $centerX = [single](($left + $right) / 2.0)
    $centerY = [single]($Size / 2.0)
    $armX1 = [single]($centerX - $thickness / 2.0)
    $armX2 = [single]($centerX + $thickness / 2.0)
    $armY1 = [single]($centerY - $thickness / 2.0)
    $armY2 = [single]($centerY + $thickness / 2.0)

    $points = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($left, $armY1),
        [System.Drawing.PointF]::new($armX1, $armY1),
        [System.Drawing.PointF]::new($armX1, $top),
        [System.Drawing.PointF]::new($armX2, $top),
        [System.Drawing.PointF]::new($armX2, $armY1),
        [System.Drawing.PointF]::new($right, $armY1),
        [System.Drawing.PointF]::new($right, $armY2),
        [System.Drawing.PointF]::new($armX2, $armY2),
        [System.Drawing.PointF]::new($armX2, $bottom),
        [System.Drawing.PointF]::new($armX1, $bottom),
        [System.Drawing.PointF]::new($armX1, $armY2),
        [System.Drawing.PointF]::new($left, $armY2)
    )

    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddPolygon($points)

    $light = [System.Drawing.Color]::FromArgb(102, 204, 102)
    $dark = [System.Drawing.Color]::FromArgb(22, 122, 48)
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Point]::new(0, 0),
        [System.Drawing.Point]::new($Size, $Size),
        $light,
        $dark)

    $g.FillPath($brush, $path)

    $edge = [System.Drawing.Color]::FromArgb(14, 76, 32)
    $penWidth = [single][Math]::Max(1.0, $Size / 48.0)
    $pen = [System.Drawing.Pen]::new($edge, $penWidth)
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($pen, $path)

    # "jr" fills the space to the right of the plus.
    $textLeft = [single]($right + [Math]::Round($Size * 0.02))
    $textWidth = [single]([Math]::Max(1, $Size - $textLeft - [Math]::Round($Size * 0.02)))
    $maxHeight = [single]($Size * 0.66)

    $fontPx = [single]($Size * 0.60)
    $font = [System.Drawing.Font]::new(
        'Arial',
        $fontPx,
        [System.Drawing.FontStyle]::Bold,
        [System.Drawing.GraphicsUnit]::Pixel)

    $measured = $g.MeasureString('jr', $font)
    $scale = [Math]::Min(1.0, [Math]::Min($textWidth / $measured.Width, $maxHeight / $measured.Height))
    if ($scale -lt 0.99 -or $scale -gt 1.0) {
        $font.Dispose()
        $font = [System.Drawing.Font]::new(
            'Arial',
            [single]($fontPx * $scale),
            [System.Drawing.FontStyle]::Bold,
            [System.Drawing.GraphicsUnit]::Pixel)
    }

    $format = [System.Drawing.StringFormat]::new()
    $format.Alignment = [System.Drawing.StringAlignment]::Near
    $format.LineAlignment = [System.Drawing.StringAlignment]::Center

    $textRect = [System.Drawing.RectangleF]::new($textLeft, 0, $textWidth, $Size)

    $textBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Point]::new([int]$textLeft, 0),
        [System.Drawing.Point]::new([int]($textLeft + $textWidth), $Size),
        [System.Drawing.Color]::FromArgb(64, 170, 80),
        [System.Drawing.Color]::FromArgb(10, 90, 35))

    if ($Size -ge 24) {
        $halo = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(70, 255, 255, 255))
        $offsetX = [single][Math]::Max(1.0, $Size / 120.0)
        $haloRect = [System.Drawing.RectangleF]::new($textLeft - $offsetX, 0, $textWidth + $offsetX * 2, $Size)
        $g.DrawString('jr', $font, $halo, $haloRect, $format)
        $halo.Dispose()
    }

    $g.DrawString('jr', $font, $textBrush, $textRect, $format)
    $textBrush.Dispose()
    $format.Dispose()
    $font.Dispose()
    $pen.Dispose()
    $brush.Dispose()
    $path.Dispose()

    $stream = [System.IO.MemoryStream]::new()
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    $g.Dispose()
    $bmp.Dispose()

    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($size in $sizes) {
    $frames += ,(New-PlusFrame -Size $size)
}

$directory = Split-Path -Parent $OutFile
if (-not (Test-Path $directory)) {
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
}

$file = [System.IO.File]::Create($OutFile)
$writer = [System.IO.BinaryWriter]::new($file)

$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$sizes.Count)

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dimension = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dimension)
    $writer.Write([byte]$dimension)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$frames[$i].Length)
    $writer.Write([UInt32]$offset)
    $offset += $frames[$i].Length
}

foreach ($frame in $frames) {
    $writer.Write($frame)
}

$writer.Flush()
$writer.Dispose()
$file.Dispose()

$info = Get-Item $OutFile
Write-Host ('Icon written: {0} ({1:N1} KB, {2} sizes)' -f $info.FullName, ($info.Length / 1KB), $sizes.Count)
