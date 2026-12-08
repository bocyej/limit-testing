using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly Dictionary<ProviderId, IUsageProvider> providers = new()
    {
        [ProviderId.Claude] = new ClaudeProvider(),
        [ProviderId.ChatGpt] = new ChatGptProvider(),
        [ProviderId.Gemini] = new GeminiProvider(),
        [ProviderId.Copilot] = new CopilotProvider()
    };
    private readonly Dictionary<ProviderId, ProviderState> states = new();
    private CancellationTokenSource? polling;

    public UsageStore(Dispatcher dispatcher)
    {
        this.dispatcher = dispatcher;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        StartPolling(TimeSpan.Zero);
    }

    public event Action? Changed;

    public IReadOnlyList<ProviderId> Available { get; private set; } = Array.Empty<ProviderId>();
    public ProviderId? Selected { get; private set; }
    public bool HasDetected { get; private set; }
    public bool IsDetecting { get; private set; }

    public ProviderState State(ProviderId id) => states.TryGetValue(id, out var state) ? state : ProviderState.Empty;

    public void Select(ProviderId id)
    {
        if (!Available.Contains(id)) return;
        Selected = id;
        Settings.SelectedProvider = id.ToString();
        Changed?.Invoke();
        RefreshIfStale(id);
    }

    public void PanelOpened()
    {
        if (Selected is ProviderId id) RefreshIfStale(id);
        else if (!IsDetecting) _ = RefreshAllAsync();
    }

    public void RefreshIfStale(ProviderId id)
    {
        var state = State(id);
        if (state.IsLoading) return;
        if (state.Snapshot is { } snapshot && DateTimeOffset.Now - snapshot.FetchedAt < StaleAfter) return;
        _ = RefreshAsync(id);
    }

    public async Task RefreshAllAsync()
    {
        await DetectAsync();
        await Task.WhenAll(Available.Select(RefreshAsync));
    }

    public async Task RefreshAsync(ProviderId id)
    {
        if (!providers.TryGetValue(id, out var provider) || State(id).IsLoading) return;
        Update(id, State(id) with { IsLoading = true });
        try
        {
            var snapshot = await provider.FetchAsync();
            Update(id, new ProviderState(snapshot, false, null));
        }
        catch (Exception error)
        {
            Update(id, State(id) with { IsLoading = false, ErrorMessage = ProviderMessages.For(error, id) });
        }
    }

    public string TooltipText()
    {
        var lines = new List<string> { AppInfo.Name };
        foreach (var id in Available)
        {
            var meters = State(id).Snapshot?.Meters;
            if (meters is null || meters.Count == 0)
            {
                lines.Add($"{ProviderInfo.Name(id)}: --");
                continue;
            }
            var parts = meters.Take(2).Select(meter => $"{ShortLabel(meter.Title)} {Format.Percent(meter.Utilization)}");
            lines.Add($"{ProviderInfo.Name(id)}: {string.Join(", ", parts)}");
        }
        var text = string.Join("\n", lines);
        return text.Length <= 127 ? text : text[..127];
    }

    private static string ShortLabel(string title) => title switch
    {
        "Current session" => "session",
        "This week" => "week",
        "Today" => "today",
        "Premium requests" => "month",
        _ => title.ToLowerInvariant()
    };

    private async Task DetectAsync()
    {
        if (IsDetecting) return;
        IsDetecting = true;
        Changed?.Invoke();
        var found = new List<ProviderId>();
        foreach (var id in ProviderInfo.All)
        {
            bool has;
            try
            {
                has = await providers[id].HasCredentialsAsync();
            }
            catch (Exception)
            {
                has = false;
            }
            if (has) found.Add(id);
        }
        Available = found;
        foreach (var stale in states.Keys.Where(key => !found.Contains(key)).ToList()) states.Remove(stale);
        if (Selected is not ProviderId current || !found.Contains(current))
        {
            var stored = Enum.TryParse<ProviderId>(Settings.SelectedProvider, out var parsed) ? parsed : (ProviderId?)null;
            Selected = stored is ProviderId remembered && found.Contains(remembered) ? remembered : found.Count > 0 ? found[0] : (ProviderId?)null;
        }
        IsDetecting = false;
        HasDetected = true;
        Changed?.Invoke();
    }

    private void Update(ProviderId id, ProviderState state)
    {
        states[id] = state;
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
                await RefreshAllAsync();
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
