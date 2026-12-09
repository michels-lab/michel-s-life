# Windows PowerShell 5.1 and PowerShell 7 compatible; hosted synthetic probes only.
function Get-MlvProbeProcessTree {
    param([Parameter(Mandatory=$true)][int]$RootId)
    $rows=@(Get-CimInstance -ClassName Win32_Process -Property ProcessId,ParentProcessId,CreationDate -ErrorAction Stop)
    $root=@($rows | Where-Object { $_.ProcessId -eq $RootId })
    if($root.Count -ne 1 -or $null -eq $root[0].CreationDate){throw 'Synthetic process tree root not found.'}
    $queue=New-Object 'System.Collections.Generic.Queue[object]'
    $seen=@{}
    $queue.Enqueue($root[0])
    $seen[[string]$RootId]=$true
    while($queue.Count -gt 0){
        $parent=$queue.Dequeue()
        foreach($candidate in $rows){
            if($candidate.ParentProcessId -ne $parent.ProcessId -or $seen.ContainsKey([string]$candidate.ProcessId)){continue}
            if($null -eq $candidate.CreationDate){throw 'Synthetic process creation identity unavailable.'}
            # A surviving process from a previous incarnation of this PID is not a child.
            if($candidate.CreationDate -lt $parent.CreationDate){continue}
            $seen[[string]$candidate.ProcessId]=$true
            $queue.Enqueue($candidate)
            $candidate
        }
    }
}

function Stop-MlvProbeProcessTree {
    param(
        [Parameter(Mandatory=$true)][System.Diagnostics.Process]$Process,
        [Parameter(Mandatory=$true)][int]$ExpectedPid,
        [Parameter(Mandatory=$true)][string]$ExpectedExe
    )
    if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP){throw 'Disposable hosted CI required.'}
    $Process.Refresh()
    if($ExpectedPid -le 0 -or $Process.Id -ne $ExpectedPid -or $Process.HasExited -or
       [IO.Path]::GetFullPath($Process.MainModule.FileName) -ne [IO.Path]::GetFullPath($ExpectedExe)){throw 'Synthetic process identity mismatch.'}
    # Hold the original process handle, rather than reacquiring the root by PID.
    $null=$Process.Handle
    $children=@(Get-MlvProbeProcessTree -RootId $ExpectedPid)
    $Process.Refresh()
    if($Process.HasExited -or [IO.Path]::GetFullPath($Process.MainModule.FileName) -ne [IO.Path]::GetFullPath($ExpectedExe)){throw 'Synthetic process identity changed.'}
    $taskkill=Join-Path ([Environment]::SystemDirectory) 'taskkill.exe'
    # /T includes descendants, /F prevents a graceful flush of the staged fixture.
    # Process.Kill(bool) is unavailable in the .NET Framework hosting PS 5.1.
    $killer=Start-Process -FilePath $taskkill -ArgumentList @('/PID',([string]$ExpectedPid),'/T','/F') -NoNewWindow -PassThru -Wait
    try{if($killer.ExitCode -ne 0){throw 'Synthetic tree termination command failed.'}}finally{$killer.Dispose()}
    if(-not $Process.WaitForExit(15000) -or $Process.ExitCode -eq 0){throw 'Forced installed-process termination not confirmed.'}
    $deadline=[DateTime]::UtcNow.AddSeconds(15)
    do {
        $current=@(Get-CimInstance -ClassName Win32_Process -Property ProcessId,CreationDate -ErrorAction Stop)
        $remaining=@(foreach($child in $children){
            if(@($current | Where-Object { $_.ProcessId -eq $child.ProcessId -and $_.CreationDate -eq $child.CreationDate }).Count -gt 0){$child}
        })
        if($remaining.Count -eq 0){break}
        if([DateTime]::UtcNow -ge $deadline){throw 'Observed synthetic descendants did not exit.'}
        Start-Sleep -Milliseconds 250
    }while($true)
    [pscustomobject]@{pid=$ExpectedPid;exit_code=$Process.ExitCode;observed_descendants=$children.Count}
}
