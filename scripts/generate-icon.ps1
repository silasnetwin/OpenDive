param(
    [string]$Source = (Join-Path $PSScriptRoot '..\docs\design-reference\source\images\opendive_brand_identity_sheet.jpg'),
    [string]$OutputPath = (Join-Path $PSScriptRoot '..\src\OpenDive.App\Assets\opendive.ico'),
    [string]$PreviewPath = (Join-Path $PSScriptRoot '..\docs\design-reference\generated\opendive-icon-256.png'),
    [int]$CropX = 106,
    [int]$CropY = 114,
    [int]$CropSize = 506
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

function Get-AlphaMask {
    param([int]$Size, [float]$Radius)

    $mask = [System.Drawing.Bitmap]::new(
        $Size,
        $Size,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($mask)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $rect = [System.Drawing.RectangleF]::new(0, 0, $Size, $Size)
        $path = New-RoundedRectanglePath -Rectangle $rect -Radius $Radius
        try {
            $brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::White)
            try {
                $graphics.FillPath($brush, $path)
            }
            finally {
                $brush.Dispose()
            }
        }
        finally {
            $path.Dispose()
        }
    }
    finally {
        $graphics.Dispose()
    }

    return $mask
}

function Apply-Mask {
    param(
        [System.Drawing.Bitmap]$Image,
        [System.Drawing.Bitmap]$Mask
    )

    $rect = [System.Drawing.Rectangle]::new(0, 0, $Image.Width, $Image.Height)
    $imageData = $Image.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $maskData = $Mask.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $bytes = [Math]::Abs($imageData.Stride) * $Image.Height
        $pixels = [byte[]]::new($bytes)
        $maskPixels = [byte[]]::new([Math]::Abs($maskData.Stride) * $Mask.Height)
        [System.Runtime.InteropServices.Marshal]::Copy($imageData.Scan0, $pixels, 0, $bytes)
        [System.Runtime.InteropServices.Marshal]::Copy($maskData.Scan0, $maskPixels, 0, $maskPixels.Length)
        for ($index = 0; $index -lt $bytes; $index += 4) {
            # BGRA: multiply the source alpha by the mask alpha.
            $alpha = [int]$pixels[$index + 3] * [int]$maskPixels[$index + 3] / 255
            $pixels[$index + 3] = [byte]$alpha
        }

        [System.Runtime.InteropServices.Marshal]::Copy($pixels, 0, $imageData.Scan0, $bytes)
    }
    finally {
        $Image.UnlockBits($imageData)
        $Mask.UnlockBits($maskData)
    }
}

$resolvedSource = [System.IO.Path]::GetFullPath($Source)
if (-not (Test-Path $resolvedSource)) {
    throw "Brand sheet not found: $resolvedSource"
}

$sheet = [System.Drawing.Bitmap]::FromFile($resolvedSource)
$master = [System.Drawing.Bitmap]::new(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$mask = $null
try {
    $graphics = [System.Drawing.Graphics]::FromImage($master)
    try {
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $sourceRect = [System.Drawing.Rectangle]::new($CropX, $CropY, $CropSize, $CropSize)
        $destinationRect = [System.Drawing.Rectangle]::new(0, 0, 256, 256)
        $graphics.DrawImage($sheet, $destinationRect, $sourceRect, [System.Drawing.GraphicsUnit]::Pixel)
    }
    finally {
        $graphics.Dispose()
    }

    $mask = Get-AlphaMask -Size 256 -Radius (256 * 0.22)
    Apply-Mask -Image $master -Mask $mask

    $resolvedPreview = [System.IO.Path]::GetFullPath($PreviewPath)
    [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($resolvedPreview)) | Out-Null
    $master.Save($resolvedPreview, [System.Drawing.Imaging.ImageFormat]::Png)

    $sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
    $images = [System.Collections.Generic.List[byte[]]]::new()
    foreach ($size in $sizes) {
        $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $scaled = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $scaled.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $scaled.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $scaled.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
                $scaled.Clear([System.Drawing.Color]::Transparent)
                $scaled.DrawImage($master, [System.Drawing.Rectangle]::new(0, 0, $size, $size))
            }
            finally {
                $scaled.Dispose()
            }

            $stream = [System.IO.MemoryStream]::new()
            try {
                $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
                $images.Add($stream.ToArray())
            }
            finally {
                $stream.Dispose()
            }
        }
        finally {
            $bitmap.Dispose()
        }
    }
}
finally {
    if ($null -ne $mask) {
        $mask.Dispose()
    }

    $master.Dispose()
    $sheet.Dispose()
}

$resolvedOutput = [System.IO.Path]::GetFullPath($OutputPath)
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($resolvedOutput)) | Out-Null

$output = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($output)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)

    $offset = 6 + (16 * $images.Count)
    for ($index = 0; $index -lt $images.Count; $index++) {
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
Write-Output "Wrote $resolvedPreview"
