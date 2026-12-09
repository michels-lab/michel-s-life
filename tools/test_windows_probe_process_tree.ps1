$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP){throw 'Disposable hosted CI required.'}
if($PSVersionTable.PSEdition -ne 'Desktop' -or $PSVersionTable.PSVersion.Major -ne 5){throw 'Run this regression in Windows PowerShell 5.1, like the installed probe.'}
. (Join-Path $PSScriptRoot 'windows_probe_process_tree.ps1')
function Assert-Rejected([scriptblock]$Action,[string]$Expected){
    $rejected=$false
    try{& $Action | Out-Null}catch{if($_.Exception.Message -notlike "*$Expected*"){throw};$rejected=$true}
    if(-not $rejected){throw "Expected rejection: $Expected"}
}
$fixture=Join-Path $env:RUNNER_TEMP ('mlv-tree-fixture-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture -ErrorAction Stop | Out-Null
$marker=Join-Path $fixture 'child.txt'
$previousMarker=$env:MLV_QA_TREE_MARKER
$env:MLV_QA_TREE_MARKER=$marker
$parent=$null;$child=$null
$hostExe=Join-Path $PSHOME 'powershell.exe'
try{
    $parentCode=@'
$ErrorActionPreference='Stop'
$childCode=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes('Start-Sleep -Seconds 120'))
$child=Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') -ArgumentList @('-NoProfile','-NonInteractive','-EncodedCommand',$childCode) -WindowStyle Hidden -PassThru
[IO.File]::WriteAllText($env:MLV_QA_TREE_MARKER,[string]$child.Id)
Start-Sleep -Seconds 120
'@
    $encoded=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($parentCode))
    $parent=Start-Process -FilePath $hostExe -ArgumentList @('-NoProfile','-NonInteractive','-EncodedCommand',$encoded) -WindowStyle Hidden -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(30)
    while($true){
        if($parent.HasExited -or [DateTime]::UtcNow -ge $deadline){throw 'Synthetic parent did not start its child.'}
        if(Test-Path -LiteralPath $marker){
            $value=Get-Content -LiteralPath $marker -Raw
            if($value -match '^\d+$'){break}
        }
        Start-Sleep -Milliseconds 100
    }
    $child=[System.Diagnostics.Process]::GetProcessById([int]$value)
    $null=$child.Handle
    if($child.HasExited -or [IO.Path]::GetFullPath($child.MainModule.FileName) -ne [IO.Path]::GetFullPath($hostExe)){throw 'Synthetic child identity invalid.'}
    Assert-Rejected {Stop-MlvProbeProcessTree -Process $parent -ExpectedPid ($parent.Id+1) -ExpectedExe $hostExe} 'Synthetic process identity mismatch.'
    Assert-Rejected {Stop-MlvProbeProcessTree -Process $parent -ExpectedPid $parent.Id -ExpectedExe (Join-Path $fixture 'other.exe')} 'Synthetic process identity mismatch.'
    if($parent.HasExited -or $child.HasExited){throw 'Invalid identity terminated a fixture process.'}
    $proof=Stop-MlvProbeProcessTree -Process $parent -ExpectedPid $parent.Id -ExpectedExe $hostExe
    if($proof.pid -ne $parent.Id -or $proof.exit_code -eq 0 -or $proof.observed_descendants -lt 1 -or -not $child.WaitForExit(15000)){throw 'Actual parent-child termination unverified.'}
    Assert-Rejected {Stop-MlvProbeProcessTree -Process $parent -ExpectedPid $parent.Id -ExpectedExe $hostExe} 'Synthetic process identity mismatch.'
    Write-Host 'MLV_PROCESS_TREE_PASS: wrong PID, wrong path and exited process rejected; actual parent and child terminated in Windows PowerShell 5.1.'
}finally{
    if($null -ne $child){try{if(-not $child.HasExited){$child.Kill();$null=$child.WaitForExit(5000)}}finally{$child.Dispose()}}
    if($null -ne $parent){try{if(-not $parent.HasExited){$parent.Kill();$null=$parent.WaitForExit(5000)}}finally{$parent.Dispose()}}
    $env:MLV_QA_TREE_MARKER=$previousMarker
    Remove-Item -LiteralPath $fixture -Recurse -Force
}
