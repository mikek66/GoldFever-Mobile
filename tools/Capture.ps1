# Captures the phone's screen into out\<name>.png and writes a small JPEG copy for review.
#
#   pwsh -File tools\Capture.ps1 -Name shelter
#   pwsh -File tools\Capture.ps1 -Name deep -Serial R5CX14W8L3V -Width 1400
param(
    [Parameter(Mandatory = $true)][string]$Name,
    [string]$Serial = "",
    [int]$Width = 1400
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out"
New-Item -ItemType Directory -Force -Path $out | Out-Null

$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { Join-Path $env:LOCALAPPDATA "Android\Sdk" }
$adb = Join-Path $sdk "platform-tools\adb.exe"

$args = @()
if ($Serial) { $args += @("-s", $Serial) }
$args += @("exec-out", "screencap", "-p")

$png = Join-Path $out "$Name.png"
& $adb @args > $png
if (-not (Test-Path $png) -or (Get-Item $png).Length -lt 100) { throw "screencap failed" }

Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Image]::FromFile($png)
$h = [int]($src.Height * $Width / $src.Width)
$bmp = New-Object System.Drawing.Bitmap -ArgumentList $Width, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.DrawImage($src, 0, 0, $Width, $h)
$g.Dispose()

$jpg = Join-Path $out "$Name.jpg"
$bmp.Save($jpg, [System.Drawing.Imaging.ImageFormat]::Jpeg)
$bmp.Dispose()
$src.Dispose()

"captured {0} -> {1} ({2}x{3}, {4} kB)" -f $png, $jpg, $src.Width, $src.Height, [int]((Get-Item $jpg).Length / 1kB)
