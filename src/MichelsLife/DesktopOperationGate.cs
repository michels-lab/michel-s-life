namespace MichelsLife;

// Single UI-thread admission boundary. Native actions may await the WebView
// or display a modal dialog; exiting must drain them before taking a snapshot.
// A navigation epoch fences replies even when the new URL equals the old one.
internal sealed class DesktopOperationGate
{
    private bool _suspended;
    private int _active;
    private TaskCompletionSource<bool>? _idle;
    private ulong? _navigation;
    internal long Epoch { get; private set; }
    internal bool DocumentReady => !_navigation.HasValue;
    internal bool IsCurrent(long epoch) => DocumentReady && Epoch == epoch;

    internal void NavigationStarting(ulong id) { _navigation=id; Epoch++; }
    internal void NavigationCompleted(ulong id) { if(_navigation==id)_navigation=null; }

    internal IDisposable? TryEnter()
    {
        if(_suspended)return null;
        if(_active++==0)_idle=new(TaskCreationOptions.RunContinuationsAsynchronously);
        return new Lease(this);
    }

    internal async Task<bool> SuspendAndDrainAsync(TimeSpan timeout)
    {
        _suspended=true;
        if(_active==0)return true;
        try { await _idle!.Task.WaitAsync(timeout); return _active==0; }
        catch(TimeoutException) { return false; }
    }

    internal void Resume() => _suspended=false;
    private void Leave()
    {
        if(--_active==0)_idle!.TrySetResult(true);
    }
    private sealed class Lease(DesktopOperationGate owner):IDisposable
    {
        private DesktopOperationGate? _owner=owner;
        public void Dispose()
        {
            var current=_owner;_owner=null;current?.Leave();
        }
    }
}
