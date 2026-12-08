param(
    [Parameter(Mandatory=$true)][string]$ExePath,
    [Parameter(Mandatory=$true)][string]$SetupPath,
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [Parameter(Mandatory=$true)][string]$SourceSha
)
$ErrorActionPreference='Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'Native UI capture requires disposable hosted CI; never capture a personal desktop.'
}
if ($SourceSha -notmatch '^[0-9a-f]{40}$' -or (git rev-parse HEAD).Trim() -cne $SourceSha) { throw 'Native visual source mismatch.' }
$exe=(Resolve-Path $ExePath).Path
$setup=(Resolve-Path $SetupPath).Path
$root=[IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\')+'\'
if (-not $exe.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($exe) -ne 'MichelsLife.exe') {
    throw 'Native visual proof requires the installed CI executable.'
}
if (Get-Process -Name MichelsLife -ErrorAction SilentlyContinue) { throw 'Another Michel''s Life process is running.' }
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$out=(Resolve-Path $OutputDir).Path
$captures=New-Object System.Collections.Generic.List[object]
$report=[ordered]@{schema='michelslab-windows-native-uia-v1';source_commit=$SourceSha;setup_sha256=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant();installed_executable_sha256=(Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant();status='FAIL';captures=@()}
$p=$null
try {
    Add-Type -AssemblyName UIAutomationClient
    Add-Type -AssemblyName UIAutomationTypes
    Add-Type -AssemblyName WindowsBase
    Add-Type -AssemblyName System.Drawing
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MlvNativeVisual {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int height,bool repaint);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
}
'@
    $p=Start-Process -FilePath $exe -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 400
        $p.Refresh()
        if($p.HasExited){throw 'Installed visual host exited.'}
        $hwnd=$p.MainWindowHandle
    } until($hwnd -ne 0 -or [DateTime]::UtcNow -ge $deadline)
    if($hwnd -eq 0){throw 'Installed visual host has no window.'}
    function Get-NativeElements {
        $p.Refresh()
        if($p.HasExited -or $p.MainWindowHandle -ne $hwnd){throw 'Original installed window lost.'}
        $rootElement=[System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
        $rootElement.FindAll([System.Windows.Automation.TreeScope]::Descendants,[System.Windows.Automation.Condition]::TrueCondition)
    }
    function Find-NativeButton([string]$Pattern,[int]$Seconds=25,[switch]$Optional) {
        $end=[DateTime]::UtcNow.AddSeconds($Seconds)
        do {
            $matches=@(Get-NativeElements | Where-Object {
                try { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and $_.Current.IsEnabled -and -not $_.Current.IsOffscreen -and $_.Current.Name -match $Pattern } catch { $false }
            })
            if($matches.Count -eq 1){return $matches[0]}
            Start-Sleep -Milliseconds 500
        } until([DateTime]::UtcNow -ge $end)
        if($Optional -and $matches.Count -eq 0){return $null}
        throw ('Native visible button unavailable or ambiguous: '+$Pattern)
    }
    function Invoke-NativeButton($Button) {
        $pattern=$Button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $pattern.Invoke()
        Start-Sleep -Milliseconds 900
    }
    function Require-NativeText([string[]]$Patterns) {
        $end=[DateTime]::UtcNow.AddSeconds(25)
        do {
            $names=@(Get-NativeElements | ForEach-Object { try { if(-not $_.Current.IsOffscreen){$_.Current.Name} } catch {} })
            $missing=@($Patterns | Where-Object { $pattern=$_; -not ($names | Where-Object {$_ -match $pattern} | Select-Object -First 1) })
            if($missing.Count -eq 0){return}
            Start-Sleep -Milliseconds 500
        } until([DateTime]::UtcNow -ge $end)
        throw 'Required native UI content was not visible.'
    }
    function Capture-NativeWindow([string]$Surface,[string]$Viewport) {
        $p.Refresh()
        if($p.HasExited -or $p.MainWindowHandle -ne $hwnd -or -not [MlvNativeVisual]::IsWindowVisible($hwnd) -or [MlvNativeVisual]::IsIconic($hwnd)){throw 'Native screenshot target invalid.'}
        $rect=New-Object MlvNativeVisual+Rect
        if(-not [MlvNativeVisual]::GetWindowRect($hwnd,[ref]$rect)){throw 'Window rectangle unavailable.'}
        $width=$rect.Right-$rect.Left; $height=$rect.Bottom-$rect.Top
        if($width -lt 640 -or $height -lt 480 -or $width -gt 3000 -or $height -gt 2000){throw 'Native rectangle out of range.'}
        $bitmap=New-Object System.Drawing.Bitmap($width,$height)
        $graphics=[System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $dc=$graphics.GetHdc()
            try { if(-not [MlvNativeVisual]::PrintWindow($hwnd,$dc,2)){throw 'Native HWND render failed.'} }
            finally {$graphics.ReleaseHdc($dc)}
            $colors=New-Object 'System.Collections.Generic.HashSet[int]'
            for($yy=50;$yy -lt ($height-40);$yy+=17){for($xx=20;$xx -lt ($width-20);$xx+=17){[void]$colors.Add($bitmap.GetPixel($xx,$yy).ToArgb())}}
            if($colors.Count -lt 32){throw 'Native screenshot blank or uniform.'}
            $contentColors=New-Object 'System.Collections.Generic.HashSet[int]'
            for($yy=100;$yy -lt ($height-70);$yy+=17){for($xx=[int]($width*0.33);$xx -lt ($width-40);$xx+=17){[void]$contentColors.Add($bitmap.GetPixel($xx,$yy).ToArgb())}}
            if($contentColors.Count -lt 24){throw 'Native content area is blank or uniform.'}
            $name="windows-$Viewport-$Surface.png"
            $file=Join-Path $out $name
            $bitmap.Save($file,[System.Drawing.Imaging.ImageFormat]::Png)
            $captures.Add([ordered]@{surface=$Surface;viewport=$Viewport;path=$name;width=$width;height=$height;sha256=(Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant();capture_method='native-hwnd-printwindow';pid=$p.Id;hwnd=$hwnd.ToInt64()})
        } finally {$graphics.Dispose();$bitmap.Dispose()}
    }
    $empty=Find-NativeButton '(?i)^(Start empty|Empezar desde cero|Comenzar desde cero|Iniciar vac[ií]o|Empezar vac[ií]o)$' 25 -Optional
    if($null -ne $empty){Invoke-NativeButton $empty}
    [void][MlvNativeVisual]::ShowWindow($hwnd,9)
    foreach($size in @(@{id='wide';w=1500;h=950},@{id='compact';w=1200;h=800})){
        if(-not [MlvNativeVisual]::MoveWindow($hwnd,0,0,$size.w,$size.h,$true)){throw 'Native resize failed.'}
        Start-Sleep -Milliseconds 800
        Invoke-NativeButton (Find-NativeButton '(?i)(^|[^\p{L}])(Today|Hoy|Home|Inicio|Dashboard|Panel)$')
        Require-NativeText @('(?i)(Today|Hoy|Home|Inicio|Dashboard|Panel)','(?i)(Missions|Misiones)')
        Capture-NativeWindow 'home' $size.id
        Invoke-NativeButton (Find-NativeButton '(?i)(^|[^\p{L}])(Settings|Ajustes|Configuraci[oó]n)$')
        Invoke-NativeButton (Find-NativeButton '(?i)(^|[^\p{L}])(About|Acerca de)$')
        Require-NativeText @('Michel Duarte','Michel.{0,3}s Lab','Instagram','GitHub')
        Capture-NativeWindow 'about' $size.id
    }
    if($captures.Count -ne 4 -or @($captures | ForEach-Object {"$($_.width)x$($_.height)"} | Select-Object -Unique).Count -lt 2){throw 'Incomplete distinct native visual evidence.'}
    if(@($captures | ForEach-Object {$_.sha256} | Select-Object -Unique).Count -ne 4){throw 'Duplicate native screenshots.'}
    $report.status='PASS'
    Write-Host 'NATIVE_WINDOWS_UIA_PASS: four actual installed HWND renders at two sizes; no remote debugging enabled.'
} finally {
    $report.captures=@($captures.ToArray())
    $report | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $out 'manifest.json') -Encoding UTF8
    if($null -ne $p){try{if(-not $p.HasExited){Stop-Process -Id $p.Id -Force; $p.WaitForExit(5000)|Out-Null}}finally{$p.Dispose()}}
}
