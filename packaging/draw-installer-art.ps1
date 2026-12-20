param([Parameter(Mandatory=$true)][string]$OutputFile)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Split-Path $PSScriptRoot -Parent
$fonts=New-Object System.Drawing.Text.PrivateFontCollection
$fonts.AddFontFile((Join-Path $root 'assets\fonts\MiSans-Regular.ttf'))
$bitmap=New-Object System.Drawing.Bitmap(328,628,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
$graphics=[Drawing.Graphics]::FromImage($bitmap)
$brand=New-Object System.Drawing.Font($fonts.Families[0],44,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$english=New-Object System.Drawing.Font('Segoe UI',19,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$caption=New-Object System.Drawing.Font('Segoe UI',13,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
$white=New-Object System.Drawing.SolidBrush([Drawing.Color]::FromArgb(242,245,248))
$muted=New-Object System.Drawing.SolidBrush([Drawing.Color]::FromArgb(160,173,184))
$accent=New-Object System.Drawing.SolidBrush([Drawing.Color]::FromArgb(112,220,194))
$rule=New-Object System.Drawing.SolidBrush([Drawing.Color]::FromArgb(58,69,77))
try {
    $graphics.Clear([Drawing.Color]::FromArgb(25,29,36))
    $graphics.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $graphics.FillRectangle($accent,48,70,34,4)
    $graphics.DrawString('飞地',$brand,$white,40,117)
    $graphics.DrawString('ENCLAVE',$english,$muted,45,179)
    $graphics.FillRectangle($rule,48,526,232,1)
    $graphics.DrawString('WINDOWS  /  x64',$caption,$muted,43,548)
    $bitmap.Save($OutputFile,[Drawing.Imaging.ImageFormat]::Bmp)
} finally {
    $rule.Dispose();$accent.Dispose();$muted.Dispose();$white.Dispose()
    $caption.Dispose();$english.Dispose();$brand.Dispose();$graphics.Dispose();$bitmap.Dispose();$fonts.Dispose()
}
