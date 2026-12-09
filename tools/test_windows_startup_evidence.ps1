$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot "StartupFrameEvidence.ps1")
function Make-Frames([string[]]$Kinds,[int]$Gap=75){
    $items=[Collections.Generic.List[object]]::new()
    for($i=0;$i -lt $Kinds.Count;$i++){
        $items.Add([pscustomobject]@{ms=($i+1)*$Gap;kind=$Kinds[$i];valid=96;distinct=1})
    }
    return ,$items
}
function Assert([bool]$Condition,[string]$Message){if(-not $Condition){throw $Message}}
# Actual false-green shape of exact main run 48197493996: 242 cover samples,
# zero content. It must fail; elapsed time or a later native probe is not proof.
$cover=Make-Frames -Kinds (@('cover')*242)
Assert (-not (Test-StartupContentTail -Frames $cover)) 'All-cover tail accepted.'
$v=Get-StartupFrameVerdict -Frames $cover
Assert (-not $v.coverage_ok -and -not $v.clean) 'All-cover evidence accepted.'
# Late real content beyond the old fixed 18-second observation is eligible,
# but only if coverage and absence of white/black remain true.
$late=Make-Frames -Kinds ((@('cover')*250)+@('content','content','content'))
Assert ($late[250].ms -gt 18000) 'Late fixture did not exceed the old timeout.'
$v=Get-StartupFrameVerdict -Frames $late
Assert ($v.coverage_ok -and $v.clean -and $v.content_count -eq 3) 'Late clean transition rejected.'
$back=Make-Frames -Kinds ((@('cover')*20)+@('content','content','content','cover'))
Assert (-not (Get-StartupFrameVerdict -Frames $back).coverage_ok) 'Return to cover accepted.'
foreach($kind in @('white','black')){
    $bad=Make-Frames -Kinds ((@('cover')*20)+@($kind,'content','content','content'))
    $v=Get-StartupFrameVerdict -Frames $bad
    Assert ($v.coverage_ok -and -not $v.clean) "A $kind flash was ignored."
}
$gap=Make-Frames -Kinds ((@('cover')*12)+@('content','content','content')) -Gap 1501
Assert (-not (Get-StartupFrameVerdict -Frames $gap).coverage_ok) 'Large observation gap accepted.'
$order=Make-Frames -Kinds ((@('cover')*12)+@('content','content','content'))
$order[8].ms=$order[7].ms
Assert (-not (Get-StartupFrameVerdict -Frames $order).coverage_ok) 'Duplicate sample time accepted.'
$short=Make-Frames -Kinds @('cover','content','content','content')
Assert (-not (Get-StartupFrameVerdict -Frames $short).coverage_ok) 'Insufficient coverage accepted.'
Write-Host 'PASS: eight startup evidence cases; old all-cover false green and late content, no relaxed flash thresholds.'
