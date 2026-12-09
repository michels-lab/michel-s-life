# Pure startup evidence verdict shared by actual hosted screen sampling and
# synthetic regression tests. Does not access the screen, process or profile.
function Test-StartupContentTail {
    param([AllowEmptyCollection()][System.Collections.IList]$Frames)
    if($Frames.Count -lt 3){return $false}
    for($i=$Frames.Count-3;$i -lt $Frames.Count;$i++){
        if($Frames[$i].kind -ne "content"){return $false}
    }
    return $true
}

function Get-StartupFrameVerdict {
    param([AllowEmptyCollection()][System.Collections.IList]$Frames)
    $white=0;$black=0;$content=0;$maxGap=0;$ordered=$true
    for($i=0;$i -lt $Frames.Count;$i++){
        switch($Frames[$i].kind){
            "white" {$white++}
            "black" {$black++}
            "content" {$content++}
            "cover" {}
            default {$ordered=$false}
        }
        if($i -gt 0){
            $gap=$Frames[$i].ms-$Frames[$i-1].ms
            if($gap -le 0){$ordered=$false}
            $maxGap=[Math]::Max($maxGap,$gap)
        }
    }
    # Keep independent distributor's 12-sample / 3-content / 1500ms
    # requirements; additionally reject a final tail still on the cover.
    $coverage=$Frames.Count -ge 12 -and $Frames.Count -le 2000 -and
        $content -ge 3 -and $maxGap -le 1500 -and $ordered -and
        (Test-StartupContentTail -Frames $Frames)
    return @{white_count=$white;black_count=$black;content_count=$content;
        max_gap_ms=$maxGap;coverage_ok=$coverage;clean=($coverage -and $white -eq 0 -and $black -eq 0)}
}
