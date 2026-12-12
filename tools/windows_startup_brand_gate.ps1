# Pixel verification of the actual composited native startup, independently
# derived from the approved two-mark layout and the separate official assets.
function Get-MlvStartupBrandRects {
    param([int]$Width,[int]$Height,[int]$Dpi)
    if($Dpi -lt 72 -or $Dpi -gt 384 -or $Width -lt 300 -or $Height -lt 200){throw 'Invalid startup brand geometry.'}
    $u=[Math]::Min($Dpi/96.0,[Math]::Min($Width/400.0,$Height/240.0))
    $cx=$Width/2.0;$top=($Height-218*$u)/2.0;$cy=$top+80*$u
    $side=[Math]::Max(1,[Math]::Truncate(160*$u));$lab=144*$u
    $p=[System.Drawing.Rectangle]::new([int][Math]::Truncate($cx-92*$u-$side/2),[int][Math]::Truncate($cy-$side/2),[int]$side,[int]$side)
    $l=[System.Drawing.RectangleF]::new([single]($cx+100*$u-$lab/2),[single]($cy-$lab/2),[single]$lab,[single]$lab)
    if($p.Width -lt 100 -or $l.Width -lt 90 -or $p.Right -ge $l.Left -or
       [Math]::Abs(($p.Top+$p.Height/2)-($l.Top+$l.Height/2)) -gt 2 -or
       $p.Left -lt 0 -or $p.Top -lt 0 -or $l.Right -gt $Width -or $l.Bottom -gt $Height){
        throw 'Startup logos must be large, aligned, distinct and fully visible.'
    }
    return @{Product=$p;Studio=$l}
}
function Assert-MlvStartupBrandRegion {
    param([System.Drawing.Bitmap]$Capture,[System.Drawing.Bitmap]$Expected,$Rect,[string]$Name)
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
    if($count -lt 400 -or $foreground -lt 100 -or $bad/$count -gt .12 -or $absolute/($count*3) -gt 12 -or $lost/$foreground -gt .15){
        throw "$Name mark differs from official image: pixels=$count bad=$bad foreground=$foreground lost=$lost mean=$($absolute/($count*3))"
    }
}
function Assert-MlvStartupStudioMark {
    param([System.Drawing.Bitmap]$Capture,[string]$ReferencePath,[int]$Dpi,[string]$ProductIconPath)
    $rect=Get-MlvStartupBrandRects -Width $Capture.Width -Height $Capture.Height -Dpi $Dpi
    $reference=[System.Drawing.Image]::FromFile($ReferencePath,$false)
    $icon=$null;$expected=$null;$g=$null
    try {
        if($reference.Width -ne $reference.Height){throw 'Canonical studio mark must be square.'}
        $icon=[System.Drawing.Icon]::new((Resolve-Path -LiteralPath $ProductIconPath).Path,256,256)
        $expected=[System.Drawing.Bitmap]::new($Capture.Width,$Capture.Height)
        $g=[System.Drawing.Graphics]::FromImage($expected)
        $g.Clear([System.Drawing.Color]::FromArgb(5,8,22))
        $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.DrawIcon($icon,$rect.Product)
        $g.DrawImage($reference,$rect.Studio)
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.Product -Name 'Product'
        Assert-MlvStartupBrandRegion -Capture $Capture -Expected $expected -Rect $rect.Studio -Name 'Studio'
    } finally {
        if($g){$g.Dispose()};if($expected){$expected.Dispose()};if($icon){$icon.Dispose()};$reference.Dispose()
    }
}
