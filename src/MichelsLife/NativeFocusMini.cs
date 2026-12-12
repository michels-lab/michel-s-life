using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace MichelsLife;

// The ONLY session owner is the existing WebView Pomodoro. This adapter
// reads its state and sends explicit commands; it never owns a deadline,
// session history, completion notification, audio or backup.
internal sealed class NativeFocusMini : IDisposable
{
    private readonly Form _main;
    private readonly WebView2 _web;
    private readonly Action _restore;
    private readonly MiniWindow _window;
    private readonly System.Windows.Forms.Timer _poll;
    private bool _busy, _command, _disposed, _enabled=true, _dismissed, _interactionSuspended;
    private Snapshot? _last;
    private ulong? _navigationId;
    private long _documentEpoch;
    internal sealed record Snapshot(string Status,string Mode,int Seconds,int Total,bool Spanish,string Track,bool MusicPlaying,bool MusicAvailable,bool CanNavigate,string PhaseStamp,string MusicStamp);
    private static readonly Color Background=Color.FromArgb(16,23,40);
    private static readonly Color Foreground=Color.FromArgb(239,245,255);
    private static readonly Color Accent=Color.FromArgb(117,228,255);
    private static readonly Color BreakAccent=Color.FromArgb(167,121,255);
    private static readonly Color Muted=Color.FromArgb(170,184,211);

    internal const string ReadScript = """
        (()=>{try {
          const api=window.FocusStoryV30162,s=api?.focusState?.();
          if(!s||!['ready','running','paused'].includes(s.status))return null;
          const ms=Number(api.remaining(s)),total=Number(s.phaseTotalMs);
          if(!Number.isFinite(ms)||!Number.isFinite(total)||ms<0||ms>10800000||total<1000||total>10800000)return null;
          const audio=window.MichelsLifeFocusAudio,id=audio?.sceneId?.(),transport=audio?.transportState?.();
          const musicReady=!!transport&&typeof transport.stamp==='string'&&/^[1-9][0-9]{0,15}$/.test(transport.stamp)&&
            ['playing','available','canNavigate','loading'].every(k=>typeof transport[k]==='boolean');
          const track=audio?.sceneOptions?.().find(x=>x.id===id)?.label||'';
          // Use only engine phase coordinates and audio control state, not
          // mission names, user IDs or a second timer/clock.
          // Scope is generated inside this document. An account marker never
          // crosses the native bridge; only a random ephemeral nonce does.
          // Recreate the scope if the local account changes without navigation.
          const key='__mlvNativeFocusMiniScopeV1',owner=window.localStorage.getItem('michelsLife.supabase.boardOwner.v30218')||'';
          let scope=window[key];
          if(!scope||scope.owner!==owner){
            scope=Object.freeze({owner,nonce:window.crypto.randomUUID()});
            Object.defineProperty(window,key,{value:scope,configurable:true,enumerable:false});
          }
          if(typeof scope.nonce!=='string'||!/^[0-9a-f-]{36}$/i.test(scope.nonce))return null;
          const phaseStamp=JSON.stringify([scope.nonce,s.status,s.mode,s.phaseTotalMs,s.deadlineAt,s.remainingMs]);
          const musicStamp=musicReady?transport.stamp:'unavailable';
          return {phaseStamp,musicStamp,status:s.status,mode:s.mode==='break'?'break':'work',
            track:String(track).slice(0,160),musicPlaying:musicReady&&transport.playing,
            musicAvailable:musicReady&&transport.available,canNavigate:musicReady&&transport.canNavigate,
            seconds:Math.ceil(ms/1000),total:Math.ceil(total/1000),
            spanish:window.MichelsLifeI18n?.language==='es'};
        }catch(_){return null}})()
        """;
    // Explicit commands prevent a stale Pause click from starting a new phase.
    internal const string PauseScript = """
        (()=>{const a=window.FocusStoryV30162,s=a?.focusState?.();
          if(s?.status!=='running'||a.remaining(s)<=0)return false;
          a.pauseFocus();return a.focusState().status==='paused';})()
        """;
    internal const string ResumeScript = """
        (()=>{const a=window.FocusStoryV30162,s=a?.focusState?.();
          if(s?.status!=='paused')return false;
          a.startFocus();return a.focusState().status==='running';})()
        """;

    internal const string MusicToggleScript = "(()=>window.MichelsLifeFocusAudio?.toggleAmbientPlayback?.()===true)()";
    internal const string MusicPreviousScript = "(()=>window.MichelsLifeFocusAudio?.moveAmbient?.(-1)===true)()";
    internal const string MusicNextScript = "(()=>window.MichelsLifeFocusAudio?.moveAmbient?.(1)===true)()";

    // A command must act on the same engine phase displayed to the user.
    // In-document resets, automatic break transitions and audio changes can
    // occur between a poll and a click; a stale click is a no-op, not a
    // request to start/pause a different phase or invert a new audio state.
    internal const string CommandGuardScript = """
        (()=>{const live=(__READ__);
          if(!live||!['running','paused'].includes(live.status)||
             live.phaseStamp!==__PHASE__||(__MUSIC__!==null&&(live.musicStamp==='unavailable'||live.musicStamp!==__MUSIC__)))return false;
          return (__ACTION__);
        })()
        """;
    // Substitute only template tokens, never text inside already-inserted
    // JSON (for example a custom track ID containing "__PHASE__").
    internal static string GuardedScript(Snapshot shown,string action,bool music)=>
        System.Text.RegularExpressions.Regex.Replace(CommandGuardScript,"__READ__|__ACTION__|__MUSIC__|__PHASE__",match=>match.Value switch
        {
            "__READ__"=>ReadScript,
            "__ACTION__"=>action,
            "__MUSIC__"=>JsonSerializer.Serialize(music?shown.MusicStamp:null),
            "__PHASE__"=>JsonSerializer.Serialize(shown.PhaseStamp),
            _=>throw new InvalidOperationException("Unknown mini command token")
        });

    internal NativeFocusMini(Form main,WebView2 web,Action restore,bool autoPoll=true)
    {
        _main=main;_web=web;_restore=restore;
        _window=new MiniWindow(main.Icon);
        _window.Toggle.Click+=async (_,_)=>await ChangeAsync();
        _window.MusicToggle.Click+=async (_,_)=>await MusicAsync(MusicToggleScript);
        _window.Previous.Click+=async (_,_)=>await MusicAsync(MusicPreviousScript);
        _window.Next.Click+=async (_,_)=>await MusicAsync(MusicNextScript);
        _window.OpenApp.Click+=(_,_)=>{_window.Hide();_restore();};
        _window.Dismiss.Click+=(_,_)=>Dismiss();
        _window.FormClosing+=(_,e)=>{
            if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Dismiss();}
        };
        _web.CoreWebView2.NavigationStarting+=OnNavigationStarting;
        _web.CoreWebView2.NavigationCompleted+=OnNavigationCompleted;
        _main.Resize+=MainChanged;
        _main.VisibleChanged+=MainChanged;
        _poll=new System.Windows.Forms.Timer{Interval=500};
        _poll.Tick+=async (_,_)=>await RefreshAsync();
        if(autoPoll)_poll.Start();
    }

    internal bool Enabled
    {
        get=>_enabled;
        set{_enabled=value;_dismissed=false;if(!value)_window.Hide();else _=RefreshAsync();}
    }
    private bool Backgrounded=>!_main.Visible||_main.WindowState==FormWindowState.Minimized;
    private bool CanShow=>!_disposed&&_enabled&&!_interactionSuspended&&Backgrounded&&!_dismissed;
    private void OnNavigationStarting(object? sender,CoreWebView2NavigationStartingEventArgs e)
    {
        _navigationId=e.NavigationId;_documentEpoch++;_last=null;_window.Hide();
    }
    private void OnNavigationCompleted(object? sender,CoreWebView2NavigationCompletedEventArgs e)
    {
        if(_navigationId==e.NavigationId)_navigationId=null;
    }
    private bool Local()
    {
        if(_navigationId.HasValue)return false;
        var source=_web.CoreWebView2?.Source;
        return Uri.TryCreate(source,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&
            uri.Host=="michelslife.local"&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo)&&uri.AbsolutePath=="/index.html";
    }
    private void MainChanged(object? sender,EventArgs e)
    {
        if(_disposed)return;
        if(!Backgrounded){_dismissed=false;_window.Hide();return;}
        _=RefreshAsync();
    }
    private void Dismiss(){_dismissed=true;_window.Hide();}
    internal void ShowRequested(){if(_disposed||_interactionSuspended)return;_dismissed=false;_=RefreshAsync();}

    // Native close/update owns a brief interaction boundary. Do not pause
    // the real session or change the user's preference/dismissal; only stop
    // accepting new native commands and drain an already-started command.
    internal async Task<bool> SuspendInteractionAsync()
    {
        if(_disposed)return false;
        _interactionSuspended=true;_window.Hide();
        var deadline=System.Diagnostics.Stopwatch.StartNew();
        while(_command&&!_disposed&&deadline.Elapsed<TimeSpan.FromSeconds(5))await Task.Delay(25);
        return !_disposed&&!_command;
    }
    internal void ResumeInteraction()
    {
        if(_disposed)return;
        _interactionSuspended=false;_=RefreshAsync();
    }

    internal async Task RefreshAsync()
    {
        if(_disposed||_busy||_command||_main.IsDisposed)return;
        if(!_enabled||_interactionSuspended||!Backgrounded){_window.Hide();return;}
        _busy=true;
        try
        {
            if(!Local()){_window.Hide();return;}
            long epoch=_documentEpoch;
            var raw=await _web.CoreWebView2.ExecuteScriptAsync(ReadScript);
            if(_disposed||epoch!=_documentEpoch||_command||!Local())return;
            using var doc=JsonDocument.Parse(raw);
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object){_last=null;_window.Hide();return;}
            var state=new Snapshot(root.GetProperty("status").GetString()??"",
                root.GetProperty("mode").GetString()??"",
                root.GetProperty("seconds").GetInt32(),root.GetProperty("total").GetInt32(),
                root.GetProperty("spanish").GetBoolean(),root.GetProperty("track").GetString()??"",
                root.GetProperty("musicPlaying").GetBoolean(),root.GetProperty("musicAvailable").GetBoolean(),root.GetProperty("canNavigate").GetBoolean(),
                root.GetProperty("phaseStamp").GetString()??"",root.GetProperty("musicStamp").GetString()??"");
            if(state.Status=="ready"){_last=null;_dismissed=false;_window.Hide();return;}
            if(state.Status is not ("running" or "paused")||state.Mode is not ("work" or "break")||
                state.Seconds<0||state.Total<1||state.Seconds>10800||state.Total>10800||
                state.PhaseStamp.Length is <1 or >256||state.MusicStamp.Length is <1 or >512)
            {_last=null;_window.Hide();return;}
            _last=state;
            if(!CanShow){_window.Hide();return;}
            if(!Local()){_last=null;_window.Hide();return;}
            _window.Render(state);
            if(!_window.Visible){_window.Place(Screen.FromControl(_main).WorkingArea);_window.Show();}
        }
        catch{if(!_disposed){_last=null;_window.Hide();}}
        finally{_busy=false;}
    }
    internal async Task ChangeAsync()
    {
        var shown=_last;
        if(_disposed||_command||shown is null||!Local()||!CanShow||!_window.Visible)return;
        _command=true;_last=null;_window.SuspendCommands();
        try{await _web.CoreWebView2.ExecuteScriptAsync(GuardedScript(shown,shown.Status=="running"?PauseScript:ResumeScript,false));}
        catch{ /* next authoritative read reconciles the display */ }
        finally{_command=false;if(!_disposed)await RefreshAsync();}
    }
    private async Task MusicAsync(string script)
    {
        var shown=_last;
        if(_disposed||_command||shown is null||!Local()||!CanShow||!_window.Visible)return;
        _command=true;_last=null;_window.SuspendCommands();
        try{await _web.CoreWebView2.ExecuteScriptAsync(GuardedScript(shown,script,true));}
        catch{ /* The next authoritative read reports actual playback. */ }
        finally{_command=false;if(!_disposed)await RefreshAsync();}
    }
    // Bounded access for the isolated installed-runtime probe only.
    internal Button ProbeMusicToggle=>_window.MusicToggle;
    internal Button ProbePrevious=>_window.Previous;
    internal Button ProbeNext=>_window.Next;
    internal bool ProbeTextFits=>_window.TextFits();
    internal bool ProbeIdle=>!_busy&&!_command;
    internal Form ProbeWindow=>_window;
    internal Rectangle? VisibleBounds=>!_disposed&&_window.Visible?_window.Bounds:null;
    internal Button ProbeDismiss=>_window.Dismiss;
    internal Button ProbeToggle=>_window.Toggle;
    internal Button ProbeOpen=>_window.OpenApp;
    internal string ProbeClock=>_window.Clock.Text;

    public void Dispose()
    {
        if(_disposed)return;
        _disposed=true;
        if(_web.CoreWebView2 is { } core)
        {
            core.NavigationStarting-=OnNavigationStarting;
            core.NavigationCompleted-=OnNavigationCompleted;
        }
        _main.Resize-=MainChanged;_main.VisibleChanged-=MainChanged;
        _poll.Stop();_poll.Dispose();_window.Dispose();
    }

    internal static Point ClampToWorkArea(Point desired,Size window,Rectangle work)
        =>new(Math.Clamp(desired.X,work.Left,Math.Max(work.Left,work.Right-window.Width)),
            Math.Clamp(desired.Y,work.Top,Math.Max(work.Top,work.Bottom-window.Height)));

    internal sealed class MiniWindow : Form
    {
        internal readonly Button Toggle, OpenApp, Dismiss, MusicToggle, Previous, Next;
        internal readonly Label Clock;
        private readonly Label _brand,_phase,_track;
        private readonly Icon? _icon;
        private Color _accent=Accent;
        private double _progress;
        private bool _placed,_layoutReady;
        private int _layoutDpi=96;
        private sealed record LayoutSpec(Control Control,Rectangle Bounds,float Points,FontStyle Style);
        private readonly List<LayoutSpec> _layout=new();
        private readonly Dictionary<Control,Font> _ownedFonts=new();
        private readonly System.Windows.Forms.ToolTip _tips=new();
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);
        protected override bool ShowWithoutActivation=>true;

        internal MiniWindow(Icon? icon)
        {
            _icon=icon;
            Text="Michel's Life · Pomodoro";
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            // Recompute logical coordinates on each monitor instead of
            // cumulatively scaling already-scaled WinForms coordinates.
            StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
            ClientSize=new Size(360,218);
            BackColor=Background;ForeColor=Foreground;DoubleBuffered=true;
            _brand=LabelAt("MICHEL’S LIFE",36,10,174,30,9,Muted,FontStyle.Bold);
            _phase=LabelAt("ENFOQUE",17,44,320,25,10,Accent,FontStyle.Bold);
            Clock=LabelAt("25:00",17,71,200,64,30,Foreground,FontStyle.Bold);
            _track=LabelAt("Música",17,151,326,23,9,Muted,FontStyle.Regular);
            _track.AutoEllipsis=true;
            Clock.AccessibleName="Tiempo restante / Remaining time";
            Toggle=ButtonAt("Pausar",226,83,116,42,Accent,Background);
            OpenApp=ButtonAt("Abrir",230,9,76,32,Color.FromArgb(38,48,68),Foreground);
            Dismiss=ButtonAt("×",312,9,30,32,Color.FromArgb(38,48,68),Foreground);
            // Text arrows remain distinct in Segoe UI; emoji transport
            // glyphs can both fall back to identical missing-glyph boxes.
            Previous=ButtonAt("‹",17,178,56,32,Color.FromArgb(38,48,68),Foreground,15);
            MusicToggle=ButtonAt("Música ▶",80,178,199,32,Color.FromArgb(38,48,68),Foreground);
            Next=ButtonAt("›",286,178,56,32,Color.FromArgb(38,48,68),Foreground,15);
            Dismiss.AccessibleName="Ocultar mini Pomodoro / Hide mini Pomodoro";
            _tips.SetToolTip(Dismiss,"Ocultar sin detener / Hide without stopping");
            _tips.SetToolTip(OpenApp,"Abrir Michel’s Life / Open Michel’s Life");
            foreach(Control c in new Control[]{_brand,_phase,Clock})c.MouseDown+=Drag;
            MouseDown+=Drag;
            Resize+=(_,_)=>RoundCorners();
            Shown+=(_,_)=>{ApplyLayout(DeviceDpi);Place(Screen.FromRectangle(Bounds).WorkingArea);};
            DpiChanged+=(_,_)=>{
                // Run after WinForms processes the suggested DPI rectangle.
                if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>{
                    if(!IsDisposed){ApplyLayout(DeviceDpi);if(Visible)Place(Screen.FromRectangle(Bounds).WorkingArea);}
                }));
            };
            _layoutReady=true;
            ApplyLayout(DeviceDpi);
        }
        private Label LabelAt(string text,int x,int y,int w,int h,float font,Color color,FontStyle style)
        {
            var l=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=color,
                BackColor=Color.Transparent,TextAlign=ContentAlignment.MiddleLeft};
            Controls.Add(l);_layout.Add(new LayoutSpec(l,new Rectangle(x,y,w,h),font,style));return l;
        }
        private Button ButtonAt(string text,int x,int y,int w,int h,Color bg,Color fg,float points=9)
        {
            var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,h),BackColor=bg,
                ForeColor=fg,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;
            Controls.Add(b);_layout.Add(new LayoutSpec(b,new Rectangle(x,y,w,h),points,FontStyle.Bold));return b;
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if(_layoutReady)ApplyLayout(DeviceDpi);
        }
        // Shared by real DPI notifications and the hosted synthetic matrix.
        // Explicit pixel fonts avoid a second scaling of point-size fonts.
        internal void ApplyLayout(int dpi)
        {
            if(!_layoutReady||dpi is <48 or >768)return;
            bool changed=_layoutDpi!=dpi;
            _layoutDpi=dpi;
            int Px(int value)=>(int)Math.Round(value*dpi/96.0);
            SuspendLayout();
            try
            {
                ClientSize=new Size(Px(360),Px(218));
                foreach(var spec in _layout)
                {
                    var b=spec.Bounds;
                    spec.Control.SetBounds(Px(b.Left),Px(b.Top),Px(b.Right)-Px(b.Left),Px(b.Bottom)-Px(b.Top));
                    if(changed||!_ownedFonts.ContainsKey(spec.Control))
                    {
                        var font=new Font("Segoe UI",spec.Points*4f/3f*dpi/96f,spec.Style,GraphicsUnit.Pixel);
                        _ownedFonts.TryGetValue(spec.Control,out var old);
                        spec.Control.Font=font;
                        _ownedFonts[spec.Control]=font;
                        old?.Dispose();
                    }
                }
            }
            finally{ResumeLayout(false);}
            RoundCorners();Invalidate();
        }
        private void RoundCorners()
        {
            if(ClientSize.Width<2||ClientSize.Height<2)return;
            using var path=new GraphicsPath();
            int d=Math.Min((int)Math.Round(22*_layoutDpi/96.0),Math.Min(ClientSize.Width,ClientSize.Height));
            var w=ClientSize.Width;var h=ClientSize.Height;
            path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
            path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();
            var old=Region;Region=new Region(path);old?.Dispose();
        }
        private void Drag(object? sender,MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left)return;
            ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);_placed=true;
            Place(Screen.FromRectangle(Bounds).WorkingArea);
        }
        internal void Place(Rectangle work)
        {
            int margin=(int)Math.Round(18*DeviceDpi/96.0);
            Point desired=_placed?Location:new Point(work.Right-Width-margin,work.Bottom-Height-margin);
            var actual=_placed?Screen.FromRectangle(Bounds).WorkingArea:work;
            Location=ClampToWorkArea(desired,Size,actual);
            _placed=true;
        }
        internal bool TextFits()
        {
            foreach(Control c in new Control[]{Clock,_phase,_brand,OpenApp,Dismiss,Toggle,MusicToggle,Previous,Next})
            {
                using var dc=c.CreateGraphics();
                var measured=TextRenderer.MeasureText(dc,c.Text,c.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
                int padding=(int)Math.Ceiling(4*_layoutDpi/96.0);
                if(measured.Width+padding>c.ClientSize.Width||measured.Height+padding>c.ClientSize.Height||
                    !ClientRectangle.Contains(c.Bounds))return false;
            }
            return true;
        }
        // Keep commands unavailable until the authoritative result is rendered.
        internal void SuspendCommands()
        {
            Toggle.Enabled=MusicToggle.Enabled=Previous.Enabled=Next.Enabled=false;
        }
        internal void Render(Snapshot state)
        {
            Toggle.Enabled=true;
            bool es=state.Spanish,paused=state.Status=="paused";
            _accent=state.Mode=="break"?BreakAccent:Accent;
            _phase.ForeColor=_accent;
            _phase.Text=state.Mode=="break"?(es?"DESCANSO":"BREAK"):(es?"ENFOQUE":"FOCUS");
            if(paused)_phase.Text+=es?" · PAUSA":" · PAUSED";
            Clock.Text=$"{state.Seconds/60:00}:{state.Seconds%60:00}";
            Toggle.Text=paused?(es?"Reanudar":"Resume"):(es?"Pausar":"Pause");
            Toggle.BackColor=_accent;OpenApp.Text=es?"Abrir":"Open";
            _track.Text=(es?"Música · ":"Music · ")+(string.IsNullOrWhiteSpace(state.Track)?(es?"Sin pista":"No track"):state.Track);
            MusicToggle.Text=state.MusicPlaying?(es?"Pausar música":"Pause music"):(es?"Reproducir música":"Play music");
            MusicToggle.Enabled=state.MusicAvailable;
            Previous.Enabled=Next.Enabled=state.CanNavigate;
            Previous.AccessibleName=es?"Pista anterior":"Previous track";
            Next.AccessibleName=es?"Pista siguiente":"Next track";
            _tips.SetToolTip(Previous,Previous.AccessibleName);_tips.SetToolTip(Next,Next.AccessibleName);
            _tips.SetToolTip(_track,state.Track);
            _progress=Math.Clamp(1.0-state.Seconds/(double)state.Total,0,1);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            float scale=_layoutDpi/96f;
            if(_icon is not null)e.Graphics.DrawIcon(_icon,new Rectangle((int)(11*scale),(int)(12*scale),(int)(19*scale),(int)(19*scale)));
            using var border=new Pen(Color.FromArgb(95,_accent),Math.Max(1,scale));
            e.Graphics.DrawLine(border,16*scale,scale,ClientSize.Width-16*scale,scale);
            var track=new RectangleF(17*scale,139*scale,Math.Max(1,ClientSize.Width-34*scale),4*scale);
            using var dark=new SolidBrush(Color.FromArgb(52,65,87));
            using var bright=new SolidBrush(_accent);
            e.Graphics.FillRectangle(dark,track);
            if(_progress>0)e.Graphics.FillRectangle(bright,track.X,track.Y,(float)(track.Width*_progress),track.Height);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)_tips.Dispose();
            base.Dispose(disposing);
            if(disposing){foreach(var font in _ownedFonts.Values)font.Dispose();_ownedFonts.Clear();}
        }
    }
}
