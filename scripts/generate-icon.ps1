param(
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\src\OpenDive.App\Assets\opendive.ico')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRectanglePath {
    param(
        [System.Drawing.RectangleF]$Rectangle,
        [float]$Radius
    )

    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = $Radius * 2
    $path.AddArc($Rectangle.X, $Rectangle.Y, $diameter, $diameter, 180, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Y, $diameter, $diameter, 270, 90)
    $path.AddArc($Rectangle.Right - $diameter, $Rectangle.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Rectangle.X, $Rectangle.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = [System.Collections.Generic.List[byte[]]]::new()

foreach ($size in $sizes) {
    $bitmap = [System.Drawing.Bitmap]::new(
        $size,
        $size,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)

        $scale = $size / 256.0
        $inset = 8 * $scale
        $backgroundRect = [System.Drawing.RectangleF]::new(
            $inset,
            $inset,
            (256 * $scale) - (2 * $inset),
            (256 * $scale) - (2 * $inset))
        $backgroundPath = New-RoundedRectanglePath -Rectangle $backgroundRect -Radius (54 * $scale)
        $backgroundBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
            $backgroundRect,
            [System.Drawing.Color]::FromArgb(255, 15, 23, 42),
            [System.Drawing.Color]::FromArgb(255, 8, 47, 73),
            45.0)
        $graphics.FillPath($backgroundBrush, $backgroundPath)
        $backgroundBrush.Dispose()
        $backgroundPath.Dispose()

        $ringPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 34, 211, 238), 19 * $scale)
        try {
            $graphics.DrawEllipse($ringPen, 60 * $scale, 44 * $scale, 136 * $scale, 136 * $scale)
        }
        finally {
            $ringPen.Dispose()
        }

        $arrowPen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 20 * $scale)
        try {
            $arrowPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
            $arrowPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
            $arrowPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
            $graphics.DrawLine($arrowPen, 128 * $scale, 92 * $scale, 128 * $scale, 166 * $scale)
            $graphics.DrawLine($arrowPen, 96 * $scale, 136 * $scale, 128 * $scale, 168 * $scale)
            $graphics.DrawLine($arrowPen, 160 * $scale, 136 * $scale, 128 * $scale, 168 * $scale)
        }
        finally {
            $arrowPen.Dispose()
        }
    }
    finally {
        $graphics.Dispose()
    }

    $stream = [System.IO.MemoryStream]::new()
    try {
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        $images.Add($stream.ToArray())
    }
    finally {
        $stream.Dispose()
        $bitmap.Dispose()
    }
}

$resolvedOutput = [System.IO.Path]::GetFullPath($OutputPath)
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($resolvedOutput)) | Out-Null

$output = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($output)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($index = 0; $index -lt $sizes.Count; $index++) {
        $size = $sizes[$index]
        $dimension = if ($size -ge 256) { 0 } else { $size }
        $data = $images[$index]
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$data.Length)
        $writer.Write([uint32]$offset)
        $offset += $data.Length
    }

    foreach ($data in $images) {
        $writer.Write($data)
    }

    $writer.Flush()
    [System.IO.File]::WriteAllBytes($resolvedOutput, $output.ToArray())
}
finally {
    $writer.Dispose()
    $output.Dispose()
}

Write-Output "Wrote $resolvedOutput"
