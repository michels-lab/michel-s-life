namespace MichelsLife;

// Pure policy shared by the installed synthetic driver and its regression suite.
// Explorer file-name ComboBox (cmb13) and classic edt1 are semantic anchors.
// Edit IDs are local to their parent; 1001 can also occur in other controls.
internal static class NativeFilenameControl
{
    internal const int FilenameCombo=0x047c,ClassicEdit=0x0480,ModernEdit=1001;
    internal readonly record struct Candidate(nint Handle,int Id,bool InFilenameHost,bool Eligible);
    internal static nint Select(IEnumerable<Candidate> candidates)
    {
        var items=candidates.Where(x=>x.Eligible&&x.Handle!=0).GroupBy(x=>x.Handle).Select(g=>g.First()).ToArray();
        var anchored=items.Where(x=>x.InFilenameHost||x.Id==ClassicEdit).ToArray();
        if(anchored.Length!=0)return anchored.Length==1?anchored[0].Handle:0;
        var legacy=items.Where(x=>x.Id==ModernEdit).ToArray();
        return legacy.Length==1?legacy[0].Handle:0;
    }
}
