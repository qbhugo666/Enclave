param([string]$Name='*')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName PresentationCore,WindowsBase
foreach($file in Get-ChildItem -LiteralPath "$root\assets\icons\lucide" -Filter ($Name+'.svg')) {
    $name=$file.BaseName
    [xml]$svg=Get-Content (Join-Path $root "assets\icons\lucide\$name.svg") -Raw
    $visual=New-Object Windows.Media.DrawingVisual
    $drawing=$visual.RenderOpen()
    $drawing.PushTransform((New-Object Windows.Media.ScaleTransform(4,4)))
    $pen=New-Object Windows.Media.Pen([Windows.Media.Brushes]::White,[double]$svg.svg.GetAttribute("stroke-width"))
    $pen.StartLineCap=$pen.EndLineCap=[Windows.Media.PenLineCap]::Round
    $pen.LineJoin=[Windows.Media.PenLineJoin]::Round
    foreach($node in $svg.svg.ChildNodes) {
        if($node.LocalName -eq 'path'){$drawing.DrawGeometry($null,$pen,[Windows.Media.Geometry]::Parse($node.d))}
        elseif($node.LocalName -eq 'circle'){
            $fill=if($node.GetAttribute('fill') -eq 'currentColor'){[Windows.Media.Brushes]::White}
            $outline=if($node.GetAttribute('stroke') -ne 'none'){$pen}
            $drawing.DrawEllipse($fill,$outline,(New-Object Windows.Point([double]$node.cx,[double]$node.cy)),[double]$node.r,[double]$node.r)
        }
        elseif($node.LocalName -eq 'rect'){$radius=if($node.HasAttribute('rx')){[double]$node.rx}else{0};$drawing.DrawRoundedRectangle($null,$pen,(New-Object Windows.Rect([double]$node.x,[double]$node.y,[double]$node.width,[double]$node.height)),$radius,$radius)}
    }
    $drawing.Pop();$drawing.Close()
    $bitmap=New-Object Windows.Media.Imaging.RenderTargetBitmap(96,96,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $output=[IO.File]::Create((Join-Path $root "assets\icons\lucide\$name.png"))
    try {$encoder.Save($output)}finally{$output.Dispose()}
}
