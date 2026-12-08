using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LimitTesting;

sealed class UsageStore : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan WakeDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(1);

    private readonly Dispatcher dispatcher;
    private readonly ClaudeProvider provider = new();
    private CancellationTokenSource? polling;

    public UsageStore(Dispatcher dispatcher)
    {
        this.dispatcher = dispatcher;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        StartPolling(TimeSpan.Zero);
    }

    public event Action? Changed;

    public ProviderState State { get; private set; } = ProviderState.Empty;

    public void PanelOpened()
    {
        if (State.IsLoading) return;
        if (State.Snapshot is { } snapshot && DateTimeOffset.Now - snapshot.FetchedAt < StaleAfter) return;
        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (State.IsLoading) return;
        Update(State with { IsLoading = true });
        try
        {
            var snapshot = await provider.FetchAsync();
            Update(new ProviderState(snapshot, false, null));
        }
        catch (Exception error)
        {
            Update(State with { IsLoading = false, ErrorMessage = ProviderMessages.For(error) });
        }
    }

    private void Update(ProviderState state)
    {
        State = state;
        Changed?.Invoke();
    }

    private void StartPolling(TimeSpan delay)
    {
        polling?.Cancel();
        polling = new CancellationTokenSource();
        _ = PollAsync(delay, polling.Token);
    }

    private void StopPolling()
    {
        polling?.Cancel();
        polling = null;
    }

    private async Task PollAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, token);
            while (!token.IsCancellationRequested)
            {
                await RefreshAsync();
                await Task.Delay(RefreshInterval, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        dispatcher.InvokeAsync(() =>
        {
            if (e.Mode == PowerModes.Suspend) StopPolling();
            else if (e.Mode == PowerModes.Resume) StartPolling(WakeDelay);
        });
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        StopPolling();
    }
}
