using System.Drawing;
using System.Windows.Forms;
using MichelsLife;

internal static class Program
{
    private static int count;
    private static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException(label);
        count++;
    }

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var mini=new NativeFocusMini.MiniWindow(null);
        mini.Show();
        Application.DoEvents();
        var baseline=new Dictionary<Control,Rectangle>();
        foreach(int dpi in new[]{96,120,144,120,96})
        {
            mini.ApplyLayout(dpi);
            Check(mini.ClientSize==new Size((int)Math.Round(360*dpi/96.0),(int)Math.Round(218*dpi/96.0)),"logical dimensions at "+dpi);
            foreach(bool spanish in new[]{true,false})
            foreach(string mode in new[]{"work","break"})
            foreach(string status in new[]{"running","paused"})
            foreach(bool playing in new[]{true,false})
            {
                mini.Render(new NativeFocusMini.Snapshot(status,mode,10800,10800,spanish,"Synthetic long track name for ellipsis",playing,true,true,"phase","music"));
                Application.DoEvents();
                Check(mini.Clock.Text=="180:00","maximum clock");
                Check(mini.TextFits(),$"text fits at {dpi} dpi; es={spanish}; mode={mode}; status={status}; playing={playing}");
                Check(mini.Previous.Text=="‹"&&mini.Next.Text=="›","distinct transport");
                Check(mini.Previous.AccessibleName==(spanish?"Pista anterior":"Previous track")&&mini.Next.AccessibleName==(spanish?"Pista siguiente":"Next track"),"localized accessibility");
            }
            var controls=mini.Controls.Cast<Control>().ToArray();
            foreach(var c in controls)Check(mini.ClientRectangle.Contains(c.Bounds),"control within client area");
            for(int i=0;i<controls.Length;i++)
            for(int j=i+1;j<controls.Length;j++)
                Check(!controls[i].Bounds.IntersectsWith(controls[j].Bounds),"controls do not overlap");
            if(dpi==96)
            {
                if(baseline.Count==0)foreach(var c in controls)baseline.Add(c,c.Bounds);
                else foreach(var c in controls)Check(baseline[c]==c.Bounds,"no cumulative layout drift");
            }
        }
        var leftMonitor=new Rectangle(-1600,-100,1600,1000);
        Check(NativeFocusMini.ClampToWorkArea(new Point(-1800,1000),new Size(540,327),leftMonitor)==new Point(-1600,573),"negative monitor coordinates");
        Check(NativeFocusMini.ClampToWorkArea(new Point(300,300),new Size(540,327),new Rectangle(10,20,320,200))==new Point(10,20),"oversized window anchors in small work area");
        Check(NativeFocusMini.ClampToWorkArea(new Point(100,200),new Size(360,218),new Rectangle(0,0,1280,800))==new Point(100,200),"valid drag position retained");
        mini.SuspendCommands();
        Check(!mini.Toggle.Enabled&&!mini.MusicToggle.Enabled&&!mini.Previous.Enabled&&!mini.Next.Enabled,"all command controls disabled until reconciliation");
        var tokenFixture=new NativeFocusMini.Snapshot("running","work",60,60,true,"",false,true,true,"phase-unique","[\"__PHASE__\",false,true]");
        mini.Render(tokenFixture);
        Check(mini.Toggle.Enabled&&mini.MusicToggle.Enabled&&mini.Previous.Enabled&&mini.Next.Enabled,"authoritative snapshot restores controls");
        mini.SuspendCommands();
        mini.Render(tokenFixture with {MusicAvailable=false,CanNavigate=false});
        Check(mini.Toggle.Enabled&&!mini.MusicToggle.Enabled&&!mini.Previous.Enabled&&!mini.Next.Enabled,"unavailable audio remains disabled after reconciliation");
        var guarded=NativeFocusMini.GuardedScript(tokenFixture,NativeFocusMini.MusicNextScript,true);
        Check(guarded.Contains(System.Text.Json.JsonSerializer.Serialize(tokenFixture.MusicStamp),StringComparison.Ordinal),"template substitutions never rewrite custom music stamp");
        Check(guarded.Contains(System.Text.Json.JsonSerializer.Serialize(tokenFixture.PhaseStamp),StringComparison.Ordinal),"phase stamp independently serialized");
        Console.WriteLine($"PASS: {count} actual WinForms control checks; synthetic 96/120/144 DPI layout, not physical monitor DPI acceptance");
    }
}
