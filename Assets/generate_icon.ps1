param(
    [string]$LogoPng = "$PSScriptRoot\xrpc-logo.png",
    [string]$OutPath = "$PSScriptRoot\XRPC.ico"
)

Add-Type -AssemblyName System.Drawing

function New-XrpcLogoPng([string]$destPath) {
    $sz = 256
    $bmp = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    # Matte dark rounded base (#18181B) with #5865F2 accent ring
    $r = 48
    $d = $r * 2
    $bgPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $bgPath.AddArc(4, 4, $d, $d, 180, 90)
    $bgPath.AddArc($sz - 4 - $d, 4, $d, $d, 270, 90)
    $bgPath.AddArc($sz - 4 - $d, $sz - 4 - $d, $d, $d, 0, 90)
    $bgPath.AddArc(4, $sz - 4 - $d, $d, $d, 90, 90)
    $bgPath.CloseFigure()

    $bgBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml("#18181B"))
    $g.FillPath($bgBrush, $bgPath)
    $bgBrush.Dispose()

    $ringPen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml("#5865F2")), 8
    $g.DrawPath($ringPen, $bgPath)
    $ringPen.Dispose()
    $bgPath.Dispose()

    # Sleek Discord-blue X mark + green presence dot
    $xPen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml("#5865F2")), 24
    $xPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $xPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($xPen, 72, 72, 184, 184)
    $xPen.Dispose()

    $wPen = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml("#F4F4F5")), 24
    $wPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($wPen, 184, 72, 72, 184)
    $wPen.Dispose()

    # Online status dot bottom-right
    $dotBg = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml("#18181B"))
    $g.FillEllipse($dotBg, 166, 166, 62, 62)
    $dotBg.Dispose()

    $dotGrn = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml("#22C55E"))
    $g.FillEllipse($dotGrn, 176, 176, 42, 42)
    $dotGrn.Dispose()

    $dir = Split-Path -Parent $destPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $bmp.Save($destPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
}

if (-not (Test-Path $LogoPng)) {
    New-XrpcLogoPng $LogoPng
}

$srcImg = [System.Drawing.Image]::FromFile($LogoPng)

function New-RoundedIconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($srcImg, 0, 0, $size, $size)
    $g.Dispose()
    return $bmp
}

function ConvertTo-IcoDib([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    $bw.Write([uint32]40)
    $bw.Write([int32]$w)
    $bw.Write([int32]($h * 2))
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]0)
    $bw.Write([uint32]($w * $h * 4))
    $bw.Write([int32]0)
    $bw.Write([int32]0)
    $bw.Write([uint32]0)
    $bw.Write([uint32]0)

    for ($y = $h - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B)
            $bw.Write([byte]$c.G)
            $bw.Write([byte]$c.R)
            $bw.Write([byte]$c.A)
        }
    }

    $andStride = [int](([Math]::Floor(($w + 31) / 32)) * 4)
    $andMask = New-Object byte[] ($andStride * $h)
    $bw.Write($andMask)
    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Close()
    $ms.Dispose()
    return $bytes
}

$sizes = @(16, 24, 32, 48, 64, 256)
$entries = New-Object System.Collections.Generic.List[byte[]]

foreach ($s in $sizes) {
    $b = New-RoundedIconBitmap $s
    if ($s -ge 256) {
        $ms = New-Object System.IO.MemoryStream
        $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $entries.Add($ms.ToArray())
        $ms.Dispose()
    } else {
        $entries.Add((ConvertTo-IcoDib $b))
    }
    $b.Dispose()
}

$srcImg.Dispose()

$outDir = Split-Path -Parent $OutPath
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

$fs = [System.IO.File]::Open($OutPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($fs)

$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $entries[$i]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte)
    $bw.Write($dimByte)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($data in $entries) {
    $bw.Write($data)
}

$bw.Close()
$fs.Close()
Write-Output "Generated Windows-spec multi-res ICO (DIB + PNG): $OutPath"
