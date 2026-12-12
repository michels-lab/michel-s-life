using System.Drawing;
using System.Drawing.Drawing2D;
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
    private readonly Func<Rectangle?>? _occupied;
    private readonly NoticeWindow _window;
    private readonly System.Windows.Forms.Timer _dismissTimer = new() { Interval = 20000 };
    private bool _disposed;

    internal NativeFocusCompletionNotice(Form main, Action restore, Func<Rectangle?>? occupied=null)
    {
        _main = main;
        _restore = restore;
        _occupied=occupied;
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
            _window.Render(copy.Title, copy.Body, spanish, detail == "Descanso terminado: nuevo bloque listo");
            PlaceNotice();
            if (!_window.Visible) _window.Show();
            _dismissTimer.Stop();
            _dismissTimer.Start();
            return _window.Visible;
        }
        catch { Hide(); return false; }
    }

    private void PlaceNotice()
    {
        var occupied=_occupied?.Invoke();
        var work=occupied is Rectangle mini?Screen.FromRectangle(mini).WorkingArea:Screen.FromControl(_main).WorkingArea;
        _window.Place(work,occupied);
    }
    internal void RefreshPlacement()
    {
        if(_disposed||!_window.Visible||_main.IsDisposed)return;
        try{PlaceNotice();}catch{/* retain the currently visible notice */}
    }
    // Keep the active break timer usable when automatic breaks begin while
    // the completion card is visible. Prefer above the timer, then beside it.
    internal static Point NoticeLocation(Rectangle work,Size size,int gap,Rectangle? occupied)
    {
        var anchor=NativeFocusMini.ClampToWorkArea(new Point(work.Right-size.Width-gap,work.Bottom-size.Height-gap),size,work);
        if(occupied is not Rectangle other||!new Rectangle(anchor,size).IntersectsWith(other))return anchor;
        var options=new[]{new Point(other.Right-size.Width,other.Top-size.Height-gap),
            new Point(other.Left-size.Width-gap,other.Bottom-size.Height),
            new Point(other.Right+gap,other.Bottom-size.Height),
            new Point(other.Right-size.Width,other.Bottom+gap)}
            .Select(p=>NativeFocusMini.ClampToWorkArea(p,size,work)).Distinct().ToArray();
        foreach(var option in options)if(!new Rectangle(option,size).IntersectsWith(other))return option;
        // On a truly tiny display there may be no non-overlapping position.
        // Keep both on screen and choose the smallest overlap.
        return options.Append(anchor).OrderBy(p=>{
            var overlap=Rectangle.Intersect(new Rectangle(p,size),other);
            return (long)overlap.Width*overlap.Height;
        }).First();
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
    internal bool ProbeTextFits => _window.TextFits();
    internal void ProbeLayout(int dpi) => _window.ApplyLayout(dpi);
    internal void ProbeRender(string detail,bool spanish,int dpi)
    {
        var copy=Copy(detail,spanish);
        _window.Render(copy.Title,copy.Body,spanish,detail=="Descanso terminado: nuevo bloque listo");
        _window.ApplyLayout(dpi);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _dismissTimer.Stop();
        _dismissTimer.Dispose();
        _window.Dispose();
    }

    // Same DPI model as the floating timer: logical coordinates and
    // explicitly scaled pixel fonts. Never cumulatively resize a notice.
    private sealed class NoticeWindow : Form
    {
        internal readonly Label Headline;
        private readonly Label _brand,_body;
        internal readonly Button Dismiss, OpenApp;
        private readonly Icon? _icon;
        private readonly Dictionary<Control,Font> _fonts=new();
        private static readonly Color Background=Color.FromArgb(16,23,40);
        private static readonly Color Foreground=Color.FromArgb(239,245,255);
        private static readonly Color Cyan=Color.FromArgb(117,228,255);
        private static readonly Color Purple=Color.FromArgb(167,121,255);
        private Color _accent=Cyan;
        private int _dpi=96;
        private bool _ready;
        private Rectangle? _work,_avoid;
        protected override bool ShowWithoutActivation => true;

        internal NoticeWindow(Icon? icon)
        {
            _icon=icon;
            Text = "Michel's Life · Pomodoro";
            if (icon is not null) Icon = icon;
            TopMost = true;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(360, 184);
            BackColor = Background; ForeColor = Foreground; DoubleBuffered=true;
            _brand = new Label { Text = "MICHEL’S LIFE · POMODORO", ForeColor=Cyan,
                TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent };
            Headline = new Label { TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent };
            _body = new Label { TextAlign=ContentAlignment.TopLeft, BackColor=Color.Transparent,
                ForeColor = Color.FromArgb(210, 222, 239) };
            Dismiss = new Button { Text = "×", FlatStyle = FlatStyle.Flat,
                BackColor=Color.FromArgb(38,48,68),ForeColor=Foreground,
                Cursor=Cursors.Hand,AccessibleName = "Cerrar aviso / Dismiss notification" };
            OpenApp = new Button { FlatStyle = FlatStyle.Flat,BackColor=Cyan,
                ForeColor=Background,Cursor=Cursors.Hand };
            Dismiss.FlatAppearance.BorderSize=0;OpenApp.FlatAppearance.BorderSize=0;
            Controls.AddRange(new Control[] { _brand, Headline, _body, Dismiss, OpenApp });
            _ready=true;
            ApplyLayout(DeviceDpi);
            Shown+=(_,_)=>{ApplyLayout(DeviceDpi);if(_work is Rectangle work)Place(work,_avoid);};
            DpiChanged+=(_,_)=>{
                if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>{
                    if(!IsDisposed){ApplyLayout(DeviceDpi);if(Visible)Place(Screen.FromRectangle(Bounds).WorkingArea,_avoid);}
                }));
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if(_ready)ApplyLayout(DeviceDpi);
        }
        private int Px(int n)=>(int)Math.Round(n*_dpi/96.0);
        private void FontFor(Control control,float points,FontStyle style,bool changed)
        {
            if(!changed&&_fonts.ContainsKey(control))return;
            var font=new Font("Segoe UI",points*4f/3f*_dpi/96f,style,GraphicsUnit.Pixel);
            _fonts.TryGetValue(control,out var old);
            control.Font=font;_fonts[control]=font;old?.Dispose();
        }
        private Size Measure(Control c,int width,bool wrap)
        {
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|
                (wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine);
            return TextRenderer.MeasureText(c.Text,c.Font,new Size(Math.Max(1,width-Px(8)),int.MaxValue),flags);
        }
        internal void ApplyLayout(int dpi)
        {
            if(!_ready||dpi is <48 or >768)return;
            bool changed=_dpi!=dpi;_dpi=dpi;
            SuspendLayout();
            try
            {
                FontFor(_brand,9,FontStyle.Bold,changed);
                FontFor(Headline,15,FontStyle.Bold,changed);
                FontFor(_body,10,FontStyle.Regular,changed);
                FontFor(Dismiss,13,FontStyle.Bold,changed);
                FontFor(OpenApp,10,FontStyle.Bold,changed);
                int width=Px(360),left=Px(16),content=width-2*left;
                _brand.SetBounds(Px(36),Px(10),Px(264),Px(30));
                Dismiss.SetBounds(Px(312),Px(9),Px(30),Px(32));
                int y=Px(48);
                int titleHeight=Math.Max(Px(32),Measure(Headline,content,true).Height+Px(8));
                Headline.SetBounds(left,y,content,titleHeight);
                y+=titleHeight+Px(4);
                int bodyHeight=Math.Max(Px(42),Measure(_body,content,true).Height+Px(8));
                _body.SetBounds(left,y,content,bodyHeight);
                y+=bodyHeight+Px(12);
                OpenApp.SetBounds(left,y,Px(216),Px(36));
                ClientSize=new Size(width,y+OpenApp.Height+Px(16));
            }
            finally{ResumeLayout(false);}
            using var path=new GraphicsPath();
            int d=Math.Max(2,Px(22)),w=ClientSize.Width,h=ClientSize.Height;
            path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
            path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();
            var old=Region;Region=new Region(path);old?.Dispose();Invalidate();
        }
        internal void Place(Rectangle work,Rectangle? avoid)
        {
            _work=work;_avoid=avoid;
            var desired=NoticeLocation(work,Size,Px(18),avoid);
            if(Location!=desired)Location=desired;
        }
        internal bool TextFits()
        {
            foreach(var c in new Control[]{_brand,Headline,_body,Dismiss,OpenApp})
            {
                bool wrap=c==Headline||c==_body;
                var measured=Measure(c,c.ClientSize.Width,wrap);
                if(measured.Width+Px(4)>c.ClientSize.Width||measured.Height+Px(4)>c.ClientSize.Height||
                   !ClientRectangle.Contains(c.Bounds))return false;
            }
            return !Headline.Bounds.IntersectsWith(_body.Bounds)&&!_body.Bounds.IntersectsWith(OpenApp.Bounds)&&
                !_brand.Bounds.IntersectsWith(Dismiss.Bounds);
        }
        internal void Render(string title, string body, bool spanish,bool rest)
        {
            _accent=rest?Purple:Cyan;
            _brand.ForeColor=_accent;OpenApp.BackColor=_accent;
            Headline.Text=title;_body.Text=body;
            OpenApp.Text=spanish?"Abrir Michel's Life":"Open Michel's Life";
            Dismiss.AccessibleName=spanish?"Cerrar aviso":"Dismiss notification";
            ApplyLayout(DeviceDpi);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            if(_icon is not null)e.Graphics.DrawIcon(_icon,new Rectangle(Px(11),Px(12),Px(19),Px(19)));
            using var pen=new Pen(Color.FromArgb(95,_accent),Math.Max(1,_dpi/96f));
            e.Graphics.DrawLine(pen,Px(16),1,ClientSize.Width-Px(16),1);
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if(disposing){foreach(var font in _fonts.Values)font.Dispose();_fonts.Clear();}
        }
    }
}
