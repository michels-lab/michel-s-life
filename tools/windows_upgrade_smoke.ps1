param(
    [Parameter(Mandatory=$true)][string]$PackageDir,
    [Parameter(Mandatory=$true)][string]$Version,
    [Parameter(Mandatory=$true)][string]$SourceSha,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [Parameter(Mandatory=$true)][string]$PriorInputDir,
    [Parameter(Mandatory=$true)][ValidateSet("prior-install","prior-launch","candidate-install","candidate-launch","uninstall")][string]$Phase
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Disposable hosted Windows required.'}
if($Version -notmatch '^3\.0\.[0-9]+$' -or [version]$Version -le [version]'3.0.234' -or $SourceSha -notmatch '^[0-9a-f]{40}$'){throw 'Invalid upgrade identity.'}
if((git rev-parse HEAD).Trim() -cne $SourceSha){throw 'Upgrade source mismatch.'}
$pkg=(Resolve-Path $PackageDir).Path
if((Get-Content (Join-Path $pkg 'windows-source-sha.txt') -Raw).Trim() -cne $SourceSha){throw 'Upgrade package source mismatch.'}
# Pin the exact public predecessor for the current candidate and the next
# releasable Windows version. Future versions must add an independently verified
# predecessor; never silently test an older upgrade path.
$priorPins=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'windows_upgrade_predecessors.json') -Raw | ConvertFrom-Json -AsHashtable
if(-not $priorPins.ContainsKey($Version)){throw 'No independently pinned immediately preceding stable Windows release for this candidate.'}
$prior=$priorPins[$Version]
if($prior.version -cne ('3.0.'+([int]($Version.Split('.')[-1])-1))){throw 'Pinned predecessor is not immediate.'}
$oldName="MichelsLife-Setup-v$($prior.version).exe"
$newName="MichelsLife-Setup-v$Version.exe"
$newSetup=Join-Path $pkg $newName
$statePath=Join-Path $env:RUNNER_TEMP ('mlv-upgrade-state-'+$SourceSha+'.json')
$phases=@('prior-install','prior-launch','candidate-install','candidate-launch','uninstall')
$phaseIndex=[array]::IndexOf($phases,$Phase)
if($phaseIndex -eq 0){
    if(Test-Path -LiteralPath $statePath){throw 'Upgrade phase state already exists.'}
    $root=Join-Path $env:RUNNER_TEMP ('mlv-upgrade-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $root | Out-Null
}else{
    $state=Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json -AsHashtable
    if($state.schema -cne 'michelslab-windows-upgrade-private-state-v1' -or $state.source -cne $SourceSha -or $state.version -cne $Version -or $state.completed -cne $phases[$phaseIndex-1]){throw 'Upgrade phase order or identity mismatch.'}
    $root=[string]$state.root
    if((Split-Path -Parent $root) -ine $env:RUNNER_TEMP -or (Split-Path -Leaf $root) -cnotmatch '^mlv-upgrade-[0-9a-f]{32}$priorDir=(Resolve-Path $PriorInputDir).Path
$oldSetup=Join-Path $priorDir $oldName
$profileRoot=Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'MichelsLife'
if($phaseIndex -eq 0 -and (Test-Path $profileRoot)){throw 'Upgrade smoke must start with a fresh hosted user profile.'}
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$out=(Resolve-Path $OutputDir).Path
$report=[ordered]@{schema='michelslab-windows-upgrade-v1';source_commit=$SourceSha;from_version=$prior.version;prior_release_tag=$prior.tag;to_version=$Version;status='FAIL';checks=@();prior_setup_sha256='';candidate_setup_sha256='';profile_files_verified=0;synthetic_backup_sha256=''}
if($phaseIndex -gt 0){
    $report=$state.report
    if($report.schema -cne 'michelslab-windows-upgrade-v1' -or $report.status -cne 'FAIL' -or $report.source_commit -cne $SourceSha -or $report.to_version -cne $Version -or $report.from_version -cne $prior.version){throw 'Invalid prior phase receipt.'}
    $snapshot=$state.snapshot
}
$exe=Join-Path $installDir 'MichelsLife.exe'
$backups=Join-Path $profileRoot 'Backups'
$sentinel=Join-Path $backups 'michels_life_restore_point_upgrade_ci.json'
function Set-UpgradeStage([string]$Stage){
    if($Stage -cnotmatch '^[a-z0-9-]{1,64}$'){throw 'Invalid upgrade stage.'}
    $report['stage']=$Stage
    $receipt=[ordered]@{schema='michelslab-windows-upgrade-stage-v1';source_commit=$SourceSha;stage=$Stage;pid=$PID;updated_utc=[DateTime]::UtcNow.ToString('o')}
    $temp=Join-Path $out 'upgrade-stage.pending'
    $target=Join-Path $out 'upgrade-stage.json'
    $receipt | ConvertTo-Json -Compress | Set-Content -LiteralPath $temp -Encoding utf8
    [IO.File]::Move($temp,$target,$true)
    Write-Host ('UPGRADE_STAGE: '+$Stage)
}
function Verify-File([string]$File,[string]$Checksum){
    $fields=((Get-Content $Checksum -Raw).Trim() -split '\s+')
    if($fields.Count -ne 2 -or $fields[0] -notmatch '^[0-9a-fA-F]{64}$' -or $fields[1].TrimStart('*') -cne [IO.Path]::GetFileName($File)){throw 'Checksum sidecar identity invalid.'}
    $actual=(Get-FileHash $File -Algorithm SHA256).Hash.ToLowerInvariant()
    if($actual -cne $fields[0].ToLowerInvariant()){throw 'Checksum mismatch.'}
    return $actual
}
function Install-Setup([string]$Setup,[string]$Expected){
    $args=@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/CURRENTUSER',"/DIR=`"$installDir`"")
    $proc=Start-Process -FilePath $Setup -ArgumentList $args -PassThru
    try{if(-not $proc.WaitForExit(120000)){throw 'Installer timeout.'};if($proc.ExitCode -ne 0){throw "Installer failed: $($proc.ExitCode)"}}
    finally{if(-not $proc.HasExited){$proc.Kill($true)};$proc.Dispose()}
    $exe=Join-Path $installDir 'MichelsLife.exe'
    if(-not (Test-Path $exe)){throw 'Installed executable missing.'}
    $product=(Get-Item $exe).VersionInfo.ProductVersion
    if($product -notmatch ('^'+[regex]::Escape($Expected)+'(?:[.+-]|$)')){throw 'Installed version mismatch.'}
    return $exe
}
function Profile-Snapshot {
    $web=Join-Path $profileRoot 'WebView2Profile'
    if(-not (Test-Path $web)){throw 'Old installed app did not create WebView2 profile.'}
    $files=@(Get-ChildItem $web -Recurse -File | Where-Object {$_.FullName -match '[\\/]Local Storage[\\/]leveldb[\\/]' -and $_.Name -match '^(CURRENT|MANIFEST-[0-9]+|[0-9]+\.(ldb|log))$'})
    if($files.Count -lt 2){throw 'Actual prior WebView2 storage files missing.'}
    $values=@{}
    foreach($f in $files){$values[$f.FullName]=(Get-FileHash $f.FullName -Algorithm SHA256).Hash}
    return $values
}
try {
    if($Phase -eq 'prior-install'){
    # The interactive Windows runner consumes the independently pinned
    # predecessor from a successful, separately bounded acquisition job.
    # No network download, fallback tag or cache reuse at runtime.
    Set-UpgradeStage 'verify-pinned-inputs'
    $inputProof=Get-Content -LiteralPath (Join-Path $priorDir 'prior-input.json') -Raw | ConvertFrom-Json
    if($inputProof.schema -cne 'michelslab-windows-upgrade-input-v1' -or
       $inputProof.source_commit -cne $SourceSha -or $inputProof.candidate_version -cne $Version -or
       $inputProof.prior_release_tag -cne $prior.tag -or $inputProof.prior_setup_sha256 -cne $prior.setup -or
       $inputProof.prior_sidecar_sha256 -cne $prior.sidecar -or $inputProof.setup_bytes -ne (Get-Item -LiteralPath $oldSetup).Length){
        throw 'Predecessor input receipt identity mismatch.'
    }
    foreach($file in @($oldSetup,"$oldSetup.sha256")){
        if((Get-Item -LiteralPath $file).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Redirected predecessor input.'}
    }
    if((Get-FileHash "$oldSetup.sha256" -Algorithm SHA256).Hash.ToLowerInvariant() -cne $prior.sidecar){throw 'Pinned prior checksum sidecar digest mismatch.'}
    $report.prior_setup_sha256=Verify-File $oldSetup "$oldSetup.sha256"
    if($report.prior_setup_sha256 -cne $prior.setup){throw 'Pinned prior public Setup digest mismatch.'}
    $report.candidate_setup_sha256=Verify-File $newSetup "$newSetup.sha256"
    $canonical=Join-Path $pkg "MichelsLife-Portable-v$Version.exe"
    $report['candidate_portable_sha256']=Verify-File $canonical "$canonical.sha256"
    Set-UpgradeStage 'install-prior-stable'
    $exe=Install-Setup $oldSetup $prior.version
    }
    if($Phase -eq 'prior-launch'){
    $priorArgs=@('-ExePath',$exe,'-MinimumAliveSeconds','18','-WindowTimeoutSeconds','40','-EvidencePath',(Join-Path $out 'prior-launch.txt'))
    if([version]$Version -ge [version]'3.0.237'){$priorArgs+=@('-StartupFrameEvidencePath',(Join-Path $out 'prior-startup-frames.json'))}
    Set-UpgradeStage 'launch-prior-stable'
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 @priorArgs
    if($LASTEXITCODE -ne 0){throw 'Previous stable executable failed to launch.'}
    $report.checks+=@('prior-stable-installed-and-launched')
    # This file is a synthetic on-disk restore point; no real user data is copied or uploaded.
    New-Item -ItemType Directory -Force $backups | Out-Null
    '{"app":"Michel''s Life","state":{"xp":17,"missions":[{"id":"synthetic-upgrade-fixture"}]}}' | Set-Content -Path $sentinel -Encoding utf8 -NoNewline
    $report.synthetic_backup_sha256=(Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-UpgradeStage 'verify-prior-profile'
    $snapshot=$null
    for($i=0;$i -lt 20 -and $null -eq $snapshot;$i++){try{$snapshot=Profile-Snapshot}catch{Start-Sleep -Seconds 1}}
    if($null -eq $snapshot){throw 'Previous profile could not be verified.'}
    $report.profile_files_verified=$snapshot.Count
    }
    if($Phase -eq 'candidate-install'){
    if($null -eq $snapshot -or $snapshot.Count -lt 2 -or $report.profile_files_verified -ne $snapshot.Count){throw 'Missing verified prior profile snapshot.'}
    if((Verify-File $newSetup "$newSetup.sha256") -cne $report.candidate_setup_sha256){throw 'Candidate Setup changed between phases.'}
    Set-UpgradeStage 'install-candidate-in-place'
    $exe=Install-Setup $newSetup $Version
    Set-UpgradeStage 'verify-preserved-profile'
    # Before starting the new build, prove Setup did not replace any existing WebView storage files.
    foreach($file in $snapshot.Keys){
        if(-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash -cne $snapshot[$file]){throw 'Setup modified prior WebView profile before app launch.'}
    }
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Setup modified synthetic backup.'}
    $report.checks+=@('in-place-upgrade-preserves-prior-profile-bytes','synthetic-backup-preserved')
    if((Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.candidate_portable_sha256){throw 'Upgraded executable differs from verified Portable payload.'}
    }
    if($Phase -eq 'candidate-launch'){
    if((Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.candidate_portable_sha256){throw 'Installed payload changed between phases.'}
    $newArgs=@('-ExePath',$exe,'-MinimumAliveSeconds','18','-WindowTimeoutSeconds','40','-EvidencePath',(Join-Path $out 'upgraded-launch.txt'))
    if([version]$Version -ge [version]'3.0.237'){$newArgs+=@('-StartupFrameEvidencePath',(Join-Path $out 'upgraded-startup-frames.json'),'-RequireCleanStartup')}
    Set-UpgradeStage 'launch-upgraded-candidate'
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 @newArgs
    if($LASTEXITCODE -ne 0){throw 'Upgraded installed app failed launch.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Upgraded runtime modified existing backup.'}
    $report.checks+=@('upgraded-executable-launched','synthetic-backup-survives-relaunch')
    if([version]$Version -ge [version]'3.0.237'){
        $report.prior_startup_frame_sha256=(Get-FileHash (Join-Path $out 'prior-startup-frames.json') -Algorithm SHA256).Hash.ToLowerInvariant()
        $report.candidate_startup_frame_sha256=(Get-FileHash (Join-Path $out 'upgraded-startup-frames.json') -Algorithm SHA256).Hash.ToLowerInvariant()
        $report.checks+=@('upgraded-startup-samples-clean')
    }
    }
    if($Phase -eq 'uninstall'){
    Set-UpgradeStage 'uninstall-and-verify-backup'
    $uninstaller=Join-Path $installDir 'unins000.exe'
    $proc=Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -PassThru
    try{if(-not $proc.WaitForExit(90000) -or $proc.ExitCode -ne 0){throw 'Upgrade uninstall failed.'}}
    finally{if(-not $proc.HasExited){$proc.Kill($true)};$proc.Dispose()}
    if(Test-Path $exe){throw 'Upgrade uninstall retained executable.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Uninstall removed synthetic backup.'}
    $report.checks+=@('uninstall-preserves-synthetic-backup')
    Set-UpgradeStage 'complete'
    $report.status='PASS'
    Write-Host 'WINDOWS_UPGRADE_PASS: prior actual Setup -> candidate same directory; profile bytes and synthetic backup preserved.'
    }
    # Local-only transition: never upload snapshot paths or profile data.
    $next=[ordered]@{schema='michelslab-windows-upgrade-private-state-v1';source=$SourceSha;version=$Version;root=$root;completed=$Phase;report=$report;snapshot=$snapshot}
    $next | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath "$statePath.pending" -Encoding utf8
    [IO.File]::Move("$statePath.pending",$statePath,$true)
    Write-Host ("UPGRADE_PHASE_PASS: "+$Phase)
} finally {
    $report | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $out 'upgrade-manifest.json') -Encoding utf8
    # Hosted runner is disposed; never upload actual WebView profile or backup contents.
}
 -or -not (Test-Path -LiteralPath $root)){throw 'Invalid private upgrade workspace.'}
}
$installDir=Join-Path $root 'installed'
$priorDir=(Resolve-Path $PriorInputDir).Path
$oldSetup=Join-Path $priorDir $oldName
$profileRoot=Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'MichelsLife'
if(Test-Path $profileRoot){throw 'Upgrade smoke must start with a fresh hosted user profile.'}
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$out=(Resolve-Path $OutputDir).Path
$report=[ordered]@{schema='michelslab-windows-upgrade-v1';source_commit=$SourceSha;from_version=$prior.version;prior_release_tag=$prior.tag;to_version=$Version;status='FAIL';checks=@();prior_setup_sha256='';candidate_setup_sha256='';profile_files_verified=0;synthetic_backup_sha256=''}
function Set-UpgradeStage([string]$Stage){
    if($Stage -cnotmatch '^[a-z0-9-]{1,64}$'){throw 'Invalid upgrade stage.'}
    $report['stage']=$Stage
    $receipt=[ordered]@{schema='michelslab-windows-upgrade-stage-v1';source_commit=$SourceSha;stage=$Stage;pid=$PID;updated_utc=[DateTime]::UtcNow.ToString('o')}
    $temp=Join-Path $out 'upgrade-stage.pending'
    $target=Join-Path $out 'upgrade-stage.json'
    $receipt | ConvertTo-Json -Compress | Set-Content -LiteralPath $temp -Encoding utf8
    [IO.File]::Move($temp,$target,$true)
    Write-Host ('UPGRADE_STAGE: '+$Stage)
}
function Verify-File([string]$File,[string]$Checksum){
    $fields=((Get-Content $Checksum -Raw).Trim() -split '\s+')
    if($fields.Count -ne 2 -or $fields[0] -notmatch '^[0-9a-fA-F]{64}$' -or $fields[1].TrimStart('*') -cne [IO.Path]::GetFileName($File)){throw 'Checksum sidecar identity invalid.'}
    $actual=(Get-FileHash $File -Algorithm SHA256).Hash.ToLowerInvariant()
    if($actual -cne $fields[0].ToLowerInvariant()){throw 'Checksum mismatch.'}
    return $actual
}
function Install-Setup([string]$Setup,[string]$Expected){
    $args=@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/CURRENTUSER',"/DIR=`"$installDir`"")
    $proc=Start-Process -FilePath $Setup -ArgumentList $args -PassThru
    try{if(-not $proc.WaitForExit(120000)){throw 'Installer timeout.'};if($proc.ExitCode -ne 0){throw "Installer failed: $($proc.ExitCode)"}}
    finally{if(-not $proc.HasExited){$proc.Kill($true)};$proc.Dispose()}
    $exe=Join-Path $installDir 'MichelsLife.exe'
    if(-not (Test-Path $exe)){throw 'Installed executable missing.'}
    $product=(Get-Item $exe).VersionInfo.ProductVersion
    if($product -notmatch ('^'+[regex]::Escape($Expected)+'(?:[.+-]|$)')){throw 'Installed version mismatch.'}
    return $exe
}
function Profile-Snapshot {
    $web=Join-Path $profileRoot 'WebView2Profile'
    if(-not (Test-Path $web)){throw 'Old installed app did not create WebView2 profile.'}
    $files=@(Get-ChildItem $web -Recurse -File | Where-Object {$_.FullName -match '[\\/]Local Storage[\\/]leveldb[\\/]' -and $_.Name -match '^(CURRENT|MANIFEST-[0-9]+|[0-9]+\.(ldb|log))$'})
    if($files.Count -lt 2){throw 'Actual prior WebView2 storage files missing.'}
    $values=@{}
    foreach($f in $files){$values[$f.FullName]=(Get-FileHash $f.FullName -Algorithm SHA256).Hash}
    return $values
}
try {
    # The interactive Windows runner consumes the independently pinned
    # predecessor from a successful, separately bounded acquisition job.
    # No network download, fallback tag or cache reuse at runtime.
    Set-UpgradeStage 'verify-pinned-inputs'
    $inputProof=Get-Content -LiteralPath (Join-Path $priorDir 'prior-input.json') -Raw | ConvertFrom-Json
    if($inputProof.schema -cne 'michelslab-windows-upgrade-input-v1' -or
       $inputProof.source_commit -cne $SourceSha -or $inputProof.candidate_version -cne $Version -or
       $inputProof.prior_release_tag -cne $prior.tag -or $inputProof.prior_setup_sha256 -cne $prior.setup -or
       $inputProof.prior_sidecar_sha256 -cne $prior.sidecar -or $inputProof.setup_bytes -ne (Get-Item -LiteralPath $oldSetup).Length){
        throw 'Predecessor input receipt identity mismatch.'
    }
    foreach($file in @($oldSetup,"$oldSetup.sha256")){
        if((Get-Item -LiteralPath $file).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Redirected predecessor input.'}
    }
    if((Get-FileHash "$oldSetup.sha256" -Algorithm SHA256).Hash.ToLowerInvariant() -cne $prior.sidecar){throw 'Pinned prior checksum sidecar digest mismatch.'}
    $report.prior_setup_sha256=Verify-File $oldSetup "$oldSetup.sha256"
    if($report.prior_setup_sha256 -cne $prior.setup){throw 'Pinned prior public Setup digest mismatch.'}
    $report.candidate_setup_sha256=Verify-File $newSetup "$newSetup.sha256"
    Set-UpgradeStage 'install-prior-stable'
    $exe=Install-Setup $oldSetup $prior.version
    $priorArgs=@('-ExePath',$exe,'-MinimumAliveSeconds','18','-WindowTimeoutSeconds','40','-EvidencePath',(Join-Path $out 'prior-launch.txt'))
    if([version]$Version -ge [version]'3.0.237'){$priorArgs+=@('-StartupFrameEvidencePath',(Join-Path $out 'prior-startup-frames.json'))}
    Set-UpgradeStage 'launch-prior-stable'
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 @priorArgs
    if($LASTEXITCODE -ne 0){throw 'Previous stable executable failed to launch.'}
    $report.checks+=@('prior-stable-installed-and-launched')
    # This file is a synthetic on-disk restore point; no real user data is copied or uploaded.
    $backups=Join-Path $profileRoot 'Backups'
    New-Item -ItemType Directory -Force $backups | Out-Null
    $sentinel=Join-Path $backups 'michels_life_restore_point_upgrade_ci.json'
    '{"app":"Michel''s Life","state":{"xp":17,"missions":[{"id":"synthetic-upgrade-fixture"}]}}' | Set-Content -Path $sentinel -Encoding utf8 -NoNewline
    $report.synthetic_backup_sha256=(Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-UpgradeStage 'verify-prior-profile'
    $snapshot=$null
    for($i=0;$i -lt 20 -and $null -eq $snapshot;$i++){try{$snapshot=Profile-Snapshot}catch{Start-Sleep -Seconds 1}}
    if($null -eq $snapshot){throw 'Previous profile could not be verified.'}
    $report.profile_files_verified=$snapshot.Count
    Set-UpgradeStage 'install-candidate-in-place'
    $exe=Install-Setup $newSetup $Version
    Set-UpgradeStage 'verify-preserved-profile'
    # Before starting the new build, prove Setup did not replace any existing WebView storage files.
    foreach($file in $snapshot.Keys){
        if(-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash -cne $snapshot[$file]){throw 'Setup modified prior WebView profile before app launch.'}
    }
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Setup modified synthetic backup.'}
    $report.checks+=@('in-place-upgrade-preserves-prior-profile-bytes','synthetic-backup-preserved')
    $canonical=Join-Path $pkg "MichelsLife-Portable-v$Version.exe"
    if((Get-FileHash $exe -Algorithm SHA256).Hash -cne (Get-FileHash $canonical -Algorithm SHA256).Hash){throw 'Upgraded executable differs from verified Portable payload.'}
    $newArgs=@('-ExePath',$exe,'-MinimumAliveSeconds','18','-WindowTimeoutSeconds','40','-EvidencePath',(Join-Path $out 'upgraded-launch.txt'))
    if([version]$Version -ge [version]'3.0.237'){$newArgs+=@('-StartupFrameEvidencePath',(Join-Path $out 'upgraded-startup-frames.json'),'-RequireCleanStartup')}
    Set-UpgradeStage 'launch-upgraded-candidate'
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 @newArgs
    if($LASTEXITCODE -ne 0){throw 'Upgraded installed app failed launch.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Upgraded runtime modified existing backup.'}
    $report.checks+=@('upgraded-executable-launched','synthetic-backup-survives-relaunch')
    if([version]$Version -ge [version]'3.0.237'){
        $report.prior_startup_frame_sha256=(Get-FileHash (Join-Path $out 'prior-startup-frames.json') -Algorithm SHA256).Hash.ToLowerInvariant()
        $report.candidate_startup_frame_sha256=(Get-FileHash (Join-Path $out 'upgraded-startup-frames.json') -Algorithm SHA256).Hash.ToLowerInvariant()
        $report.checks+=@('upgraded-startup-samples-clean')
    }
    Set-UpgradeStage 'uninstall-and-verify-backup'
    $uninstaller=Join-Path $installDir 'unins000.exe'
    $proc=Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -PassThru
    try{if(-not $proc.WaitForExit(90000) -or $proc.ExitCode -ne 0){throw 'Upgrade uninstall failed.'}}
    finally{if(-not $proc.HasExited){$proc.Kill($true)};$proc.Dispose()}
    if(Test-Path $exe){throw 'Upgrade uninstall retained executable.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Uninstall removed synthetic backup.'}
    $report.checks+=@('uninstall-preserves-synthetic-backup')
    Set-UpgradeStage 'complete'
    $report.status='PASS'
    Write-Host 'WINDOWS_UPGRADE_PASS: prior actual Setup -> candidate same directory; profile bytes and synthetic backup preserved.'
} finally {
    $report | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $out 'upgrade-manifest.json') -Encoding utf8
    # Hosted runner is disposed; never upload actual WebView profile or backup contents.
}
