# Negative transition and actual parser regression. No installer or app runs.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$scriptPath=Join-Path $PSScriptRoot 'windows_upgrade_smoke.ps1'
$tokens=$null;$errors=$null
[void][System.Management.Automation.Language.Parser]::ParseFile($scriptPath,[ref]$tokens,[ref]$errors)
if($errors.Count){throw ('Upgrade PowerShell parse failed: '+($errors.Message -join '; '))}
if($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true'){throw 'Hosted CI fixture only.'}
$sha=(git rev-parse HEAD).Trim()
if($LASTEXITCODE -ne 0){throw 'Missing checkout identity.'}
$originalTemp=$env:RUNNER_TEMP
$fixture=Join-Path $originalTemp ('upgrade-contract-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $fixture | Out-Null
try{
    $env:RUNNER_TEMP=$fixture
    $package=Join-Path $fixture 'package'
    New-Item -ItemType Directory $package | Out-Null
    $sha | Set-Content (Join-Path $package 'windows-source-sha.txt')
    $root=Join-Path $fixture ('mlv-upgrade-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory $root | Out-Null
    $statePath=Join-Path $fixture ('mlv-upgrade-state-'+$sha+'.json')
    $state=[ordered]@{schema='michelslab-windows-upgrade-private-state-v1';source=$sha;version='3.0.238';completed='prior-install';root=$root;report=@{schema='michelslab-windows-upgrade-v1';status='FAIL';source_commit=$sha;from_version='3.0.237';to_version='3.0.238'};snapshot=$null}
    function Reject([string]$Phase,[string]$Expected){
        $output=& pwsh -NoProfile -NonInteractive -File $scriptPath -Phase $Phase -PackageDir $package -Version '3.0.238' -SourceSha $sha -OutputDir (Join-Path $fixture 'evidence') -PriorInputDir $package 2>&1
        if($LASTEXITCODE -eq 0 -or (($output|Out-String) -notmatch [regex]::Escape($Expected))){throw "Expected closed transition: $Phase / $Expected"}
    }
    function Save-State{$state | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $statePath}
    Save-State
    Reject 'candidate-install' 'Upgrade phase order or identity mismatch.'
    Reject 'prior-install' 'Upgrade phase state already exists.'
    $state.completed='prior-launch';$state.source=('a'*40);Save-State
    Reject 'candidate-install' 'Upgrade phase order or identity mismatch.'
    $state.source=$sha;$state.root=$package;Save-State
    Reject 'candidate-install' 'Invalid private upgrade workspace.'
    $state.root=$root;$state.report.status='PASS';Save-State
    Reject 'candidate-install' 'Invalid prior phase receipt.'
    $state.report.status='FAIL';Save-State
    Reject 'candidate-install' 'Missing verified prior profile snapshot.'
    Write-Host 'PASS: PowerShell parser plus six fail-closed upgrade phase transitions.'
}finally{
    $env:RUNNER_TEMP=$originalTemp
    Remove-Item -LiteralPath $fixture -Recurse -Force
}
