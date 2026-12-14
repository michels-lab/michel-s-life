param([Parameter(Mandatory=$true)][string]$ProductMarkPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
. (Join-Path $PSScriptRoot 'windows_startup_brand_gate.ps1')
$ref=Join-Path (Split-Path $PSScriptRoot -Parent) 'branding/michels_lab_mark.png'
$source=[System.Drawing.Image]::FromFile($ref,$false)
$product=[System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $ProductMarkPath).Path,$false)
$bg=[System.Drawing.Color]::FromArgb(5,8,22)
function Assert-Rejected($canvas,$dpi,$name){
    $rejected=$false
    try {Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi $dpi -ProductMarkPath $ProductMarkPath -Language en}
    catch {if($_.Exception.Message -notlike '*mark differs*'){throw};$rejected=$true}
    if(-not $rejected){throw "$name was accepted."}
}
try {
    # Synthetic drawing tests verify the gate, not the native runtime.
    foreach($case in @(@{w=1424;h=887;dpi=96},@{w=800;h=600;dpi=120},@{w=600;h=400;dpi=144},@{w=300;h=200;dpi=192})){
        $canvas=[System.Drawing.Bitmap]::new($case.w,$case.h);$g=[System.Drawing.Graphics]::FromImage($canvas)
        try {
            $rect=Get-MlvStartupBrandRects -Width $case.w -Height $case.h -Dpi $case.dpi
            Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height
            $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.DrawImage($product,$rect.Product);$g.DrawImage($source,$rect.Studio)
            Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language en
            Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi $case.dpi -ProductMarkPath $ProductMarkPath -Language en
            Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,$rect.Product);$g.DrawImage($source,$rect.Studio)
            Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language es
            Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi $case.dpi -ProductMarkPath $ProductMarkPath -Language es
            Assert-Rejected $canvas $case.dpi 'Wrong installer language'
            $g.Clear($bg);$g.DrawImage($product,$rect.Product);$g.DrawImage($source,$rect.Studio)
            Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language en
            $flatRejected=$false
            try {Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi $case.dpi -ProductMarkPath $ProductMarkPath -Language en}
            catch {if($_.Exception.Message -notlike '*ambient background*'){throw};$flatRejected=$true}
            if(-not $flatRejected){throw 'Old flat startup with otherwise correct branding was accepted.'}
            Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($source,$rect.Studio)
            Assert-Rejected $canvas $case.dpi 'Missing product'
            Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,$rect.Product)
            Assert-Rejected $canvas $case.dpi 'Missing studio'
        } finally {$g.Dispose();$canvas.Dispose()}
    }
    $canvas=[System.Drawing.Bitmap]::new(1424,887);$g=[System.Drawing.Graphics]::FromImage($canvas)
    try {
        Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,[System.Drawing.Rectangle]::new(668,330,88,88))
        $g.DrawImage($source,[System.Drawing.RectangleF]::new(690.5,491,43,43))
        Assert-Rejected $canvas 96 'Old small vertical layout'
        $rect=Get-MlvStartupBrandRects -Width 1424 -Height 887 -Dpi 96
        Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,$rect.Product)
        $g.DrawImage($source,[System.Drawing.RectangleF]::new($rect.Studio.X+8,$rect.Studio.Y+8,144,144))
        Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language en
        Assert-Rejected $canvas 96 'Old unequal 160/144 layout'
        Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,$rect.Product)
        # A low-resolution shell-icon-like thumbnail must not pass the independent sharpness gate.
        $small=[System.Drawing.Bitmap]::new(32,32)
        $sg=[System.Drawing.Graphics]::FromImage($small)
        try{
            $sg.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $sg.DrawImage($product,[System.Drawing.Rectangle]::new(0,0,32,32))
            Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height
            $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
            $g.DrawImage($small,$rect.Product)
            $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.DrawImage($source,$rect.Studio)
            Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language en
            Assert-Rejected $canvas 96 'Pixelated enlarged product thumbnail'
        }finally{$sg.Dispose();$small.Dispose()}
        Draw-MlvStartupBackground -Graphics $g -Width $canvas.Width -Height $canvas.Height;$g.DrawImage($product,$rect.Product)
        # Actual released 48x48 damaged studio mark crop from v3.0.238 installed CI artifact 16570560825.
        $bytes=[Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAADAAAAAwCAIAAADYYG7QAAADm0lEQVR4nO2YX2gcRRzHvzO7d7ebu72ksWlTk8Zi41W0xFoNipYUY1WqVLAiIvifQvzXIlpEfbaKKNpGJVhRfAn2yVL1wYdGFBFTa0oIbUy0uVySpmmu593emdvbvZ2d8eGCFzeJS65qCt3P0w6zv9982Pnt7OyQgLIKFxN0uQXc+EJe+EJe+EJeXCJCRKo4VHa1JSoLCM6dytLVtrXfu7tDr2uYOnl2tOu95Knvl5qBuD4dmlrNhF0wjQpsVt+2reeLbkNGx0mMjaB1kg++dd/Eud4lJXFPmSCiAhUAIPTuV/aaMj4ZNYd7zelDRuIIvaXxmaWm+ddqiKjhqTVrO+KiuxfZ44IM2Y1xtEiNyyYE04iPTvedIeljAgNs/Xm6N4aIOrxsQoI70/vfrQ8hXKNer0SeWqtVRzMH+vcvNY+7qCNVUYezyooaQGTT7XVbH2n5Y4XcP9xz6kPdGvnPhW5o2/rYww+GlGB8bKrznQOFTMp1w2Wr6h0lbM5kzbS7a3Xzht3Pdaysjep6ruuDg2PDQ/Pzu9ehfyYQCu974+32zU2lZtO11zy78/5yLqWq89OPb9py6/ER8NOhwcOfv//V0+Verab78GdtzQ2lphJZ8/yTD80fwl1DXHAu+GJCGza2JMbPn55MGbadzhm7tm+589HH/+qtX7d+2/b2REo60T/x7c9DP4z0zY198fXX2pobUvqM5Tj9v50tFIRWs8Du2f2EHIc5nC0mtLn15rSuf/1dbuddN2ZmbA765r5Xj33Tkz0zAUAIPqnjp4HswT07QNJzA1vv2fHyrgfGp3Om7eh568ujJ7RINHZ1S1/vUdcQ5RrqeumQqoQhhIDgfOHl8fLGK6hEC6a9slYjhACo1qp+HR3PJJMAQoradFUsm7WTiUEQZ+4XbV0sVhetyuUtSqhZtPVsPhpRc7lc5vckgIAcSGWSL3Q+8TehHz+Ka+GwzUoqZEGhYtEUnBMCxhwAAhBcqKoqyQEAgjsFIy/LNKiEXRmKVqFYtCklAqCEyLLEOZflgCQHAYSCmEyeu2PPdZg7ZYaZp1Rijr3YfJURgDRrTSRiMRPMnO2SCYNg5sz8IBogpRABYXMGwGEWmAWAOYppzb7Xl8h+6ALwhbzwhbzwhbzwhbzwhbzwhbzwhbzwhbzwhbwob/JrtFotLDOm/P8SwSCMworSdfk3aOOVmyiVhaj0wOoCoIQUWfGXxADmHzYsOxddDf0JiPxs7ufiEkgAAAAASUVORK5CYII=')
        $stream=[IO.MemoryStream]::new($bytes);$broken=[System.Drawing.Image]::FromStream($stream)
        try {$g.DrawImage($broken,$rect.Studio)} finally {$broken.Dispose();$stream.Dispose()}
        Assert-Rejected $canvas 96 'Actual released purple-block fixture'
    } finally {$g.Dispose();$canvas.Dispose()}
    Write-Host 'PASS: four DPI/size combinations in both languages and wrong language, unequal, missing, old vertical and corrupt negatives.'
} finally {$product.Dispose();$source.Dispose()}
