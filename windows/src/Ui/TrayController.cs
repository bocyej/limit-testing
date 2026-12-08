using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LimitTesting;

sealed class TrayController : IDisposable
{
    private readonly UsageStore store;
    private readonly FlyoutWindow panel;
    private readonly NotifyIcon icon;
    private readonly Action exit;
    private System.Drawing.Icon? currentIcon;
    private IntPtr currentHandle;
    private string? currentKey;
    private bool disposed;

    public TrayController(UsageStore store, Action exit)
    {
        this.store = store;
        this.exit = exit;
        panel = new FlyoutWindow(store, exit);
        icon = new NotifyIcon
        {
            Text = AppInfo.Name,
            ContextMenuStrip = BuildMenu()
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) panel.TogglePanel();
        };
        UpdateIcon();
        icon.Visible = true;
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add($"Open {AppInfo.Name}", null, (_, _) => panel.ShowPanel());
        menu.Items.Add("Refresh now", null, (_, _) => _ = store.RefreshAsync());
        var startItem = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = Settings.StartsWithWindows
        };
        startItem.CheckedChanged += (_, _) => Settings.StartsWithWindows = startItem.Checked;
        menu.Items.Add(startItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());
        menu.Opening += (_, _) => startItem.Checked = Settings.StartsWithWindows;
        return menu;
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color)
        {
            panel.Dispatcher.InvokeAsync(() =>
            {
                currentKey = null;
                UpdateIcon();
            });
        }
    }

    private void UpdateIcon()
    {
        if (disposed) return;
        var light = Settings.TaskbarUsesLightTheme;
        var key = light.ToString();
        if (key == currentKey) return;
        var next = TrayIcons.Robot(light, out var handle);
        icon.Icon = next;
        currentIcon?.Dispose();
        if (currentHandle != IntPtr.Zero) Native.DestroyIcon(currentHandle);
        currentIcon = next;
        currentHandle = handle;
        currentKey = key;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        icon.Visible = false;
        icon.Dispose();
        currentIcon?.Dispose();
        if (currentHandle != IntPtr.Zero) Native.DestroyIcon(currentHandle);
        panel.Close();
        store.Dispose();
    }
}
