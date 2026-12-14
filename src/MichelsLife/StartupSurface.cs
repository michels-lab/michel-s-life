using System.Diagnostics;
using System.Drawing;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MichelsLife;

// Owner issue #251. The existing HTML loading cover cannot paint before the
// controller/document exists. Cover that interval in the SAME native form.
internal sealed class StartupSurface
{
    private const string CoverProperty="MichelsLife.StartupCover.v1";
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
    private static extern bool SetProp(IntPtr h,string name,IntPtr value);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr RemoveProp(IntPtr h,string name);
    // Native, DPI-independent illumination, painted before either logo and
    // before WebView2 can show a frame. No downloaded asset or startup delay.
    private sealed class AmbientStartupPanel : Panel
    {
        public AmbientStartupPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var rect=ClientRectangle;
            if(rect.Width<=0||rect.Height<=0)return;
            using var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(rect,
                Color.FromArgb(15,7,36),Color.FromArgb(5,8,22),90f);
            e.Graphics.FillRectangle(gradient,rect);
            PaintHalo(e.Graphics,new RectangleF(-rect.Width*.15f,-rect.Height*.32f,
                rect.Width*1.3f,rect.Height*1.25f),Color.FromArgb(104,78,38,127));
            PaintHalo(e.Graphics,new RectangleF(rect.Width*.20f,rect.Height*.18f,
                rect.Width*.60f,rect.Height*.76f),Color.FromArgb(54,100,65,130));
        }
        private static void PaintHalo(Graphics g,RectangleF bounds,Color center)
        {
            using var shape=new System.Drawing.Drawing2D.GraphicsPath();
            shape.AddEllipse(bounds);
            using var halo=new System.Drawing.Drawing2D.PathGradientBrush(shape)
            {
                CenterColor=center,
                SurroundColors=new[]{Color.FromArgb(0,center.R,center.G,center.B)}
            };
            g.FillPath(halo,shape);
        }
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmFlush();
    private bool _compositorFrameVerified;
    private readonly Form _form;
    private readonly WebView2 _web;
    private readonly Panel _cover;
    private readonly Image _labMark;
    internal string InstallLanguage {get;}
    internal string DeveloperCredit => InstallLanguage=="es" ? "Desarrollado por" : "Developed by";
    private readonly Image _productMark;
    private bool _brandPainted;
    private int _brandDpi;
    private readonly Stopwatch _clock = new();
    private readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _painted, _frontmost, _matched, _released;
    private long _elapsed;

    // This SDK predates early controller color options. The documented
    // process-local AARRGGBB override also covers the controller creation flash.
    // Do not modify machine/user registry or the saved WebView profile.
    internal static void ConfigureProcessBackground() =>
        Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "FF050816", EnvironmentVariableTarget.Process);

    internal StartupSurface(Form form, WebView2 web)
    {
        _form = form;
        _web = web;
        // The first native HWND must not expose its default white backing
        // surface before the branded child has completed its first paint.
        // Restore normal opacity before creating the WebView2 controller.
        _form.Opacity=0;
        InstallLanguage=WindowsInstallerLanguage.Current;
        using(var stream=typeof(StartupSurface).Assembly.GetManifestResourceStream("MichelsLife.StartupLab.png")
            ?? throw new InvalidOperationException("Official studio mark missing"))
        using(var decoded=Image.FromStream(stream,useEmbeddedColorManagement:false,validateImageData:true))
            _labMark=new Bitmap(decoded);
        using(var stream=typeof(StartupSurface).Assembly.GetManifestResourceStream("MichelsLife.StartupProduct.png")
            ?? throw new InvalidOperationException("High-resolution official product mark missing"))
        using(var decoded=Image.FromStream(stream,useEmbeddedColorManagement:false,validateImageData:true))
        {
            if(decoded.Width<1024||decoded.Width!=decoded.Height)throw new InvalidOperationException("Startup product mark must be square and at least 1024 pixels.");
            _productMark=new Bitmap(decoded);
        }
        _cover = new AmbientStartupPanel { Dock = DockStyle.Fill, BackColor = form.BackColor, TabStop = false, Name = "MlvStartupCover" };
        _cover.Paint += (_, e) =>
        {
            _painted = true;
            // Use the full-resolution official vector-derived PNG, never a shell ICO frame.
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            // The owner wants both official identities prominent in one centered row.
            // Scale the entire composition, not the individual logos or font sizes.
            float width=_cover.ClientSize.Width,height=_cover.ClientSize.Height;
            float unit=Math.Min(_cover.DeviceDpi/96f,Math.Min(width/400f,height/240f));
            if(unit<=0)return;
            float cx=width/2f,top=(height-218*unit)/2f;
            float productX=cx-96*unit,studioX=cx+96*unit,logoY=top+80*unit;
            int side=Math.Max(1,(int)(160*unit));
            g.DrawImage(_productMark,new Rectangle((int)(productX-side/2f),(int)(logoY-side/2f),side,side));
            float labSize=side,ratio=(float)_labMark.Width/_labMark.Height;
            float lw=labSize*Math.Min(1,ratio),lh=labSize*Math.Min(1,1/ratio);
            g.DrawImage(_labMark,new RectangleF((int)(studioX-lw/2),(int)(logoY-lh/2),lw,lh));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var title=new Font("Segoe UI",20*unit,FontStyle.Bold,GraphicsUnit.Pixel);
            using var credit=new Font("Segoe UI",17*unit,FontStyle.Regular,GraphicsUnit.Pixel);
            using var foreground=new SolidBrush(Color.FromArgb(239,245,255));
            using var muted=new SolidBrush(Color.FromArgb(192,204,227));
            using var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            g.DrawString("Michel’s Life",title,foreground,new RectangleF(productX-92*unit,top+171*unit,184*unit,31*unit),center);
            g.DrawString("Michel’s Lab",title,foreground,new RectangleF(studioX-92*unit,top+171*unit,184*unit,31*unit),center);
            g.DrawString(DeveloperCredit,credit,muted,new RectangleF(studioX-92*unit,top+202*unit,184*unit,22*unit),center);
            _brandDpi=_cover.DeviceDpi;
            _brandPainted=true;
        };
        form.Controls.Add(_cover);
        _cover.BringToFront();
    }

    internal Task<bool> Ready => _ready.Task;
    internal bool Passed => _painted && _brandPainted && _frontmost && _matched && _compositorFrameVerified && _released && _cover.IsDisposed;
    internal object Evidence => new { coverPainted = _painted, coverFrontmostBeforeNavigation = _frontmost,
        defaultBackgroundMatched = _matched, compositorFrameVerified = _compositorFrameVerified, releasedAfterReady = _released, coverDisposed = _cover.IsDisposed, officialBrandPainted = _brandPainted, startupBrandDpi = _brandDpi, startupCompactBrandDpi = NativeVisualProbe.StartupCompactDpi, installLanguage=InstallLanguage, developerCredit=DeveloperCredit, elapsedMs = _elapsed };

    internal void Begin()
    {
        _clock.Start();
        if(!SetProp(_form.Handle,CoverProperty,(IntPtr)1))throw new InvalidOperationException("Cannot identify native startup cover");
        _cover.BringToFront();
        _cover.Invalidate();
        _cover.Update(); // Paint while the top-level window is still transparent.
        if(!_brandPainted)throw new InvalidOperationException("Native startup cover did not paint before first presentation");
        _form.Opacity=1;
        _cover.Update();
        DwmFlush(); // Present the already-painted native cover before controller creation.
        if(NativeVisualProbe.Active && _brandPainted)NativeVisualProbe.CaptureStartupCover(_cover);
    }

    internal async Task NavigateAndRevealAsync(string url)
    {
        var core = _web.CoreWebView2 ?? throw new InvalidOperationException("WebView2 not initialized");
        _cover.BringToFront();
        _frontmost = _cover.Visible && _form.Controls.GetChildIndex(_cover) < _form.Controls.GetChildIndex(_web);
        _matched = _web.DefaultBackgroundColor.ToArgb() == _form.BackColor.ToArgb();
        var navigation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<CoreWebView2NavigationCompletedEventArgs> completed = (_, e) => navigation.TrySetResult(e.IsSuccess);
        // Do not serve stale scripts across application generations. This only
        // bypasses HTTP cache during startup; it does not clear WebView storage.
        await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled","{\"cacheDisabled\":true}");
        core.NavigationCompleted += completed;
        try
        {
            core.Navigate(url);
            if (!await navigation.Task.WaitAsync(TimeSpan.FromSeconds(60)))
                throw new InvalidOperationException("Michel's Life startup navigation failed");
        }
        finally { core.NavigationCompleted -= completed; }

        // Existing frontend removes its loading cover after background/layout
        // preparation and two animation frames. Never replace that condition
        // with an arbitrary fixed sleep or reveal an about:blank page.
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(20))
        {
            if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || uri.Host != "michelslife.local" ||
                !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/index.html")
                throw new InvalidOperationException("Unexpected startup document");
            var result = await core.ExecuteScriptAsync("""
                (() => {
                  const root=document.documentElement, body=document.body;
                  const nav=document.querySelector('#v30171Sidebar');
                  const onboarding=document.querySelector('#mlv200Onboarding [data-mlv200-onboard=empty]');
                  const visible=e=>!!e && e.getBoundingClientRect().width>0 && e.getBoundingClientRect().height>0 &&
                    getComputedStyle(e).visibility!=='hidden' && getComputedStyle(e).display!=='none';
                  const legacy=document.querySelector('#tabs');
                  const focus=document.querySelector('#mlv-desktop-focus-launcher:not([hidden]),#mlv-desktop-mini-focus:not([hidden]),#mlv-desktop-focus-immersive:not([hidden])');
                  const dashboard=document.querySelector('#tab-dashboard.active');
                  const chapter=document.querySelector('#v176StatusPanel>.v30165-rpg-chapter-hero');
                  const desktop=visible(nav)&&!visible(legacy)&&!!window.FocusStoryV30162&&!!window.MichelsLifeFocusImmersive&&visible(focus)&&(!dashboard||visible(chapter));
                  return !!(body && document.readyState==='complete' && window.LeftNavV30171 &&
                    !root.classList.contains('v3084-start-cover') && !root.classList.contains('v3083-clean-boot') &&
                    getComputedStyle(body).visibility!=='hidden' && Number(getComputedStyle(body).opacity)>0 &&
                    (desktop||visible(onboarding)));
                })()
                """).WaitAsync(TimeSpan.FromSeconds(5));
            if (result == "true")
            {
                if(!await HasComposedWebFrameAsync(core)){await Task.Delay(80);continue;}
                _compositorFrameVerified=true;
                // Give the already-ready WebView a UI turn before removing
                // the opaque native surface. No artificial minimum splash time.
                await Task.Yield();
                await core.CallDevToolsProtocolMethodAsync("Network.setCacheDisabled","{\"cacheDisabled\":false}");
                DwmFlush();
                _released = true;
                RemoveCover();
                _ready.TrySetResult(true);
                return;
            }
            await Task.Delay(80);
        }
        throw new TimeoutException("Michel's Life startup interface did not become ready");
    }

    // DOM readiness alone does not establish compositor readiness. Capture
    // two consecutive real controller frames while the native cover still
    // owns the visible window; reject uniform white/black or blank frames.
    private static async Task<bool> HasComposedWebFrameAsync(CoreWebView2 core)
    {
        for(int i=0;i<2;i++)
        {
            using var stream=new MemoryStream();
            try
            {
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream)
                    .WaitAsync(TimeSpan.FromSeconds(5));
                stream.Position=0;
                using var image=new Bitmap(stream);
                if(!IsComposedFrame(image))return false;
            }
            catch(System.Runtime.InteropServices.COMException){return false;}
            catch(ArgumentException){return false;}
            DwmFlush();
            if(i==0)await Task.Delay(50);
        }
        return true;
    }

    internal static bool IsComposedFrame(Bitmap image)
    {
        if(image.Width<20||image.Height<20)return false;
        int white=0,black=0;
        var distinct=new HashSet<int>();
        const int cols=12,rows=8;
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
        {
            var px=image.GetPixel((int)(image.Width*(.08+.84*(x+.5)/cols)),
                (int)(image.Height*(.08+.84*(y+.5)/rows)));
            if(px.R>=245&&px.G>=245&&px.B>=245)white++;
            if(px.R<=8&&px.G<=8&&px.B<=8)black++;
            distinct.Add((px.R>>4)<<8|(px.G>>4)<<4|(px.B>>4));
        }
        return white<cols*rows*.95&&black<cols*rows*.95&&distinct.Count>=6;
    }

    private void RemoveCover()
    {
        _elapsed = _clock.ElapsedMilliseconds;
        if (!_cover.IsDisposed)
        {
            _form.Controls.Remove(_cover);
            _cover.Dispose();
            _productMark.Dispose();_labMark.Dispose();
            RemoveProp(_form.Handle,CoverProperty);
        }
    }

    // Keep the existing explicit startup error dialog and allow recovery.
    // Never leave an indefinite loading cover on an initialization failure.
    internal void Fail()
    {
        // Keep an explicit native error dialog, not the broken legacy HTML as
        // an apparently usable dashboard. A relaunch revalidates the runtime.
        _web.Visible=false;
        _form.Opacity=1;
        RemoveCover();
        _ready.TrySetResult(false);
    }
}
