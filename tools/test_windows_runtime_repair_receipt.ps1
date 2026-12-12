$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'windows_runtime_repair_receipt.ps1')
$root=Join-Path ([IO.Path]::GetTempPath()) ('mlv-repair-receipt-test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $root | Out-Null
try{
    $frames=Join-Path $root 'frames.json'
    [IO.File]::WriteAllText($frames,'{"synthetic":true}')
    $proof=[ordered]@{}
    foreach($key in $MlvRuntimeRepairFlags){$proof[$key]=$true}
    $receipt=New-MlvRuntimeRepairReceipt $proof $frames
    $serialized=$receipt|ConvertTo-Json -Depth 4 -Compress
    $roundtrip=$serialized|ConvertFrom-Json -AsHashtable
    Assert-MlvRuntimeRepairReceipt $roundtrip $frames
    $script:count=0
    function Reject-Receipt($candidate){
        try{Assert-MlvRuntimeRepairReceipt $candidate $frames}
        catch{$script:count++;return}
        throw 'Invalid runtime repair receipt accepted.'
    }
    foreach($key in $MlvRuntimeRepairFlags){
        foreach($bad in @($null,$false,1,'true')){
            $invalid=$serialized|ConvertFrom-Json -AsHashtable
            $invalid[$key]=$bad
            Reject-Receipt $invalid
        }
        $invalid=$serialized|ConvertFrom-Json -AsHashtable
        [void]$invalid.Remove($key)
        Reject-Receipt $invalid
    }
    $invalid=$serialized|ConvertFrom-Json -AsHashtable
    $invalid['frames_sha256']='a'*64;Reject-Receipt $invalid
    $invalid=$serialized|ConvertFrom-Json -AsHashtable
    $invalid['status']='FAIL';Reject-Receipt $invalid
    [IO.File]::AppendAllText($frames,'changed');Reject-Receipt $roundtrip
    if($script:count -ne 38){throw "Incomplete negative fixtures: $script:count"}
    Write-Host "RUNTIME_REPAIR_RECEIPT_PASS: valid JSON and $script:count invalid receipts rejected."
}finally{Remove-Item -LiteralPath $root -Recurse -Force}
