param()

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$projectRoot = Split-Path -Parent $PSScriptRoot
$iconDirectory = Join-Path $projectRoot "extension\icons"
$appAssetDirectory = Join-Path $projectRoot "src\SurroundStudio.App\Assets"
New-Item -ItemType Directory -Path $iconDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $appAssetDirectory -Force | Out-Null

function New-SurroundIcon {
    param([int]$Size, [string]$OutputPath)

    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $background = $null
    $pen = $null
    $dotBrush = $null
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)

        $background = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 194, 104, 122))
        $margin = [float][Math]::Max(1, $Size * 0.035)
        $graphics.FillEllipse($background, $margin, $margin, $Size - 2 * $margin, $Size - 2 * $margin)

        $cream = [System.Drawing.Color]::FromArgb(255, 255, 247, 240)
        $pen = [System.Drawing.Pen]::new($cream, [float][Math]::Max(1.4, $Size * 0.075))
        $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $graphics.DrawBezier(
            $pen,
            [System.Drawing.PointF]::new($Size * 0.27, $Size * 0.32),
            [System.Drawing.PointF]::new($Size * 0.73, $Size * 0.30),
            [System.Drawing.PointF]::new($Size * 0.27, $Size * 0.70),
            [System.Drawing.PointF]::new($Size * 0.73, $Size * 0.68)
        )

        $dotRadius = [float][Math]::Max(1.0, $Size * 0.034)
        $dotBrush = [System.Drawing.SolidBrush]::new($cream)
        $points = @(
            [System.Drawing.PointF]::new($Size * 0.22, $Size * 0.23),
            [System.Drawing.PointF]::new($Size * 0.50, $Size * 0.16),
            [System.Drawing.PointF]::new($Size * 0.78, $Size * 0.23),
            [System.Drawing.PointF]::new($Size * 0.22, $Size * 0.77),
            [System.Drawing.PointF]::new($Size * 0.50, $Size * 0.84),
            [System.Drawing.PointF]::new($Size * 0.78, $Size * 0.77)
        )
        foreach ($point in $points) {
            $graphics.FillEllipse(
                $dotBrush,
                [float]($point.X - $dotRadius),
                [float]($point.Y - $dotRadius),
                [float]($dotRadius * 2),
                [float]($dotRadius * 2)
            )
        }

        $bitmap.Save($OutputPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        if ($null -ne $dotBrush) { $dotBrush.Dispose() }
        if ($null -ne $pen) { $pen.Dispose() }
        if ($null -ne $background) { $background.Dispose() }
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

foreach ($size in @(16, 32, 48, 128, 256)) {
    New-SurroundIcon -Size $size -OutputPath (Join-Path $iconDirectory "icon-$size.png")
}

$iconSizes = @(16, 32, 48, 128, 256)
$iconImages = @($iconSizes | ForEach-Object {
    [pscustomobject]@{
        Size = $_
        Bytes = [IO.File]::ReadAllBytes((Join-Path $iconDirectory "icon-$_.png"))
    }
})
$icoPath = Join-Path $appAssetDirectory "SurroundStudio.ico"
$stream = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($stream)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$iconImages.Count)

    $imageOffset = 6 + (16 * $iconImages.Count)
    foreach ($image in $iconImages) {
        $encodedSize = if ($image.Size -eq 256) { 0 } else { $image.Size }
        $writer.Write([byte]$encodedSize)
        $writer.Write([byte]$encodedSize)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$image.Bytes.Length)
        $writer.Write([uint32]$imageOffset)
        $imageOffset += $image.Bytes.Length
    }
    foreach ($image in $iconImages) {
        $writer.Write($image.Bytes)
    }
    [IO.File]::WriteAllBytes($icoPath, $stream.ToArray())
}
finally {
    $writer.Dispose()
    $stream.Dispose()
}

Write-Host "Brand assets generated." -ForegroundColor Green
