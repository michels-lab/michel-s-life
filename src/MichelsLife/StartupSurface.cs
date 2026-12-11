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
    private readonly Form _form;
    private readonly WebView2 _web;
    private readonly Panel _cover;
    private readonly Image _labMark;
    private Icon? _productIcon;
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
        using(var stream=typeof(StartupSurface).Assembly.GetManifestResourceStream("MichelsLife.StartupLab.png")
            ?? throw new InvalidOperationException("Official studio mark missing"))
        using(var decoded=Image.FromStream(stream,useEmbeddedColorManagement:false,validateImageData:true))
            _labMark=new Bitmap(decoded);
        _cover = new Panel { Dock = DockStyle.Fill, BackColor = form.BackColor, TabStop = false, Name = "MlvStartupCover" };
        _cover.Paint += (_, e) =>
        {
            _painted = true;
            // Load the embedded official product icon, not the WinForms
            // default form icon (the owner reported overlapping gray squares).
            if(_productIcon is null)
            {
                using var stream=typeof(StartupSurface).Assembly.GetManifestResourceStream("MichelsLife.michels_life_icon.ico");
                if(stream is not null) { using var icon=new Icon(stream,256,256); _productIcon=(Icon)icon.Clone(); }
            }
            if(_productIcon is null)return;
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            float scale=_cover.DeviceDpi/96f;
            float width=_cover.ClientSize.Width,height=_cover.ClientSize.Height;
            float unit=Math.Min(scale,Math.Min(width/310f,height/245f));
            if(unit<=0)return;
            int side=(int)(88*unit),cx=(int)(width/2),top=(int)((height-226*unit)/2);
            g.DrawIcon(_productIcon,new Rectangle(cx-side/2,top,side,side));
            using var title=new Font("Segoe UI",20*unit,FontStyle.Bold,GraphicsUnit.Pixel);
            using var credit=new Font("Segoe UI",13*unit,FontStyle.Regular,GraphicsUnit.Pixel);
            using var foreground=new SolidBrush(Color.FromArgb(239,245,255));
            using var muted=new SolidBrush(Color.FromArgb(170,184,211));
            using var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            g.DrawString("Michel’s Life",title,foreground,new RectangleF(0,top+94*unit,width,32*unit),center);
            g.DrawString("Elaborado por Michel’s Lab",credit,muted,new RectangleF(0,top+130*unit,width,25*unit),center);
            float labSize=43*unit,ratio=(float)_labMark.Width/_labMark.Height;
            float lw=labSize*Math.Min(1,ratio),lh=labSize*Math.Min(1,1/ratio);
            g.DrawImage(_labMark,new RectangleF(cx-lw/2,top+161*unit,lw,lh));
            _brandDpi=_cover.DeviceDpi;
            _brandPainted=true;
        };
        form.Controls.Add(_cover);
        _cover.BringToFront();
    }

    internal Task<bool> Ready => _ready.Task;
    internal bool Passed => _painted && _brandPainted && _frontmost && _matched && _released && _cover.IsDisposed;
    internal object Evidence => new { coverPainted = _painted, coverFrontmostBeforeNavigation = _frontmost,
        defaultBackgroundMatched = _matched, releasedAfterReady = _released, coverDisposed = _cover.IsDisposed, officialBrandPainted = _brandPainted, startupBrandDpi = _brandDpi, elapsedMs = _elapsed };

    internal void Begin()
    {
        _clock.Start();
        if(!SetProp(_form.Handle,CoverProperty,(IntPtr)1))throw new InvalidOperationException("Cannot identify native startup cover");
        _cover.BringToFront();
        _cover.Invalidate();
        _cover.Update(); // Paint the branded surface before async initialization/extraction.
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
                  return !!(body && document.readyState!=='loading' && window.LeftNavV30171 &&
                    !root.classList.contains('v3084-start-cover') && !root.classList.contains('v3083-clean-boot') &&
                    getComputedStyle(body).visibility!=='hidden' && Number(getComputedStyle(body).opacity)>0 &&
                    (visible(nav)||visible(onboarding)));
                })()
                """).WaitAsync(TimeSpan.FromSeconds(5));
            if (result == "true")
            {
                // Give the already-ready WebView a UI turn before removing
                // the opaque native surface. No artificial minimum splash time.
                await Task.Yield();
                _released = true;
                RemoveCover();
                _ready.TrySetResult(true);
                return;
            }
            await Task.Delay(80);
        }
        throw new TimeoutException("Michel's Life startup interface did not become ready");
    }

    private void RemoveCover()
    {
        _elapsed = _clock.ElapsedMilliseconds;
        if (!_cover.IsDisposed)
        {
            _form.Controls.Remove(_cover);
            _cover.Dispose();
            _productIcon?.Dispose();_productIcon=null;_labMark.Dispose();
            RemoveProp(_form.Handle,CoverProperty);
        }
    }

    // Keep the existing explicit startup error dialog and allow recovery.
    // Never leave an indefinite loading cover on an initialization failure.
    internal void Fail()
    {
        RemoveCover();
        _ready.TrySetResult(false);
    }
}
