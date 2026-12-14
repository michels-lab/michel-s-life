param(
    [Parameter(Mandatory=$true)][string]$ExePath,
    [Parameter(Mandatory=$true)][string]$SetupPath,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [Parameter(Mandatory=$true)][string]$SourceSha
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'windows_probe_process_tree.ps1')
. (Join-Path $PSScriptRoot 'windows_startup_brand_gate.ps1')
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {throw 'Disposable hosted CI required.'}
if ($SourceSha -notmatch '^[0-9a-f]{40}$' -or (git rev-parse HEAD).Trim() -cne $SourceSha) {throw 'Exact source mismatch.'}
$exe=(Resolve-Path $ExePath).Path
$setup=(Resolve-Path $SetupPath).Path
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\')+'\'
if (-not $exe.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($exe) -ne 'MichelsLife.exe') {throw 'Installed executable required.'}
if (Get-Process -Name MichelsLife -ErrorAction SilentlyContinue) {throw 'Another Michel''s Life process is running.'}
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$out=(Resolve-Path $OutputDir).Path
$probe=Join-Path $root ('mlv-native-probe-'+[guid]::NewGuid().ToString('N'))
$report=[ordered]@{schema='michelslab-windows-native-webview2-v2';source_commit=$SourceSha;setup_sha256=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant();installed_executable_sha256=(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant();status='FAIL';captures=@();checks=@()}
$p=$null
try {
    $p=Start-Process -FilePath $exe -ArgumentList @('--native-visual-probe',('"' + $probe + '"')) -PassThru
    $resultPath=Join-Path $probe 'probe-result.json'
    # Expanded exact native flow includes additional real dialogs and verified disk I/O.
    # Keep a fixed six-minute ceiling (no heartbeat extension); a missing result still fails.
    $deadline=[DateTime]::UtcNow.AddSeconds(360)
    while(-not (Test-Path -LiteralPath $resultPath)){
        if($p.HasExited -or [DateTime]::UtcNow -ge $deadline){
            $report.failure_kind=if($p.HasExited){'probe-exited'}else{'probe-deadline'}
            if($p.HasExited){$report.probe_exit_code=$p.ExitCode}
            $stagePath=Join-Path $probe 'probe-stage.json'
            if(Test-Path -LiteralPath $stagePath){
                try{
                    $item=Get-Item -LiteralPath $stagePath -Force
                    if($item.Length -le 4096 -and -not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){
                        $progress=Get-Content -LiteralPath $stagePath -Raw | ConvertFrom-Json
                        if($progress.schema -ceq 'michelslife-native-probe-stage-v1' -and $progress.pid -eq $p.Id -and $progress.stage -cmatch '^[a-z0-9-]{1,64}$'){
                            $report.last_progress_stage=$progress.stage
                            Write-Host ('Last bounded native stage: '+$progress.stage)
                        }
                    }
                }catch{Write-Host 'Native stage receipt unavailable or invalid.'}
            }
            throw 'Native WebView2 capture did not publish its result.'
        }
        Start-Sleep -Milliseconds 150
    }
    $result=Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
    # The host report contains only synthetic checkpoint names, booleans and
    # bounded capture metadata, never the profile, alarm contents or dialog copy.
    $report.checks=@($result.checks)
    $report.onboarding_confirmed=$result.onboarding_confirmed
    $report.unexpected_dialog=$result.unexpected_dialog
    $report.stage=$result.stage
    if($result.last_progress_stage -cmatch '^[a-z0-9-]{1,64}$'){$report.last_progress_stage=$result.last_progress_stage}
    $report.about_metrics=@($result.about_metrics)
    $report.resize_metrics=@($result.resize_metrics)
    $report.display_metrics=$result.display_metrics
    $report.startup_metrics=$result.startup_metrics
    # Retain exact bounded metadata even if a later validation fails.
    $report.captures=@($result.captures)
    Write-Host ("Bounded native evidence: "+($report | ConvertTo-Json -Depth 8 -Compress))
    if($result.status -ne 'PASS'){
        # Retain the actual synthetic mini image for diagnostics even if a
        # later navigation checkpoint fails. Never mark it as accepted proof.
        $diagnosticMini=Join-Path $probe 'windows-mini-pomodoro.png'
        if(Test-Path $diagnosticMini){Copy-Item $diagnosticMini (Join-Path $out 'diagnostic-mini-pomodoro.png')}
        Write-Host ("Bounded native evidence: "+($report | ConvertTo-Json -Depth 8 -Compress))
        throw ("Native host probe failed: "+$result.error)
    }
    if($result.onboarding_confirmed -ne $true -or $result.unexpected_dialog -ne $false){throw 'Invalid native onboarding evidence.'}
    # Stop the actual isolated process after verified stage publication, before
    # any graceful close/flush. Never target a process by name or a user profile.
    if($p.HasExited -or $result.pid -ne $p.Id -or $result.recovery_profile -cne 'synthetic-profile/WebView2Profile' -or
       $result.checks -notcontains 'native-recovery-verified-staging-before-interruption' -or
       [IO.Path]::GetFullPath($p.MainModule.FileName) -ne $exe){throw 'Interrupted process provenance invalid.'}
    $termination=Stop-MlvProbeProcessTree -Process $p -ExpectedPid ([int]$result.pid) -ExpectedExe $exe
    if($termination.pid -ne $p.Id -or -not $p.HasExited -or $p.ExitCode -eq 0){throw 'Forced installed-process termination not confirmed.'}
    Write-Host ('Observed synthetic descendants exited: '+$termination.observed_descendants)
    $report.interruption=[ordered]@{pid=$p.Id;forced_termination=$true;exit_code=$p.ExitCode;stage_verified_before_stop=$true}
    @{pid=$p.Id;forced_termination=$true} | ConvertTo-Json -Compress | Set-Content -LiteralPath (Join-Path $probe 'interruption-proof.json') -Encoding utf8
    $startup=$result.startup_metrics
    if($null -eq $startup -or $startup.coverPainted -ne $true -or $startup.coverFrontmostBeforeNavigation -ne $true -or $startup.defaultBackgroundMatched -ne $true -or $startup.compositorFrameVerified -ne $true -or $startup.releasedAfterReady -ne $true -or $startup.coverDisposed -ne $true -or $startup.elapsedMs -le 0){throw 'Native startup surface evidence missing or failed.'}
    if($startup.installLanguage -cne 'en' -or $startup.developerCredit -cne 'Developed by'){throw 'English installer did not determine native startup credit.'}
    $checks=@($result.checks)
    if($checks -notcontains 'native-language-navigation-palette-stable'){throw 'Native language/navigation palette temporal evidence missing.'}
    $palettePath=Join-Path $probe 'palette-temporal.json'
    if(-not (Test-Path $palettePath)){throw 'Temporal palette sample missing.'}
    $palette=Get-Content -LiteralPath $palettePath -Raw | ConvertFrom-Json
    if($palette.status -ne 'PASS' -or $palette.badFrames -ne 0 -or $palette.frames -lt 50 -or $palette.brandFrames -lt 30 -or $palette.headingFrames -lt 30 -or $palette.elapsedMs -lt 10000 -or $palette.maxGapMs -gt 1500){throw 'Native palette sample failed or insufficient coverage.'}
    $report.palette_temporal=[ordered]@{path='palette-temporal.json';sha256=(Get-FileHash $palettePath -Algorithm SHA256).Hash.ToLowerInvariant();frames=$palette.frames;brand_frames=$palette.brandFrames;heading_frames=$palette.headingFrames;bad_frames=$palette.badFrames;elapsed_ms=$palette.elapsedMs;max_gap_ms=$palette.maxGapMs}
    Copy-Item $palettePath (Join-Path $out 'palette-temporal.json')
    if($startup.officialBrandPainted -ne $true){throw 'Official startup branding not painted.'}
    $brandPath=Join-Path $probe 'windows-startup-brand.png'
    if(-not (Test-Path $brandPath)){throw 'Actual startup cover capture missing.'}
    Add-Type -AssemblyName System.Drawing
    $brand=[System.Drawing.Bitmap]::new($brandPath)
    try{
        if($brand.Width -lt 300 -or $brand.Height -lt 200){throw 'Startup branding capture too small.'}
        $brandColors=[System.Collections.Generic.HashSet[int]]::new()
        for($yy=[int]($brand.Height*.3);$yy -lt ($brand.Height*.8);$yy+=3){
          for($xx=[int]($brand.Width*.25);$xx -lt ($brand.Width*.75);$xx+=3){[void]$brandColors.Add($brand.GetPixel($xx,$yy).ToArgb())}
        }
        if($brandColors.Count -lt 24){throw 'Startup branding capture blank.'}
        # The prior color-count check passed the visibly corrupt purple block.
        # Compare the actual studio-mark pixels against the official RGBA source.
        $reference=Join-Path (Split-Path $PSScriptRoot -Parent) 'branding/michels_lab_mark.png'
        $productMark=Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts/startup-reference/michels_life_startup.png'
        Assert-MlvStartupStudioMark -Capture $brand -ReferencePath $reference -Dpi ([int]$startup.startupBrandDpi) -ProductMarkPath $productMark -Language en
        $report.startup_brand_capture=[ordered]@{path='windows-startup-brand.png';sha256=(Get-FileHash $brandPath -Algorithm SHA256).Hash.ToLowerInvariant();width=$brand.Width;height=$brand.Height;capture_method='native-composited-screen';layout='horizontal-v3-equal';language='en';dpi=[int]$startup.startupBrandDpi}
    }finally{$brand.Dispose()}
    Copy-Item $brandPath (Join-Path $out 'windows-startup-brand.png')
    $compactBrandPath=Join-Path $probe 'windows-startup-brand-compact.png'
    if(-not(Test-Path -LiteralPath $compactBrandPath)){throw 'Actual compact native startup capture missing.'}
    $compactBrand=[System.Drawing.Bitmap]::new($compactBrandPath)
    try{
        if(($report.startup_brand_capture.width-$compactBrand.Width) -lt 24 -or ($report.startup_brand_capture.height-$compactBrand.Height) -lt 24){
            throw 'Startup capture is not a distinct compact native viewport.'
        }
        Assert-MlvStartupStudioMark -Capture $compactBrand -ReferencePath $reference -Dpi ([int]$startup.startupCompactBrandDpi) -ProductMarkPath $productMark -Language en
        $compactHash=(Get-FileHash $compactBrandPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if($compactHash -eq $report.startup_brand_capture.sha256){throw 'Duplicate startup render.'}
        $report.startup_brand_compact_capture=[ordered]@{path='windows-startup-brand-compact.png';sha256=$compactHash;width=$compactBrand.Width;height=$compactBrand.Height;capture_method='native-composited-screen';layout='horizontal-v3-equal';language='en';dpi=[int]$startup.startupCompactBrandDpi}
    }finally{$compactBrand.Dispose()}
    Copy-Item $compactBrandPath (Join-Path $out 'windows-startup-brand-compact.png')
    if($checks -notcontains 'visible-focus-music-transport-with-advanced-closed' -or $checks -notcontains 'native-floating-focus-text-fit-and-music-control'){throw 'Owner music control checks missing.'}
    if($checks -notcontains 'native-mini-distinct-transport-and-stale-command-rejected'){throw 'Native mini transport/command safety evidence missing.'}
    if($checks -notcontains 'native-mini-close-checkpoint-suspension-preserves-session'){throw 'Native mini close checkpoint interaction evidence missing.'}
    if($checks -notcontains 'native-board-catalog-damaged-neighbor-cancel'){throw 'Native damaged board catalog and cancel evidence missing.'}
    if($checks -notcontains 'native-floating-focus-pause-resume-dismiss-restore-hide' -or $checks -notcontains 'native-floating-focus-close-keeps-app-and-session'){throw 'Native mini focus acceptance missing.'}
    $miniPath=Join-Path $probe 'windows-mini-pomodoro.png'
    if(-not (Test-Path $miniPath)){throw 'Actual native floating timer capture missing.'}
    Add-Type -AssemblyName System.Drawing
    $miniBitmap=New-Object System.Drawing.Bitmap($miniPath)
    try {
        if($miniBitmap.Width -lt 280 -or $miniBitmap.Height -lt 120){throw 'Mini timer capture size invalid.'}
        $colors=New-Object 'System.Collections.Generic.HashSet[int]'
        for($y=8;$y -lt ($miniBitmap.Height-8);$y+=4){for($x=8;$x -lt ($miniBitmap.Width-8);$x+=4){[void]$colors.Add($miniBitmap.GetPixel($x,$y).ToArgb())}}
        if($colors.Count -lt 24){throw 'Mini timer capture visually blank.'}
        # Reject a screenshot of another foreground window: the branded
        # navy panel and cyan focus controls must actually be on screen.
        $navy=0;$cyan=0
        for($y=8;$y -lt ($miniBitmap.Height-8);$y+=3){for($x=8;$x -lt ($miniBitmap.Width-8);$x+=3){
            $pixel=$miniBitmap.GetPixel($x,$y)
            if([Math]::Abs($pixel.R-16) -le 5 -and [Math]::Abs($pixel.G-23) -le 5 -and [Math]::Abs($pixel.B-40) -le 5){$navy++}
            if($pixel.R -ge 90 -and $pixel.R -le 145 -and $pixel.G -ge 210 -and $pixel.B -ge 230){$cyan++}
        }}
        if($navy -lt 100 -or $cyan -lt 40){throw 'Actual mini brand colors absent from composed capture.'}
        $report.mini_capture=[ordered]@{path='windows-mini-pomodoro.png';sha256=(Get-FileHash $miniPath -Algorithm SHA256).Hash.ToLowerInvariant();width=$miniBitmap.Width;height=$miniBitmap.Height;capture_method='native-composited-screen'}
    } finally {$miniBitmap.Dispose()}
    Copy-Item $miniPath (Join-Path $out 'windows-mini-pomodoro.png')
    if($checks -notcontains 'native-focus-completion-visible-while-hidden' -or $checks -notcontains 'native-focus-completion-single-event-and-break-distinction'){throw 'Native completion notice acceptance missing.'}
    $noticePath=Join-Path $probe 'windows-focus-completion.png'
    if(-not (Test-Path $noticePath)){throw 'Actual completion notice capture missing.'}
    $noticeBitmap=[System.Drawing.Bitmap]::new($noticePath)
    try{
        if($noticeBitmap.Width -lt 320 -or $noticeBitmap.Height -lt 135){throw 'Completion notice capture size invalid.'}
        $noticeColors=[System.Collections.Generic.HashSet[int]]::new()
        for($y=0;$y -lt $noticeBitmap.Height;$y+=3){for($x=0;$x -lt $noticeBitmap.Width;$x+=3){[void]$noticeColors.Add($noticeBitmap.GetPixel($x,$y).ToArgb())}}
        if($noticeColors.Count -lt 24){throw 'Completion notice capture visually blank.'}
        $report.focus_completion_capture=[ordered]@{path='windows-focus-completion.png';sha256=(Get-FileHash $noticePath -Algorithm SHA256).Hash.ToLowerInvariant();width=$noticeBitmap.Width;height=$noticeBitmap.Height;capture_method='native-composited-screen'}
    }finally{$noticeBitmap.Dispose()}
    Copy-Item $noticePath (Join-Path $out 'windows-focus-completion.png')
    if($checks -notcontains 'fresh-onboarding-confirmed-and-persisted' -or $checks -notcontains 'synthetic-alarm-created' -or $checks -notcontains 'synthetic-alarm-persisted-after-reload'){throw 'Synthetic data reload evidence absent.'}
    foreach($checkpoint in @('native-inactive-account-vaults-archived','native-inactive-account-vaults-survive-clean','native-recovery-two-verified-generations','native-recovery-preference-only-resume','native-recovery-first-write-two-generations','native-recovery-domain-records-restored','native-recovery-exact-content-selection-and-export','native-device-alarm-external-roundtrip-disabled-idempotent','native-device-alarm-schedule-dialog-compact-cancel-export-import','native-device-alarm-local-copy-explicit-cancel-and-consent','native-device-alarm-stale-consent-rejected','native-webview-storage-clean-freezes-recovery','native-recovery-canonical-restore-and-reload','native-device-alarm-recovery-disabled-and-reloaded','native-device-alarm-archive-recovery-idempotent','native-recovery-stale-confirmation-rejected','native-recovery-confirmed-resume-rotates-and-reloads','native-recovery-verified-staging-before-interruption','native-recovery-close-checkpoint-verifies-both-stores','native-recovery-board-dialog-cancel-restore-safety-point','native-recovery-resume-warning-default-no-explicit-yes','native-recovery-exit-warning-default-no-explicit-yes','native-save-hint-checkpoint-without-periodic-flush','native-device-audio-import-and-legacy-migration','native-device-audio-idb-clean-recovery','native-device-audio-archive-cancel-keeps-selected','native-device-audio-archive-first-restore-verified','native-device-audio-archive-confirm-cancel-restore','native-device-audio-archive-reuses-generations-and-keeps-schedules','native-device-alarm-damaged-selection-explicit-recovery','native-device-audio-same-metadata-conflicts-preserved','native-device-focus-damaged-neighbor-isolated','native-device-focus-export-dialog-cancel-save-verified','native-device-alarm-export-dialog-cancel-save-verified','native-device-language-explicit-choice-persisted','native-device-language-localstorage-clean-recovery')){
        if($checks -notcontains $checkpoint){throw ('Native recovery evidence missing: '+$checkpoint)}
    }
    Add-Type -AssemblyName System.Drawing
    $captures=@($result.captures)
    if($captures.Count -ne 4){throw 'Incomplete native image set.'}
    $slots=New-Object 'System.Collections.Generic.HashSet[string]'
    foreach($c in $captures){
        if($c.path -cne ("windows-"+$c.viewport+"-"+$c.surface+".png") -or -not $slots.Add($c.path)){throw 'Duplicate or inconsistent native capture slot.'}
        if($c.capture_method -ne 'native-webview2-capturepreview' -or $c.pid -ne $p.Id -or $c.hwnd -eq 0 -or $c.path -notmatch '^windows-(wide|compact)-(home|about)\.png$'){throw 'Invalid native image provenance.'}
        $file=Join-Path $probe $c.path
        if((Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -cne $c.sha256){throw 'Native screenshot hash mismatch.'}
        $bitmap=New-Object System.Drawing.Bitmap($file)
        try {
            if($bitmap.Width -ne $c.width -or $bitmap.Height -ne $c.height){throw 'Native screenshot size mismatch.'}
            $colors=New-Object 'System.Collections.Generic.HashSet[int]'
            for($yy=80;$yy -lt ($bitmap.Height-40);$yy+=17){for($xx=[int]($bitmap.Width*0.33);$xx -lt ($bitmap.Width-30);$xx+=17){[void]$colors.Add($bitmap.GetPixel($xx,$yy).ToArgb())}}
            if($colors.Count -lt 24){throw 'Native content area blank or uniform.'}
        } finally {$bitmap.Dispose()}
        Copy-Item $file (Join-Path $out $c.path)
    }
    if(@($captures|ForEach-Object {$_.sha256}|Select-Object -Unique).Count -ne 4){throw 'Duplicate native image hashes.'}
    $wide=@($captures|Where-Object {$_.viewport -eq 'wide'})
    $compact=@($captures|Where-Object {$_.viewport -eq 'compact'})
    if($wide.Count -ne 2 -or $compact.Count -ne 2 -or
       $wide[0].width -ne $wide[1].width -or $wide[0].height -ne $wide[1].height -or
       $compact[0].width -ne $compact[1].width -or $compact[0].height -ne $compact[1].height -or
       ($wide[0].width-$compact[0].width) -lt 24 -or ($wide[0].height-$compact[0].height) -lt 24){throw 'Native captures lack two consistent distinct window sizes.'}
    if(@($result.resize_metrics).Count -ne 2){throw 'Native resize metrics missing.'}
    $report.captures=$captures
    # Full profile removal only after the first installed process has exited,
    # only under the freshly allocated synthetic probe, never real AppData.
    if($result.pid -ne $p.Id -or $result.recovery_profile -cne 'synthetic-profile/WebView2Profile'){throw 'Recovery restart profile provenance missing.'}
    $profile=Join-Path $probe 'synthetic-profile\WebView2Profile'
    $profileParent=Split-Path $profile -Parent
    foreach($directory in @($probe,$profileParent,$profile)){
        $item=Get-Item -LiteralPath $directory -Force
        if(-not $item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Recovery restart profile redirected.'}
    }
    if(@(Get-ChildItem -LiteralPath $profile -Recurse -Force | Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0}).Count -ne 0){throw 'Recovery restart profile contains redirected entries.'}
    # Wait for WebView2 children to release files, without killing unrelated processes.
    for($attempt=0;$attempt -lt 20 -and (Test-Path -LiteralPath $profile);$attempt++){
        try{Remove-Item -LiteralPath $profile -Recurse -Force -ErrorAction Stop}catch{Start-Sleep -Milliseconds 500}
    }
    if(Test-Path -LiteralPath $profile){throw 'Full synthetic WebView2 profile removal failed.'}
    # New native-only candidate: simulate loss of just the previous language
    # generation after the exact synthetic process stopped. Move, never delete,
    # the fixture bytes. Production profiles and existing real data are excluded.
    $installedVersion=(Get-Item -LiteralPath $exe).VersionInfo
    $verifyLanguageRedundancy=$installedVersion.FileMajorPart -eq 3 -and $installedVersion.FileMinorPart -eq 0 -and $installedVersion.FileBuildPart -ge 244
    function Get-SyntheticLanguageHash([string]$Path){
        $item=Get-Item -LiteralPath $Path -Force
        if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.Length -lt 1 -or $item.Length -gt 1024){throw 'Synthetic language generation invalid.'}
        return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    if($verifyLanguageRedundancy){
        if(-not $p.HasExited){throw 'Language cleaner fixture requires terminated original process.'}
        $languageDir=Join-Path $probe 'synthetic-device-preferences'
        $languageDirItem=Get-Item -LiteralPath $languageDir -Force
        if(-not $languageDirItem.PSIsContainer -or ($languageDirItem.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Synthetic language directory redirected.'}
        $languageActive=Join-Path $languageDir 'language.json'
        $languagePrevious=Join-Path $languageDir 'language.previous.json'
        $languageHeld=Join-Path $languageDir 'language.previous.fixture-held.json'
        if(Test-Path -LiteralPath $languageHeld){throw 'Synthetic held copy already exists.'}
        $languageActiveHash=Get-SyntheticLanguageHash $languageActive
        $languagePreviousHash=Get-SyntheticLanguageHash $languagePrevious
        [IO.File]::Move($languagePrevious,$languageHeld)
        if((Test-Path -LiteralPath $languagePrevious) -or (Get-SyntheticLanguageHash $languageHeld) -cne $languagePreviousHash){throw 'Synthetic language redundancy loss not established.'}
    }
    $firstPid=$p.Id;$p.Dispose();$p=$null
    $p=Start-Process -FilePath $exe -ArgumentList @('--native-recovery-restart-probe',('"' + $probe + '"')) -PassThru
    if(-not $p.WaitForExit(240000)){throw 'Native profile restart timed out.'}
    $restartPath=Join-Path $probe 'restart-result.json'
    if(-not (Test-Path -LiteralPath $restartPath)){throw 'Native restart result missing.'}
    $restart=Get-Content -LiteralPath $restartPath -Raw | ConvertFrom-Json
    if($p.ExitCode -ne 0 -or $restart.status -ne 'PASS' -or $restart.pid -ne $p.Id -or $restart.pid -eq $firstPid -or
        $restart.onboarding_confirmed -ne $true -or $restart.unexpected_dialog -ne $false){throw ('Native restart failed: '+$restart.error)}
    $restartChecks=@('native-inactive-account-vaults-survive-full-profile-restart','native-full-profile-restart-preserves-generations','native-full-profile-restart-restores-and-reloads','native-device-audio-full-profile-restart','native-device-language-full-profile-restart','native-interrupted-write-recovery-after-forced-process-stop')
    if(@($restart.checks).Count -ne $restartChecks.Count -or @($restartChecks|Where-Object {$restart.checks -notcontains $_}).Count -ne 0){throw 'Native restart checkpoint evidence missing.'}
    if(-not (Test-Path -LiteralPath $profile)){throw 'Restart did not recreate synthetic WebView2 profile.'}
    if($verifyLanguageRedundancy){
        $activeAfter=Get-SyntheticLanguageHash $languageActive
        $previousAfter=Get-SyntheticLanguageHash $languagePrevious
        $heldAfter=Get-SyntheticLanguageHash $languageHeld
        if($activeAfter -cne $languageActiveHash -or $previousAfter -cne $languageActiveHash -or $heldAfter -cne $languagePreviousHash){throw 'Actual restarted app failed verified language redundancy reseed.'}
        $report.language_redundancy=[ordered]@{missing_before_restart=$true;active_before_sha256=$languageActiveHash;active_after_sha256=$activeAfter;reseeded_sha256=$previousAfter;held_before_sha256=$languagePreviousHash;held_after_sha256=$heldAfter}
        Write-Host 'NATIVE_LANGUAGE_REDUNDANCY_PASS: missing previous recreated by installed restart; active and held copies unchanged.'
    }
    $report.recovery_restart=[ordered]@{first_pid=$firstPid;second_pid=$p.Id;profile_removed_before_restart=$true;profile_recreated=$true;checks=$restartChecks}
    $checks+=@($restartChecks)
    $report.checks=$checks
    # Exercise the SAME installed payload after a real Spanish-language Setup.
    # All writes are confined to a disposable hosted runner and fresh probe root.
    $p.Dispose();$p=$null
    $installDir=Split-Path $exe -Parent
    $install=Start-Process -FilePath $setup -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/CURRENTUSER','/LANG=spanish',('/DIR="'+$installDir+'"')) -PassThru
    try{
        if(-not $install.WaitForExit(60000)){try{$install.Kill()}catch{};throw 'Spanish Setup timed out.'}
        if($install.ExitCode -ne 0){throw 'Spanish Setup failed.'}
    }finally{$install.Dispose()}
    if((Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant() -cne $report.installed_executable_sha256){throw 'Spanish installer payload changed.'}
    $spanishProbe=Join-Path $root ('mlv-native-probe-'+[guid]::NewGuid().ToString('N'))
    $p=Start-Process -FilePath $exe -ArgumentList @('--native-startup-brand-probe',('"'+$spanishProbe+'"')) -PassThru
    if(-not $p.WaitForExit(120000)){throw 'Spanish native startup probe timed out.'}
    $spanish=Get-Content -LiteralPath (Join-Path $spanishProbe 'startup-only-result.json') -Raw | ConvertFrom-Json
    $sm=$spanish.startup_metrics
    if($p.ExitCode -ne 0 -or $spanish.status -cne 'PASS' -or $spanish.pid -ne $p.Id -or $spanish.pid -eq $firstPid -or $spanish.pid -eq $report.recovery_restart.second_pid -or
       $sm.installLanguage -cne 'es' -or $sm.developerCredit -cne 'Desarrollado por' -or $sm.coverPainted -ne $true -or $sm.coverFrontmostBeforeNavigation -ne $true -or $sm.defaultBackgroundMatched -ne $true -or $sm.compositorFrameVerified -ne $true -or $sm.releasedAfterReady -ne $true -or $sm.coverDisposed -ne $true -or $sm.officialBrandPainted -ne $true -or $sm.elapsedMs -le 0){
        throw ('Spanish native startup failed: '+$spanish.error)
    }
    $spanishRecords=@()
    foreach($slot in @(@{source='windows-startup-brand.png';target='windows-startup-brand-es.png';dpi=[int]$sm.startupBrandDpi},@{source='windows-startup-brand-compact.png';target='windows-startup-brand-es-compact.png';dpi=[int]$sm.startupCompactBrandDpi})){
        $path=Join-Path $spanishProbe $slot.source
        $bitmap=[System.Drawing.Bitmap]::new($path)
        try{
            Assert-MlvStartupStudioMark -Capture $bitmap -ReferencePath $reference -Dpi $slot.dpi -ProductMarkPath $productMark -Language es
            $spanishRecords+=@([ordered]@{path=$slot.target;sha256=(Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant();width=$bitmap.Width;height=$bitmap.Height;capture_method='native-composited-screen';layout='horizontal-v3-equal';language='es';dpi=$slot.dpi})
        }finally{$bitmap.Dispose()}
        Copy-Item $path (Join-Path $out $slot.target)
    }
    if(($spanishRecords[0].width-$spanishRecords[1].width) -lt 24 -or ($spanishRecords[0].height-$spanishRecords[1].height) -lt 24){throw 'Spanish compact capture not distinct.'}
    $allBrand=@($report.startup_brand_capture,$report.startup_brand_compact_capture)+$spanishRecords
    if(@($allBrand|ForEach-Object {$_.sha256}|Select-Object -Unique).Count -ne 4){throw 'Duplicate bilingual startup captures.'}
    $report.startup_brand_spanish_capture=$spanishRecords[0]
    $report.startup_brand_spanish_compact_capture=$spanishRecords[1]
    $report.startup_spanish_metrics=$sm
    $report.status='PASS'
    Write-Host 'NATIVE_WINDOWS_WEBVIEW2_PASS: installed executable, four actual native renders and synthetic alarm reload.'
} finally {
    $report | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $out 'manifest.json') -Encoding UTF8
    if($null -ne $p){try{if(-not $p.HasExited){Stop-Process -Id $p.Id -Force;$p.WaitForExit(5000)|Out-Null}}finally{$p.Dispose()}}
    # Never upload the synthetic WebView profile or any private data.
}
