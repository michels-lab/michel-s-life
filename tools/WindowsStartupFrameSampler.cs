using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Read only coarse, visible client-area colors of windows owned by the exact
// synthetic process. No screenshots, window titles, text or other app pixels
// are retained. A desktop/occluded window cannot produce accepted coverage.
public static class MlvStartupFrameSampler
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] private struct Point{public int X,Y;}
    private delegate bool EnumProc(IntPtr h,IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb,IntPtr state);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(IntPtr h,out uint key,out byte alpha,out uint flags);
    private static bool FullyTransparent(IntPtr h)
    {
        uint key,flags;byte alpha;
        return GetLayeredWindowAttributes(h,out key,out alpha,out flags)&&(flags&2)!=0&&alpha==0;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr h,string name);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest,int x,int y,int width,int height,IntPtr source,int sx,int sy,uint rop);
    public sealed class Frame
    {
        public string Kind {get;set;}
        public int Valid {get;set;}
        public int Distinct {get;set;}
        public bool CoverActive {get;set;}
    }
    public static Frame Sample(int pid)
    {
        IntPtr chosen=IntPtr.Zero;
        Rect bounds=new Rect();
        EnumWindows((h,_)=>{
            uint owner;
            GetWindowThreadProcessId(h,out owner);
            Rect r;
            if(owner!=(uint)pid||!IsWindowVisible(h)||IsIconic(h)||FullyTransparent(h)||!GetClientRect(h,out r)||
               r.Right-r.Left<300||r.Bottom-r.Top<200)return true;
            chosen=h;bounds=r;return false;
        },IntPtr.Zero);
        if(chosen==IntPtr.Zero)return null;
        var origin=new Point();
        if(!ClientToScreen(chosen,ref origin))return null;
        int width=bounds.Right-bounds.Left,height=bounds.Bottom-bounds.Top;
        if(width>3000||height>2000)return null;
        var dc=GetDC(IntPtr.Zero);
        if(dc==IntPtr.Zero)return null;
        IntPtr memory=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
        try
        {
            // One composed screen transfer per sample. Calling GetPixel on
            // the screen DC 96 times forced 96 compositor round trips and
            // produced ~2s gaps in the first baseline observation. All
            // subsequent reads are from this ephemeral memory DC.
            memory=CreateCompatibleDC(dc);
            if(memory==IntPtr.Zero)return null;
            bitmap=CreateCompatibleBitmap(dc,width,height);
            if(bitmap==IntPtr.Zero)return null;
            old=SelectObject(memory,bitmap);
            if(old==IntPtr.Zero||old==new IntPtr(-1))return null;
            if(!BitBlt(memory,0,0,width,height,dc,origin.X,origin.Y,0x40CC0020))return null;
            int valid=0,white=0,black=0;
            var colors=new HashSet<int>();
            const int cols=12,rows=8;
            for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
            {
                var p=new Point{X=origin.X+(int)((bounds.Right-bounds.Left)*(0.08+0.84*(x+0.5)/cols)),
                    Y=origin.Y+(int)((bounds.Bottom-bounds.Top)*(0.08+0.84*(y+0.5)/rows))};
                var at=WindowFromPoint(p);
                if(at==IntPtr.Zero||GetAncestor(at,2)!=chosen)continue;
                uint rgb=GetPixel(memory,p.X-origin.X,p.Y-origin.Y);
                if(rgb==0xffffffff)continue;
                int r=(int)(rgb&255),g=(int)((rgb>>8)&255),b=(int)((rgb>>16)&255);
                valid++;
                if(r>=245&&g>=245&&b>=245)white++;
                if(r<=8&&g<=8&&b<=8)black++;
                colors.Add((r>>4)<<8|(g>>4)<<4|(b>>4));
            }
            if(valid<cols*rows*0.75)return null;
            bool coverActive=GetProp(chosen,"MichelsLife.StartupCover.v1")!=IntPtr.Zero;
            string kind=white>=valid*0.95?"white":black>=valid*0.95?"black":coverActive?"cover":colors.Count>=6?"content":"cover";
            return new Frame{Kind=kind,Valid=valid,Distinct=colors.Count,CoverActive=coverActive};
        }
        finally{
            if(memory!=IntPtr.Zero&&old!=IntPtr.Zero&&old!=new IntPtr(-1))SelectObject(memory,old);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            if(memory!=IntPtr.Zero)DeleteDC(memory);
            ReleaseDC(IntPtr.Zero,dc);
        }
    }
}
