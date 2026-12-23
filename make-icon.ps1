# Draws app.ico (used for the exe and the tray icon): a white "T" on a blue rounded square.
# Run:  powershell -ExecutionPolicy Bypass -File make-icon.ps1

Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 48, 64
$outFile = Join-Path $PSScriptRoot 'app.ico'

function New-IconBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.PixelOffsetMode = 'Half'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Rounded square background
    $g.SmoothingMode = 'AntiAlias'
    $d = 2 * [Math]::Max(2, [int][Math]::Round($s * 0.22))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($s - $d, 0, $d, $d, 270, 90)
    $path.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
    $path.AddArc(0, $s - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $blue = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 37, 99, 235))
    $g.FillPath($blue, $path)

    # The "T", built from two whole-pixel rectangles so it stays sharp at 16 px
    $g.SmoothingMode = 'None'
    $white = [System.Drawing.Brushes]::White
    $left = [int][Math]::Round($s * 0.25)
    $top = [int][Math]::Round($s * 0.27)
    $thick = [Math]::Max(2, [int][Math]::Round($s * 0.14))
    if ((($s - $thick) % 2) -ne 0) { $thick++ }          # keeps the stem centred
    $bottom = $s - [int][Math]::Round($s * 0.22)
    $g.FillRectangle($white, $left, $top, $s - 2 * $left, $thick)
    $g.FillRectangle($white, [int](($s - $thick) / 2), $top, $thick, $bottom - $top)

    $g.Dispose(); $path.Dispose(); $blue.Dispose()
    return $bmp
}

# One icon image: BITMAPINFOHEADER, 32-bit BGRA pixels (bottom row first), then an empty 1-bit mask.
function Get-IconImageBytes([System.Drawing.Bitmap]$bmp) {
    $s = $bmp.Width
    $rect = New-Object System.Drawing.Rectangle 0, 0, $s, $s
    $data = $bmp.LockBits($rect, 'ReadOnly', 'Format32bppArgb')
    $pixels = New-Object byte[] ($s * $s * 4)
    for ($y = 0; $y -lt $s; $y++) {
        $row = [IntPtr]::Add($data.Scan0, $y * $data.Stride)
        [System.Runtime.InteropServices.Marshal]::Copy($row, $pixels, ($s - 1 - $y) * $s * 4, $s * 4)
    }
    $bmp.UnlockBits($data)

    $maskSize = [int]([Math]::Floor(($s + 31) / 32) * 4) * $s
    $ms = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $ms
    $w.Write([int32]40); $w.Write([int32]$s); $w.Write([int32]($s * 2))
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int32]0)
    $w.Write([int32]($pixels.Length + $maskSize))
    $w.Write([int32]0); $w.Write([int32]0); $w.Write([int32]0); $w.Write([int32]0)
    $w.Write($pixels)
    $w.Write((New-Object byte[] $maskSize))
    $w.Flush()
    return , $ms.ToArray()
}

$images = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $images += , (Get-IconImageBytes $bmp)
    $bmp.Dispose()
}

$file = New-Object System.IO.MemoryStream
$out = New-Object System.IO.BinaryWriter $file
$out.Write([int16]0); $out.Write([int16]1); $out.Write([int16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $out.Write([byte]$sizes[$i]); $out.Write([byte]$sizes[$i]); $out.Write([byte]0); $out.Write([byte]0)
    $out.Write([int16]1); $out.Write([int16]32)
    $out.Write([int32]$images[$i].Length); $out.Write([int32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $out.Write($image) }
$out.Flush()
[System.IO.File]::WriteAllBytes($outFile, $file.ToArray())
Write-Host "Wrote $outFile"
