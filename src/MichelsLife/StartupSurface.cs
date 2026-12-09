using System.Diagnostics;
using System.Drawing;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MichelsLife;

// Owner issue #251. The existing HTML loading cover cannot paint before the
// controller/document exists. Cover that interval in the SAME native form.
internal sealed class StartupSurface
{
    private readonly Form _form;
    private readonly WebView2 _web;
    private readonly Panel _cover;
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
        _cover = new Panel { Dock = DockStyle.Fill, BackColor = form.BackColor, TabStop = false, Name = "MlvStartupCover" };
        _cover.Paint += (_, e) =>
        {
            _painted = true;
            // Use the same canonical icon already assigned to the main form.
            // Never create a second top-level splash window.
            int side = Math.Max(32, Math.Min(96, Math.Min(_cover.ClientSize.Width, _cover.ClientSize.Height) / 3));
            int x = (_cover.ClientSize.Width - side) / 2, y = (_cover.ClientSize.Height - side) / 2;
            if (_form.Icon is Icon icon) e.Graphics.DrawIcon(icon, new Rectangle(x,y,side,side));
        };
        form.Controls.Add(_cover);
        _cover.BringToFront();
    }

    internal Task<bool> Ready => _ready.Task;
    internal bool Passed => _painted && _frontmost && _matched && _released && _cover.IsDisposed;
    internal object Evidence => new { coverPainted = _painted, coverFrontmostBeforeNavigation = _frontmost,
        defaultBackgroundMatched = _matched, releasedAfterReady = _released, coverDisposed = _cover.IsDisposed, elapsedMs = _elapsed };

    internal void Begin()
    {
        _clock.Start();
        _cover.BringToFront();
        _cover.Invalidate();
        _cover.Update(); // Paint the branded surface before async initialization/extraction.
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
