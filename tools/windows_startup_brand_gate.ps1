# Independently compose the native ambient background in the expected frame.
function Draw-MlvStartupBackground {
    param([System.Drawing.Graphics]$Graphics,[int]$Width,[int]$Height)
    $rect=[System.Drawing.Rectangle]::new(0,0,$Width,$Height)
    $gradient=[System.Drawing.Drawing2D.LinearGradientBrush]::new($rect,[System.Drawing.Color]::FromArgb(15,7,36),[System.Drawing.Color]::FromArgb(5,8,22),[single]90)
    try {$Graphics.FillRectangle($gradient,$rect)} finally {$gradient.Dispose()}
    $halos=@(
        @{bounds=[System.Drawing.RectangleF]::new([single](-$Width*.15),[single](-$Height*.32),[single]($Width*1.3),[single]($Height*1.25));center=[System.Drawing.Color]::FromArgb(104,78,38,127)},
        @{bounds=[System.Drawing.RectangleF]::new([single]($Width*.20),[single]($Height*.18),[single]($Width*.60),[single]($Height*.76));center=[System.Drawing.Color]::FromArgb(54,100,65,130)}
    )
    foreach($entry in $halos){
        $shape=[System.Drawing.Drawing2D.GraphicsPath]::new()
        $brush=$null
        try {
            $shape.AddEllipse($entry.bounds)
            $brush=[System.Drawing.Drawing2D.PathGradientBrush]::new($shape)
            $brush.CenterColor=$entry.center
            $brush.SurroundColors=[System.Drawing.Color[]]@([System.Drawing.Color]::FromArgb(0,$entry.center.R,$entry.center.G,$entry.center.B))
            $Graphics.FillPath($brush,$shape)
        } finally {if($brush){$brush.Dispose()};$shape.Dispose()}
    }
}
function Assert-MlvStartupAmbientBackground {
    param([System.Drawing.Bitmap]$Capture,[System.Drawing.Bitmap]$Expected)
    # Edge strips are independent of the centered marks and localized text.
    $samples=@()
    foreach($yf in @(.07,.25,.48,.75,.94)){
        foreach($xf in @(.04,.96)){
            $x=[int][Math]::Floor($Capture.Width*$xf);$y=[int][Math]::Floor($Capture.Height*$yf)
            $want=$Expected.GetPixel($x,$y);$got=$Capture.GetPixel($x,$y)
            $delta=[Math]::Max([Math]::Abs([int]$want.R-[int]$got.R),[Math]::Max([Math]::Abs([int]$want.G-[int]$got.G),[Math]::Abs([int]$want.B-[int]$got.B)))
            if($delta -gt 7){throw "Startup ambient background differs at $x,$y"}
            $samples+=([int]$got.B)
        }
    }
    $range=($samples|Measure-Object -Maximum -Minimum)
    if($range.Maximum-$range.Minimum -lt 8){throw 'Startup ambient background is flat'}
}
# Pixel verification of the actual composited native startup, independently
# derived from the approved two-mark layout and the separate official assets.
function Get-MlvStartupBrandRects {
    param([int]$Width,[int]$Height,[int]$Dpi)
    if($Dpi -lt 72 -or $Dpi -gt 384 -or $Width -lt 300 -or $Height -lt 200){throw 'Invalid startup brand geometry.'}
    $u=[Math]::Min($Dpi/96.0,[Math]::Min($Width/400.0,$Height/240.0))
    $cx=$Width/2.0;$top=($Height-218*$u)/2.0;$cy=$top+80*$u
    $side=[Math]::Max(1,[Math]::Truncate(160*$u));$lab=$side
    $p=[System.Drawing.Rectangle]::new([int][Math]::Truncate($cx-96*$u-$side/2),[int][Math]::Truncate($cy-$side/2),[int]$side,[int]$side)
    $l=[System.Drawing.RectangleF]::new([single][Math]::Truncate($cx+96*$u-$lab/2),[single][Math]::Truncate($cy-$lab/2),[single]$lab,[single]$lab)
    if($p.Width -lt 100 -or $l.Width -ne $p.Width -or $p.Right -ge $l.Left -or
       [Math]::Abs(($p.Top+$p.Height/2)-($l.Top+$l.Height/2)) -gt 2 -or
       $p.Left -lt 0 -or $p.Top -lt 0 -or $l.Right -gt $Width -or $l.Bottom -gt $Height){
        throw 'Startup logos must be large, aligned, distinct and fully visible.'
    }
    $label1=[System.Drawing.RectangleF]::new([single]($cx-188*$u),[single]($top+171*$u),[single](184*$u),[single](31*$u))
    $label2=[System.Drawing.RectangleF]::new([single]($cx+4*$u),[single]($top+171*$u),[single](184*$u),[single](31*$u))
    $credit=[System.Drawing.RectangleF]::new([single]($cx+4*$u),[single]($top+202*$u),[single](184*$u),[single](22*$u))
    return @{Product=$p;Studio=$l;ProductLabel=$label1;StudioLabel=$label2;Credit=$credit;Unit=$u}
}
function Assert-MlvStartupBrandRegion {
    param([System.Drawing.Bitmap]$Capture,[System.Drawing.Bitmap]$Expected,$Rect,[string]$Name,[int]$MinForeground=100,[double]$MaxMean=12,[double]$MaxBad=.12,[double]$MaxLost=.15)
    $count=0;$bad=0;$absolute=0L;$foreground=0;$lost=0
    for($y=[int][Math]::Floor($Rect.Top);$y -lt [Math]::Ceiling($Rect.Bottom);$y++){
        for($x=[int][Math]::Floor($Rect.Left);$x -lt [Math]::Ceiling($Rect.Right);$x++){
            $want=$Expected.GetPixel($x,$y);$seen=$Capture.GetPixel($x,$y)
            $dr=[Math]::Abs([int]$want.R-[int]$seen.R)
            $dg=[Math]::Abs([int]$want.G-[int]$seen.G)
            $db=[Math]::Abs([int]$want.B-[int]$seen.B)
            $delta=[Math]::Max($dr,[Math]::Max($dg,$db))
            $count++;$absolute+=$dr+$dg+$db
            if($delta -gt 40){$bad++}
            if([Math]::Max([Math]::Abs([int]$want.R-5),[Math]::Max([Math]::Abs([int]$want.G-8),[Math]::Abs([int]$want.B-22))) -gt 60){
                $foreground++;if($delta -gt 60){$lost++}
            }
        }
    }
    if($count -lt 400 -or $foreground -lt $MinForeground -or $bad/$count -gt $MaxBad -or $absolute/($count*3) -gt $MaxMean -or $lost/$foreground -gt $MaxLost){
        throw "$Name mark differs from official image: pixels=$count bad=$bad foreground=$foreground lost=$lost mean=$($absolute/($count*3))"
    }
}
function Draw-MlvStartupLabels {
    param([System.Drawing.Graphics]$Graphics,$Rect,[ValidateSet('en','es')][string]$Language)
    $Graphics.TextRenderingHint=[System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $title=[System.Drawing.Font]::new('Segoe UI',[single](20*$Rect.Unit),[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
    $credit=[System.Drawing.Font]::new('Segoe UI',[single](17*$Rect.Unit),[System.Drawing.FontStyle]::Regular,[System.Drawing.GraphicsUnit]::Pixel)
    $foreground=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(239,245,255))
    $muted=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(192,204,227))
    $center=[System.Drawing.StringFormat]::new()
    $center.Alignment=[System.Drawing.StringAlignment]::Center;$center.LineAlignment=[System.Drawing.StringAlignment]::Center
    try{
        $Graphics.DrawString(('Michel'+[char]0x2019+'s Life'),$title,$foreground,$Rect.ProductLabel,$center)
        $Graphics.DrawString(('Michel'+[char]0x2019+'s Lab'),$title,$foreground,$Rect.StudioLabel,$center)
        $text=if($Language -eq 'es'){'Desarrollado por'}else{'Developed by'}
        $Graphics.DrawString($text,$credit,$muted,$Rect.Credit,$center)
    }finally{$center.Dispose();$muted.Dispose();$foreground.Dispose();$credit.Dispose();$title.Dispose()}
}
function Assert-MlvStartupStudioMark {
    param([System.Drawing.Bitmap]$Capture,[string]$ReferencePath,[int]$Dpi,[string]$ProductMarkPath,[ValidateSet("en","es")][string]$Language)
    $rect=Get-MlvStartupBrandRects -Width $Capture.Width -Height $Capture.Height -Dpi $Dpi
    $reference=[System.Drawing.Image]::FromFile($ReferencePath,$false)
    $product=$null;$expected=$null;$g=$null
    try {
        if($reference.Width -ne $reference.Height){throw 'Canonical studio mark must be square.'}
        $product=[System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $ProductMarkPath).Path,$false)
        if($product.Width -lt 1024 -or $product.Width -ne $product.Height){throw 'Startup product reference must be square and at least 1024 pixels.'}
        $expected=[System.Drawing.Bitmap]::new($Capture.Width,$Capture.Height)
        $g=[System.Drawing.Graphics]::FromImage($expected)
        Draw-MlvStartupBackground -Graphics $g -Width $Capture.Width -Height $Capture.Height
        Assert-MlvStartupAmbientBackground -Capture $Capture -Expected $expected
        $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.DrawImage($product,$rect.Product)
        $g.DrawImage($reference,$rect.Studio)
        Draw-MlvStartupLabels -Graphics $g -Rect $rect -Language $Language
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.Product -Name 'Product' -MaxMean 1.5 -MaxBad .03 -MaxLost .06
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.Studio -Name 'Studio'
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.ProductLabel -Name 'Product label' -MinForeground 20
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.StudioLabel -Name 'Studio label' -MinForeground 20
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.Credit -Name 'Localized credit' -MinForeground 15
    } finally {
        if($g){$g.Dispose()};if($expected){$expected.Dispose()};if($product){$product.Dispose()};$reference.Dispose()
    }
}
