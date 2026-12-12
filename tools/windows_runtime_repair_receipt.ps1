# Strict JSON evidence contract shared by the producer and its phase reload.
$MlvRuntimeRepairFlags=@('same_length_corruption','missing_focus_script','exact_index_restored',
    'exact_focus_restored','damaged_generation_retained','existing_profile_directory_retained','synthetic_backup_preserved')
function Assert-MlvRuntimeRepairReceipt([System.Collections.IDictionary]$Receipt,[string]$FramesPath){
    if($null -eq $Receipt -or $Receipt.Count -ne ($MlvRuntimeRepairFlags.Count+2) -or $Receipt['status'] -cne 'PASS'){
        throw 'Invalid runtime repair receipt shape.'
    }
    foreach($flag in $MlvRuntimeRepairFlags){
        $value=$Receipt[$flag]
        if($value -isnot [bool] -or -not $value){throw "Invalid runtime repair flag: $flag"}
    }
    $digest=$Receipt['frames_sha256']
    if($digest -isnot [string] -or $digest -cnotmatch '^[a-f0-9]{64}$' -or
        -not(Test-Path -LiteralPath $FramesPath -PathType Leaf) -or
        (Get-FileHash -LiteralPath $FramesPath -Algorithm SHA256).Hash.ToLowerInvariant() -cne $digest){
        throw 'Invalid runtime repair startup frame digest.'
    }
}
function New-MlvRuntimeRepairReceipt([System.Collections.IDictionary]$Proof,[string]$FramesPath){
    if($Proof.Count -ne $MlvRuntimeRepairFlags.Count){throw 'Invalid repair proof inventory.'}
    $receipt=[ordered]@{status='PASS'}
    foreach($flag in $MlvRuntimeRepairFlags){$receipt[$flag]=$Proof[$flag]}
    $receipt['frames_sha256']=(Get-FileHash -LiteralPath $FramesPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Assert-MlvRuntimeRepairReceipt $receipt $FramesPath
    $roundtrip=$receipt | ConvertTo-Json -Depth 4 -Compress | ConvertFrom-Json -AsHashtable
    Assert-MlvRuntimeRepairReceipt $roundtrip $FramesPath
    return $receipt
}
