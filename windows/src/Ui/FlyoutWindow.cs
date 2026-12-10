using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LimitTesting;

sealed class FlyoutWindow : Window
{
    private const double PanelWidth = 580;
    private const double EdgeGap = 12;

    private readonly UsageStore store;
    private readonly PanelActions actions;
    private readonly StackPanel host = new();
    private readonly Border frame;
    private readonly TranslateTransform slide = new();
    private readonly DispatcherTimer clock;

    public FlyoutWindow(UsageStore store, Action exit)
    {
        this.store = store;
        actions = new PanelActions(
            id => store.Select(id),
            id => _ = store.RefreshAsync(id),
            () => _ = store.RefreshAllAsync(),
            OpenInBrowser,
            exit,
            choice =>
            {
                Settings.SelectedTheme = choice;
                Render();
            });

        Title = AppInfo.Name;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = PanelWidth;
        SizeToContent = SizeToContent.Height;
        FontFamily = Theme.Label;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        frame = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Child = host,
            RenderTransform = slide
        };
        Content = frame;

        clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        clock.Tick += (_, _) => Render();

        SourceInitialized += (_, _) => Native.StyleAsFlyout(this);
        Deactivated += (_, _) => HidePanel();
        SizeChanged += (_, _) => { if (IsVisible) PlaceAboveTray(); };
        PreviewKeyDown += OnKeyDown;
        store.Changed += () => { if (IsVisible) Render(); };
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        Closed += (_, _) => SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
    }

    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;

    public void TogglePanel()
    {
        if (IsVisible)
        {
            HidePanel();
            return;
        }
        if ((DateTime.UtcNow - LastHiddenUtc).TotalMilliseconds < 300) return;
        ShowPanel();
    }

    public void ShowPanel()
    {
        Render();
        if (!IsVisible) Show();
        UpdateLayout();
        PlaceAboveTray();
        Activate();
        Native.BringToFront(this);
        Animate();
        clock.Start();
        store.PanelOpened();
    }

    public void HidePanel()
    {
        if (!IsVisible) return;
        clock.Stop();
        Hide();
        LastHiddenUtc = DateTime.UtcNow;
    }

    private void Render()
    {
        Theme.Apply(Settings.SelectedTheme);
        Background = Theme.Background;
        Foreground = Theme.Ink;
        frame.BorderBrush = Theme.Edge;
        PanelBuilder.Build(host, store, DateTimeOffset.Now, actions);
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle or UserPreferenceCategory.Color)
        {
            Dispatcher.InvokeAsync(() => { if (IsVisible) Render(); });
        }
    }

    private void PlaceAboveTray()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - EdgeGap;
        Top = Math.Max(area.Top + EdgeGap, area.Bottom - ActualHeight - EdgeGap);
    }

    private void Animate()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            frame.BeginAnimation(OpacityProperty, null);
            slide.Y = 0;
            frame.Opacity = 1;
            return;
        }
        var duration = TimeSpan.FromMilliseconds(220);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, duration) { EasingFunction = ease });
        frame.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            HidePanel();
            e.Handled = true;
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
        if (e.Key == Key.R && store.Selected is ProviderId selected)
        {
            _ = store.RefreshAsync(selected);
            e.Handled = true;
            return;
        }
        var index = e.Key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            _ => -1
        };
        if (index >= 0 && index < store.Available.Count)
        {
            store.Select(store.Available[index]);
            e.Handled = true;
        }
    }

    private void OpenInBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
        HidePanel();
    }
}
