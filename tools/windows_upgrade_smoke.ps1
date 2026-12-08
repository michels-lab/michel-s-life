param(
    [Parameter(Mandatory=$true)][string]$PackageDir,
    [Parameter(Mandatory=$true)][string]$Version,
    [Parameter(Mandatory=$true)][string]$SourceSha,
    [Parameter(Mandatory=$true)][string]$OutputDir
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Disposable hosted Windows required.'}
if($Version -notmatch '^3\.0\.[0-9]+$' -or [version]$Version -le [version]'3.0.234' -or $SourceSha -notmatch '^[0-9a-f]{40}$'){throw 'Invalid upgrade identity.'}
if((git rev-parse HEAD).Trim() -cne $SourceSha){throw 'Upgrade source mismatch.'}
$pkg=(Resolve-Path $PackageDir).Path
if((Get-Content (Join-Path $pkg 'windows-source-sha.txt') -Raw).Trim() -cne $SourceSha){throw 'Upgrade package source mismatch.'}
$base='https://github.com/michels-lab/michel-s-life-releases/releases/download/v3.0.234-android-v0.2.23/'
$oldName='MichelsLife-Setup-v3.0.234.exe'
$newName="MichelsLife-Setup-v$Version.exe"
$newSetup=Join-Path $pkg $newName
$root=Join-Path $env:RUNNER_TEMP ('mlv-upgrade-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $root | Out-Null
$installDir=Join-Path $root 'installed'
$oldSetup=Join-Path $root $oldName
$profileRoot=Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'MichelsLife'
if(Test-Path $profileRoot){throw 'Upgrade smoke must start with a fresh hosted user profile.'}
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$out=(Resolve-Path $OutputDir).Path
$report=[ordered]@{schema='michelslab-windows-upgrade-v1';source_commit=$SourceSha;from_version='3.0.234';to_version=$Version;status='FAIL';checks=@();prior_setup_sha256='';candidate_setup_sha256='';profile_files_verified=0;synthetic_backup_sha256=''}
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
    # Pin the immediately preceding public stable pair; never download an arbitrary latest executable.
    foreach($name in @($oldName,"$oldName.sha256")){
        $dest=Join-Path $root $name
        curl.exe --fail --location --retry 3 --retry-delay 2 --max-time 180 --output $dest ($base+$name)
        if($LASTEXITCODE -ne 0){throw 'Pinned previous installer download failed.'}
    }
    $report.prior_setup_sha256=Verify-File $oldSetup "$oldSetup.sha256"
    $report.candidate_setup_sha256=Verify-File $newSetup "$newSetup.sha256"
    $exe=Install-Setup $oldSetup '3.0.234'
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 -ExePath $exe -MinimumAliveSeconds 18 -WindowTimeoutSeconds 40 -EvidencePath (Join-Path $out 'prior-launch.txt')
    if($LASTEXITCODE -ne 0){throw 'Previous stable executable failed to launch.'}
    $report.checks+=@('prior-stable-installed-and-launched')
    # This file is a synthetic on-disk restore point; no real user data is copied or uploaded.
    $backups=Join-Path $profileRoot 'Backups'
    New-Item -ItemType Directory -Force $backups | Out-Null
    $sentinel=Join-Path $backups 'michels_life_restore_point_upgrade_ci.json'
    '{"app":"Michel''s Life","state":{"xp":17,"missions":[{"id":"synthetic-upgrade-fixture"}]}}' | Set-Content -Path $sentinel -Encoding utf8 -NoNewline
    $report.synthetic_backup_sha256=(Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant()
    $snapshot=$null
    for($i=0;$i -lt 20 -and $null -eq $snapshot;$i++){try{$snapshot=Profile-Snapshot}catch{Start-Sleep -Seconds 1}}
    if($null -eq $snapshot){throw 'Previous profile could not be verified.'}
    $report.profile_files_verified=$snapshot.Count
    $exe=Install-Setup $newSetup $Version
    # Before starting the new build, prove Setup did not replace any existing WebView storage files.
    foreach($file in $snapshot.Keys){
        if(-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash -cne $snapshot[$file]){throw 'Setup modified prior WebView profile before app launch.'}
    }
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Setup modified synthetic backup.'}
    $report.checks+=@('in-place-upgrade-preserves-prior-profile-bytes','synthetic-backup-preserved')
    $canonical=Join-Path $pkg "MichelsLife-Portable-v$Version.exe"
    if((Get-FileHash $exe -Algorithm SHA256).Hash -cne (Get-FileHash $canonical -Algorithm SHA256).Hash){throw 'Upgraded executable differs from verified Portable payload.'}
    pwsh -NoProfile -File tools/windows_launch_smoke.ps1 -ExePath $exe -MinimumAliveSeconds 18 -WindowTimeoutSeconds 40 -EvidencePath (Join-Path $out 'upgraded-launch.txt')
    if($LASTEXITCODE -ne 0){throw 'Upgraded installed app failed launch.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Upgraded runtime modified existing backup.'}
    $report.checks+=@('upgraded-executable-launched','synthetic-backup-survives-relaunch')
    $uninstaller=Join-Path $installDir 'unins000.exe'
    $proc=Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -PassThru
    try{if(-not $proc.WaitForExit(90000) -or $proc.ExitCode -ne 0){throw 'Upgrade uninstall failed.'}}
    finally{if(-not $proc.HasExited){$proc.Kill($true)};$proc.Dispose()}
    if(Test-Path $exe){throw 'Upgrade uninstall retained executable.'}
    if((Get-FileHash $sentinel -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.synthetic_backup_sha256){throw 'Uninstall removed synthetic backup.'}
    $report.checks+=@('uninstall-preserves-synthetic-backup')
    $report.status='PASS'
    Write-Host 'WINDOWS_UPGRADE_PASS: prior actual Setup -> candidate same directory; profile bytes and synthetic backup preserved.'
} finally {
    $report | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $out 'upgrade-manifest.json') -Encoding utf8
    # Hosted runner is disposed; never upload actual WebView profile or backup contents.
}
