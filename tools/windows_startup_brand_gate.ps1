# Independently compare the real native startup mark with the canonical source.
# The coordinates implement the documented 43-DIP centered studio mark; the
# input is the actual composited screen capture, not a self-reported draw call.
function Get-MlvStartupStudioMarkRect {
    param([int]$Width,[int]$Height,[int]$Dpi)
    if($Dpi -lt 72 -or $Dpi -gt 384 -or $Width -lt 300 -or $Height -lt 200){throw 'Invalid startup studio mark geometry.'}
    $unit=[Math]::Min($Dpi/96.0,[Math]::Min($Width/310.0,$Height/245.0))
    $side=43*$unit
    $cx=[Math]::Truncate($Width/2.0)
    $top=[Math]::Truncate(($Height-226*$unit)/2.0)
    return [System.Drawing.RectangleF]::new([single]($cx-$side/2),[single]($top+161*$unit),[single]$side,[single]$side)
}
function Assert-MlvStartupStudioMark {
    param([System.Drawing.Bitmap]$Capture,[string]$ReferencePath,[int]$Dpi)
    $rect=Get-MlvStartupStudioMarkRect -Width $Capture.Width -Height $Capture.Height -Dpi $Dpi
    $reference=[System.Drawing.Image]::FromFile($ReferencePath,$false)
    $expected=[System.Drawing.Bitmap]::new($Capture.Width,$Capture.Height)
    $g=[System.Drawing.Graphics]::FromImage($expected)
    try {
        $g.Clear([System.Drawing.Color]::FromArgb(5,8,22))
        $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.DrawImage($reference,$rect)
        $count=0;$bad=0;$absolute=0L;$foreground=0;$lost=0
        for($y=[int][Math]::Floor($rect.Top);$y -lt [Math]::Ceiling($rect.Bottom);$y++){
            for($x=[int][Math]::Floor($rect.Left);$x -lt [Math]::Ceiling($rect.Right);$x++){
                $want=$expected.GetPixel($x,$y);$seen=$Capture.GetPixel($x,$y)
                $dr=[Math]::Abs([int]$want.R-[int]$seen.R)
                $dg=[Math]::Abs([int]$want.G-[int]$seen.G)
                $db=[Math]::Abs([int]$want.B-[int]$seen.B)
                $delta=[Math]::Max($dr,[Math]::Max($dg,$db))
                $count++;$absolute+=$dr+$dg+$db
                if($delta -gt 40){$bad++}
                if([Math]::Max([Math]::Abs([int]$want.R-5),[Math]::Max([Math]::Abs([int]$want.G-8),[Math]::Abs([int]$want.B-22))) -gt 60){
                    $foreground++
                    if($delta -gt 60){$lost++}
                }
            }
        }
        if($count -lt 400 -or $foreground -lt 100 -or $bad/$count -gt .12 -or $absolute/($count*3) -gt 12 -or $lost/$foreground -gt .15){
            throw "Studio mark differs from official image: pixels=$count bad=$bad foreground=$foreground lost=$lost mean=$($absolute/($count*3))"
        }
    } finally {$g.Dispose();$expected.Dispose();$reference.Dispose()}
}
