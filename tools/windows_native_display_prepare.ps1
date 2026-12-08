param([Parameter(Mandatory=$true)][string]$EvidencePath)
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Disposable hosted CI required.'}
$parent=Split-Path -Parent $EvidencePath
if($parent){New-Item -ItemType Directory -Force $parent | Out-Null}
$report=[ordered]@{schema='michelslab-native-display-preflight-v1';status='FAIL';initial=$null;final=$null;modes=@();attempts=@();stage='interop';failure=$null}
try {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MlvDisplay {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct Mode {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string DeviceName;
        public short SpecVersion,DriverVersion,Size,DriverExtra;
        public int Fields,PositionX,PositionY,Orientation,FixedOutput;
        public short Color,Duplex,YResolution,TTOption,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel,Width,Height,Flags,Frequency,ICMMethod,ICMIntent,MediaType,DitherType,Reserved1,Reserved2,PanningWidth,PanningHeight;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="EnumDisplaySettingsW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(IntPtr device,int index,ref Mode mode);
    public static bool ReadPrimaryMode(int index,ref Mode mode) { return EnumDisplaySettings(IntPtr.Zero,index,ref mode); }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsW")]
    public static extern int ChangeDisplaySettings(ref Mode mode,int flags);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    public static extern bool SystemParametersInfo(uint action,uint param,ref Rect rect,uint flags);
    public static Mode EmptyMode(){return new Mode{Size=(short)Marshal.SizeOf(typeof(Mode))};}
}
'@
    if([Runtime.InteropServices.Marshal]::SizeOf([type]'MlvDisplay+Mode') -ne 220){throw 'Unexpected Windows DEVMODE ABI.'}
    function Read-Display {
        $mode=[MlvDisplay]::EmptyMode()
        if(-not [MlvDisplay]::ReadPrimaryMode(-1,[ref]$mode)){throw 'Cannot read actual primary display mode.'}
        $area=New-Object 'MlvDisplay+Rect'
        if(-not [MlvDisplay]::SystemParametersInfo(0x30,0,[ref]$area,0)){throw 'Cannot read actual work area.'}
        [ordered]@{width=$mode.Width;height=$mode.Height;workWidth=($area.Right-$area.Left);workHeight=($area.Bottom-$area.Top)}
    }
    function Fits($d){return ($d.width -ge 1600 -and $d.height -ge 1000 -and $d.workWidth -ge 1500 -and $d.workHeight -ge 950)}
    $report.stage="read-primary-mode"
    $report.initial=Read-Display
    $report.final=$report.initial
    if(-not (Fits $report.initial)){
        $available=@()
        for($i=0;$i -lt 4096;$i++){
            $mode=[MlvDisplay]::EmptyMode()
            if(-not [MlvDisplay]::ReadPrimaryMode($i,[ref]$mode)){break}
            if($mode.Width -ge 1600 -and $mode.Height -ge 1000 -and $mode.BitsPerPel -ge 24 -and $mode.Width -le 2560 -and $mode.Height -le 1440){
                $available+= $mode
            }
        }
        $choices=@($available | Sort-Object @{Expression={if($_.Width -eq 1920 -and $_.Height -eq 1080){0}else{1}}},@{Expression={$_.Width*$_.Height}} | Group-Object Width,Height | ForEach-Object {$_.Group[0]})
        $report.modes=@($choices | ForEach-Object {@{width=$_.Width;height=$_.Height;bits=$_.BitsPerPel}})
        foreach($choice in $choices){
            $mode=$choice
            # Test first, then apply to this disposable session without persisting registry settings.
            $test=[MlvDisplay]::ChangeDisplaySettings([ref]$mode,2)
            $apply=$null
            if($test -eq 0){
                $apply=[MlvDisplay]::ChangeDisplaySettings([ref]$mode,0)
                if($apply -eq 0){
                    for($retry=0;$retry -lt 10;$retry++){
                        Start-Sleep -Milliseconds 500
                        $report.final=Read-Display
                        if(Fits $report.final){break}
                    }
                }
            }
            $report.attempts+=@{width=$choice.Width;height=$choice.Height;test=$test;apply=$apply}
            if(Fits $report.final){break}
        }
    }
    if(-not (Fits $report.final)){throw 'Hosted display cannot provide a real desktop work area of 1500x950; native visual gate remains blocked.'}
    $report.status='PASS'
    Write-Host 'NATIVE_DISPLAY_PREFLIGHT_PASS'
} catch {
    $report.failure=$_.Exception.GetType().Name+': '+$_.Exception.Message
    throw
} finally {
    $report | ConvertTo-Json -Depth 6 | Set-Content $EvidencePath -Encoding utf8
    Write-Host ($report | ConvertTo-Json -Depth 6 -Compress)
}
