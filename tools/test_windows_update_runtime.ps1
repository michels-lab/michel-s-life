$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $IsWindows){throw 'Hosted Windows fixture only'}
$project=Join-Path $PSScriptRoot 'windows-update-runtime-fixture/WindowsUpdateRuntime.Fixture.csproj'
$build=Join-Path $env:RUNNER_TEMP ('mlv-update-build-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $build | Out-Null
$ownedFolders=[System.Collections.Generic.List[string]]::new()
$ownedJobs=[System.Collections.Generic.List[string]]::new()
function Hash([string]$path){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}
function Check([bool]$condition,[string]$label){if(-not $condition){throw $label};Write-Host ('PASS '+$label)}
function Wait-File([string]$path,[int]$seconds=120){
  $until=[DateTime]::UtcNow.AddSeconds($seconds)
  while(-not (Test-Path -LiteralPath $path -PathType Leaf)){
    if([DateTime]::UtcNow -ge $until){throw 'Timed out waiting for synthetic updater evidence'}
    Start-Sleep -Milliseconds 200
  }
}
try {
  foreach($version in @('1.0.0','2.0.0')){
    $out=Join-Path $build $version
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true "-p:Version=$version" "-p:AssemblyVersion=$version.0" -o $out
  }
  $old=Join-Path $build '1.0.0/MichelsLifeUpdateFixture.exe'
  $new=Join-Path $build '2.0.0/MichelsLifeUpdateFixture.exe'
  $invalid=Join-Path $build 'invalid.exe'
  [IO.File]::WriteAllText($invalid,'not a Windows executable; synthetic rollback fixture')
  $oldHash=Hash $old;$newHash=Hash $new
  Check ($oldHash -ne $newHash) 'distinct executable generations'
  foreach($scenario in @('success','cancel','tamper','rollback','early-exit','wrong-receipt','delayed-release','permanent-lock','oversized-commit','prestage-tamper','cancel-live','revoke-commit-live')){
    $folder=Join-Path $env:RUNNER_TEMP ('mlv-update-runtime-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $folder | Out-Null;$ownedFolders.Add($folder)
    $target=Join-Path $folder 'fixture.exe';Copy-Item -LiteralPath $old -Destination $target
    $source=if($scenario -eq 'rollback'){$invalid}else{$new}
    $start=[Diagnostics.ProcessStartInfo]::new($target)
    $start.UseShellExecute=$false
    foreach($arg in @('--fixture-parent',$source,$scenario)){$start.ArgumentList.Add($arg)}
    $locker=$null
    try{
      # A real Windows file sharing restriction, not mocked lock status.
      if($scenario -in @('delayed-release','permanent-lock')){
        $locker=[IO.File]::Open($target,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
      }
      $parent=[Diagnostics.Process]::Start($start)
      try{
        if(-not $parent.WaitForExit(120000)){throw 'Synthetic parent did not exit'}
        Check ($parent.ExitCode -eq 0) "$scenario parent prepared and exited"
      }finally{$parent.Dispose()}
      $jobReceipt=Join-Path $folder 'job.txt';Wait-File $jobReceipt
      $job=[IO.Path]::GetFullPath([IO.File]::ReadAllText($jobReceipt))
      $updates=[IO.Path]::GetFullPath((Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'MichelsLife/Updates'))
      if([IO.Path]::GetDirectoryName($job) -ne $updates -or [IO.Path]::GetFileName($job) -notmatch '^transaction-[a-f0-9]{32}$'){throw 'Unexpected synthetic job path'}
      $ownedJobs.Add($job)
      $ready=Join-Path $job 'ready';$result=Join-Path $job 'result'
      Wait-File $ready
      if($locker){
        $waitReceipt=Join-Path $job 'target-release-wait'
        Wait-File $waitReceipt 20
        Check ([IO.File]::ReadAllText($waitReceipt) -eq 'observed') "$scenario real exclusive-open refusal observed"
        if($scenario -eq 'delayed-release'){
          Start-Sleep -Milliseconds 1100
          $locker.Dispose();$locker=$null
        }
      }
      Wait-File $result
    }finally{if($locker){$locker.Dispose()}}
    $receipt=[IO.File]::ReadAllText($result)
    $expectedStageHash=if($scenario -eq 'rollback'){Hash $invalid}else{$newHash}
    Check ([IO.File]::ReadAllText((Join-Path $folder 'pre-exit-staged.txt')) -eq $expectedStageHash.ToLowerInvariant()) "$scenario verified same-volume stage existed before original exit"
    $id=[IO.Path]::GetFileName($job).Substring('transaction-'.Length)
    $previous=Join-Path $folder ('.mlv-update-'+$id+'.previous.exe')
    $launched=Join-Path $folder 'launched.txt'
    if($scenario -in @('success','delayed-release')){
      Wait-File $launched
      Check ($receipt -eq 'replacement-ready') 'committed helper received live startup evidence'
      $proof=Get-Content -LiteralPath (Join-Path $job 'startup-ready.json') -Raw | ConvertFrom-Json
      Check ($proof.TransactionId -eq $id -and $proof.Sha256 -eq $newHash.ToLowerInvariant() -and $proof.Pid -gt 0 -and $proof.StartUtcTicks -gt 0) 'startup evidence bound to transaction digest and process identity'
      Check ((Hash $target) -eq $newHash -and (Hash $previous) -eq $oldHash) 'actual EXE atomically replaced and previous bytes retained'
      Check ([IO.File]::ReadAllText($launched) -eq '2.0.0.0') 'new process relaunched after product mutex was released'
    }elseif($scenario -in @('cancel-live','revoke-commit-live')){
      Check ([IO.File]::ReadAllText((Join-Path $folder 'cancel-while-parent-live.txt')) -eq 'verified') "$scenario helper terminated while original was still alive"
      Check ($receipt -eq 'cancelled-before-exit' -and (Hash $target) -eq $oldHash -and -not (Test-Path -LiteralPath $previous)) "$scenario cancellation prevents replacement"
      Check (-not (Test-Path -LiteralPath $launched)) "$scenario no unexpected relaunch"
      Check ((Test-Path -LiteralPath (Join-Path $job 'commit')) -eq ($scenario -eq 'revoke-commit-live')) "$scenario commit boundary exercised"
    }elseif($scenario -in @('cancel','oversized-commit')){
      Check ($receipt -eq 'update-not-completed' -and (Hash $target) -eq $oldHash -and -not (Test-Path -LiteralPath $previous)) "$scenario uncommitted exit cannot replace original"
      Check (-not (Test-Path -LiteralPath $launched)) "$scenario uncommitted transaction does not relaunch"
    }elseif($scenario -eq 'permanent-lock'){
      Wait-File $launched
      Check ($receipt -eq 'update-not-completed' -and (Hash $target) -eq $oldHash -and -not (Test-Path -LiteralPath $previous)) 'permanent lock leaves original bytes and no replacement'
      Check ([IO.File]::ReadAllText($launched) -eq '1.0.0.0') 'permanent lock recovers original process'
    }elseif($scenario -in @('tamper','prestage-tamper')){
      Wait-File $launched
      Check ($receipt -eq 'update-not-completed' -and (Hash $target) -eq $oldHash -and -not (Test-Path -LiteralPath $previous)) "$scenario changed bytes rejected after parent exit"
      Check ([IO.File]::ReadAllText($launched) -eq '1.0.0.0') "$scenario original process recovered after staged mismatch"
    }elseif($scenario -in @('early-exit','wrong-receipt')){
      Wait-File $launched
      Check ($receipt -eq 'replacement-startup-unconfirmed') "$scenario cannot certify startup"
      Check ((Hash $target) -eq $newHash -and (Hash $previous) -eq $oldHash) "$scenario retains both verified executables without unsafe post-start downgrade"
      Check ([IO.File]::ReadAllText($launched) -eq '2.0.0.0') "$scenario actually started replacement"
    }else{
      Wait-File $launched
      $failed=Join-Path $folder ('.mlv-update-'+$id+'.failed.exe')
      Check ($receipt -eq 'update-not-completed' -and (Hash $target) -eq $oldHash -and (Hash $previous) -eq $oldHash -and (Hash $failed) -eq (Hash $invalid)) 'failed executable launch rolls back atomically and retains both copies'
      Check ([IO.File]::ReadAllText($launched) -eq '1.0.0.0') 'rollback relaunches prior executable'
    }
    # Wait for this exact helper to terminate before the next independent case.
    $helperId=[int][IO.File]::ReadAllText($ready)
    $helper=Get-Process -Id $helperId -ErrorAction SilentlyContinue
    if($helper -and $helper.Path -eq (Join-Path $job 'helper.exe')){if(-not $helper.WaitForExit(20000)){throw 'Synthetic helper did not terminate'}}
    if(Test-Path -LiteralPath (Join-Path $folder 'launched-process.txt')){
      $childId=[int][IO.File]::ReadAllText((Join-Path $folder 'launched-process.txt'))
      $child=Get-Process -Id $childId -ErrorAction SilentlyContinue
      if($child -and $child.Path -eq $target){
        if(-not $child.WaitForExit(20000)){throw 'Synthetic replacement did not terminate'}
      }
    }
  }
}finally{
  # Never touch any existing profile or generic Updates directory.
  foreach($job in $ownedJobs){Remove-Item -LiteralPath $job -Recurse -Force -ErrorAction SilentlyContinue}
  foreach($folder in $ownedFolders){Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue}
  Remove-Item -LiteralPath $build -Recurse -Force -ErrorAction SilentlyContinue
}
