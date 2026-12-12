using System.Drawing;
using System.Text.Json;

namespace MichelsLife;

// Visible desktop completion notification; the WebView remains the sole timer,
// history and audio owner. This window's timer only dismisses the notification.
internal sealed class NativeFocusCompletionNotice : IDisposable
{
    internal const string ReadEventScript = """
        (()=>{try{
          if(location.origin!=='https://michelslife.local'||location.pathname!=='/index.html')return null;
          const e=window.FocusStoryV30162?.takeWindowsNotification?.();
          if(!e)return null;
          return {...e,spanish:window.MichelsLifeI18n?.language==='es'};
        }catch(_){return null}})()
        """;
    internal static bool IsLocal(string? source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var u) && u.Scheme == "https" &&
        u.Host == "michelslife.local" && u.IsDefaultPort &&
        string.IsNullOrEmpty(u.UserInfo) && u.AbsolutePath == "/index.html";

    private readonly Form _main;
    private readonly Action _restore;
    private readonly NoticeWindow _window;
    private readonly System.Windows.Forms.Timer _dismissTimer = new() { Interval = 20000 };
    private bool _disposed;

    internal NativeFocusCompletionNotice(Form main, Action restore)
    {
        _main = main;
        _restore = restore;
        _window = new NoticeWindow(main.Icon);
        _window.Dismiss.Click += (_, _) => Hide();
        _window.OpenApp.Click += (_, _) => { Hide(); _restore(); };
        _window.FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        };
        _dismissTimer.Tick += (_, _) => Hide();
    }

    internal static (string Title, string Body) Copy(string detail, bool spanish)
    {
        // Existing canonical owner emits two distinct completion details.
        bool rest = detail == "Descanso terminado: nuevo bloque listo";
        return rest
            ? (spanish ? "Descanso terminado" : "Break complete",
               spanish ? "Tu siguiente bloque de enfoque está listo." : "Your next focus block is ready.")
            : (spanish ? "¡Pomodoro terminado!" : "Pomodoro complete!",
               spanish ? "Tu sesión de enfoque ha terminado. Es hora de descansar." :
                         "Your focus session is complete. Time for a break.");
    }

    internal bool TryShow(JsonElement e, bool spanish)
    {
        if (_disposed || _main.IsDisposed || e.ValueKind != JsonValueKind.Object ||
            !e.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String ||
            type.GetString() != "completed") return false;
        var detail = e.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String
            ? d.GetString() ?? "" : "";
        var copy = Copy(detail, spanish);
        try
        {
            _window.Render(copy.Title, copy.Body, spanish);
            var work = Screen.FromControl(_main).WorkingArea;
            _window.Location = new Point(Math.Max(work.Left, work.Right - _window.Width - 16),
                Math.Max(work.Top, work.Bottom - _window.Height - 16));
            if (!_window.Visible) _window.Show();
            _dismissTimer.Stop();
            _dismissTimer.Start();
            return _window.Visible;
        }
        catch { Hide(); return false; }
    }

    private void Hide()
    {
        if (_disposed) return;
        _dismissTimer.Stop();
        if (!_window.IsDisposed) _window.Hide();
    }

    internal Form ProbeWindow => _window;
    internal string ProbeTitle => _window.Headline.Text;
    internal Button ProbeDismiss => _window.Dismiss;
    internal Button ProbeOpen => _window.OpenApp;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _dismissTimer.Stop();
        _dismissTimer.Dispose();
        _window.Dispose();
    }

    private sealed class NoticeWindow : Form
    {
        internal readonly Label Headline;
        private readonly Label _body;
        internal readonly Button Dismiss, OpenApp;
        protected override bool ShowWithoutActivation => true;

        internal NoticeWindow(Icon? icon)
        {
            Text = "Michel's Life · Pomodoro";
            if (icon is not null) Icon = icon;
            TopMost = true;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(360, 160);
            BackColor = Color.FromArgb(16, 23, 40);
            ForeColor = Color.FromArgb(239, 245, 255);
            var brand = new Label { Text = "MICHEL’S LIFE · POMODORO",
                Location = new Point(16, 10), Size = new Size(290, 20),
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(117, 228, 255) };
            Headline = new Label { Location = new Point(16, 37), Size = new Size(328, 30),
                Font = new Font("Segoe UI", 15, FontStyle.Bold) };
            _body = new Label { Location = new Point(16, 72), Size = new Size(328, 43),
                Font = new Font("Segoe UI", 10), ForeColor = Color.FromArgb(210, 222, 239) };
            Dismiss = new Button { Text = "×", Location = new Point(315, 8),
                Size = new Size(31, 26), FlatStyle = FlatStyle.Flat,
                AccessibleName = "Cerrar aviso / Dismiss notification" };
            Dismiss.FlatAppearance.BorderSize = 0;
            OpenApp = new Button { Location = new Point(16, 119), Size = new Size(160, 30),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(117, 228, 255),
                ForeColor = Color.FromArgb(16, 23, 40) };
            OpenApp.FlatAppearance.BorderSize = 0;
            Controls.AddRange(new Control[] { brand, Headline, _body, Dismiss, OpenApp });
        }

        internal void Render(string title, string body, bool spanish)
        {
            Headline.Text = title;
            _body.Text = body;
            OpenApp.Text = spanish ? "Abrir Michel's Life" : "Open Michel's Life";
        }
    }
}
