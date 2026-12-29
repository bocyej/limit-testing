using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LimitTesting;

sealed record PanelActions(
    Action<ProviderId> Select,
    Action<ProviderId> Refresh,
    Action CheckAgain,
    Action<string> Open,
    Action Exit,
    Action<ThemeChoice> SetTheme);

static class PanelBuilder
{
    private const double Gap = 8;

    public static void Build(Panel host, UsageStore store, DateTimeOffset now, PanelActions actions)
    {
        host.Children.Clear();
        if (store.Selected is ProviderId selected)
        {
            if (store.Available.Count > 1) host.Children.Add(TabBar(store.Available, selected, actions.Select));
            AddProvider(host, selected, store.State(selected), now, actions);
        }
        else if (store.HasDetected)
        {
            host.Children.Add(Spaced(NoProviders(store.IsDetecting, actions.CheckAgain)));
        }
        else
        {
            host.Children.Add(Spaced(Loading("Looking for your AI tools…")));
        }
        host.Children.Add(Spaced(ActionsRow(store.Selected, actions)));
        host.Children.Add(Footer(FooterMessage(store), actions.SetTheme));
    }

    private static string FooterMessage(UsageStore store)
    {
        if (store.Selected is not ProviderId id) return "";
        var state = store.State(id);
        return state.Snapshot is not null && state.ErrorMessage is string message ? message : "";
    }

    private static FrameworkElement Spaced(FrameworkElement element, double top = Gap)
    {
        element.Margin = new Thickness(0, top, 0, 0);
        return element;
    }

    private static UIElement TabBar(IReadOnlyList<ProviderId> providers, ProviderId selected, Action<ProviderId> onSelect)
    {
        var grid = new UniformGrid { Rows = 1 };
        foreach (var id in providers)
        {
            var isSelected = id == selected;
            var button = new Button
            {
                Template = Theme.ButtonTemplate,
                Content = new TextBlock
                {
                    Text = ProviderInfo.Name(id).ToUpperInvariant(),
                    FontFamily = Theme.Label,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                },
                Background = isSelected ? Theme.Ink : Brushes.Transparent,
                Foreground = isSelected ? Theme.Background : Theme.Dim,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1.5),
                Height = 32,
                Margin = new Thickness(2, 0, 2, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                FocusVisualStyle = null
            };
            System.Windows.Automation.AutomationProperties.SetName(button, ProviderInfo.Name(id));
            button.Click += (_, _) => onSelect(id);
            grid.Children.Add(button);
        }
        return new Border
        {
            Background = Theme.Tile,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(2, 4, 2, 4),
            Child = grid
        };
    }

    private static void AddProvider(Panel host, ProviderId id, ProviderState state, DateTimeOffset now, PanelActions actions)
    {
        var snapshot = state.Snapshot;
        var top = Kit.Columns(new GridLength(1.3, GridUnitType.Star), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star));
        var header = Header(id, state, now, () => actions.Refresh(id));
        var remainingInfo = snapshot?.InfoRows.ToList() ?? new List<InfoRow>();

        if (snapshot?.DateTile is DateTile date)
        {
            top.Children.Add(Kit.Place(header, 0));
            top.Children.Add(Kit.Place(Padded(ValueTile(date.IsEstimate ? $"{date.Label} (est.)" : date.Label, Format.MonthDay(date.Date)), left: Gap), 1));
            top.Children.Add(Kit.Place(Padded(ValueTile("Days remaining", Format.DaysRemaining(date.Date, now).ToString()), left: Gap), 2));
        }
        else if (remainingInfo.Count > 0)
        {
            var info = remainingInfo[0];
            remainingInfo.RemoveAt(0);
            top.Children.Add(Kit.Place(header, 0));
            top.Children.Add(Kit.Place(Padded(ValueTile(info.Title, info.Value), left: Gap), 1, 2));
        }
        else
        {
            top.Children.Add(Kit.Place(header, 0, 3));
        }
        host.Children.Add(Spaced(top));

        if (snapshot is null)
        {
            host.Children.Add(Spaced(state.ErrorMessage is string message
                ? ErrorTile(message, () => actions.Refresh(id))
                : Loading($"Loading your {ProviderInfo.Name(id)} usage…")));
            return;
        }

        if (!snapshot.ReportsUsage) host.Children.Add(Spaced(NotReported(id)));

        var meters = snapshot.Meters;
        for (var index = 0; index < meters.Count; index += 2)
        {
            var row = Kit.Columns(new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star));
            var single = index + 1 >= meters.Count;
            row.Children.Add(Kit.Place(MeterTile(meters[index], now, single), 0, single ? 2 : 1));
            if (!single) row.Children.Add(Kit.Place(Padded(MeterTile(meters[index + 1], now, false), left: Gap), 1));
            host.Children.Add(Spaced(row));
        }

        foreach (var info in remainingInfo)
        {
            host.Children.Add(Spaced(ValueTile(info.Title, info.Value)));
        }

    }

    private static FrameworkElement Padded(FrameworkElement element, double left)
    {
        element.Margin = new Thickness(left, 0, 0, 0);
        return element;
    }

    private static FrameworkElement Header(ProviderId id, ProviderState state, DateTimeOffset now, Action onRefresh)
    {
        var titleRow = new DockPanel { LastChildFill = true };
        if (state.Snapshot?.Plan is string plan)
        {
            var chip = new Border
            {
                Background = Theme.TileRaised,
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(9, 2, 9, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                Child = Kit.Caps(plan, Theme.Ink, 11)
            };
            DockPanel.SetDock(chip, Dock.Right);
            titleRow.Children.Add(chip);
        }
        titleRow.Children.Add(Kit.Display(ProviderInfo.Name(id), 22));

        var hasError = state.ErrorMessage is not null && state.Snapshot is not null;
        var status = state.IsLoading ? "Updating…"
            : hasError ? "Update failed"
            : state.Snapshot is { } snapshot ? Format.Relative(snapshot.FetchedAt, now)
            : "Refresh";
        var tint = hasError ? Theme.Warn : Theme.Dim;
        var refresh = new Button
        {
            Template = Theme.ButtonTemplate,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(0, 2, 6, 2),
            Margin = new Thickness(-1.5, 2.5, 0, -3.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null,
            ToolTip = state.ErrorMessage ?? "Refresh (Ctrl+R)",
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock { Text = "\uE72C", FontFamily = Theme.Icons, FontSize = 11, Foreground = tint, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) },
                    new TextBlock { Text = status, FontFamily = Theme.Label, FontSize = 12, Foreground = tint, VerticalAlignment = VerticalAlignment.Center }
                }
            }
        };
        System.Windows.Automation.AutomationProperties.SetName(refresh, $"Refresh {ProviderInfo.Name(id)} usage");
        refresh.Click += (_, _) => onRefresh();

        return Kit.Tile(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { titleRow, refresh } });
    }

    private static FrameworkElement ValueTile(string label, string value) =>
        Kit.Tile(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                Kit.Caps(label),
                Spaced(Kit.Display(value, 22), 6)
            }
        });

    private static FrameworkElement MeterTile(Meter meter, DateTimeOffset now, bool wide)
    {
        var tint = Theme.For(UsageLevels.From(meter.Utilization));
        var footnote = meter.Caption ?? (meter.ResetsAt is { } reset ? Format.ResetText(reset, now) : "");
        var foot = Kit.Columns(new GridLength(1, GridUnitType.Auto), new GridLength(1, GridUnitType.Star));
        foot.Children.Add(Kit.Place(Kit.Caps(Format.Remaining(meter.Utilization), tint), 0));
        var right = Kit.Caps(footnote, tint);
        right.HorizontalAlignment = HorizontalAlignment.Right;
        right.Margin = new Thickness(8, 0, 0, 0);
        foot.Children.Add(Kit.Place(right, 1));

        var stack = new StackPanel
        {
            Children =
            {
                Kit.Caps(meter.Title),
                Spaced(Kit.Display(Format.Percent(meter.Utilization), 34), 8),
                Spaced(new DottedBar(meter.Fraction, tint, 16), 8),
                Spaced(foot, 6)
            }
        };

        if (meter.SubMeters.Count > 0)
        {
            Panel subs = wide ? new UniformGrid { Columns = 2 } : new StackPanel();
            for (var index = 0; index < meter.SubMeters.Count; index++)
            {
                var sub = SubMeterRow(meter.SubMeters[index]);
                if (wide) sub.Margin = new Thickness(index % 2 == 0 ? 0 : 8, 8, index % 2 == 0 ? 8 : 0, 0);
                else sub.Margin = new Thickness(0, 8, 0, 0);
                subs.Children.Add(sub);
            }
            stack.Children.Add(subs);
        }

        var tile = Kit.Tile(stack);
        System.Windows.Automation.AutomationProperties.SetName(tile,
            $"{meter.Title}: {Format.Percent(meter.Utilization)} used. {footnote}");
        return tile;
    }

    private static FrameworkElement SubMeterRow(SubMeter sub)
    {
        var head = Kit.Columns(new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Auto));
        head.Children.Add(Kit.Place(Kit.Caps(sub.Title), 0));
        head.Children.Add(Kit.Place(Kit.Display(Format.Percent(sub.Utilization), 13), 1));
        return new StackPanel
        {
            Children =
            {
                head,
                Spaced(new DottedBar(sub.Fraction, Theme.For(UsageLevels.From(sub.Utilization)), 8), 4)
            }
        };
    }

    private static FrameworkElement NotReported(ProviderId id) =>
        Kit.Tile(new StackPanel
        {
            Children =
            {
                Kit.Caps("Usage not reported"),
                Kit.Display("--", 34, Theme.Dim),
                Kit.Body($"You're signed in, but {ProviderInfo.Name(id)} isn't sharing usage numbers right now. Check it on the web.")
            }
        });

    private static FrameworkElement ErrorTile(string message, Action onRetry)
    {
        var text = Kit.Body(message, 13, Theme.Ink);
        text.TextAlignment = TextAlignment.Center;
        var retry = Kit.Pill("Try again", false, onRetry);
        retry.Background = Theme.TileRaised;
        retry.HorizontalAlignment = HorizontalAlignment.Center;
        retry.Margin = new Thickness(0, 12, 0, 0);
        return Kit.Tile(new StackPanel { Margin = new Thickness(8, 12, 8, 12), Children = { text, retry } });
    }

    private static FrameworkElement Loading(string text)
    {
        var label = Kit.Caps(text);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        var tile = Kit.Tile(label);
        tile.MinHeight = 110;
        return tile;
    }

    private static FrameworkElement NoProviders(bool isChecking, Action onCheck)
    {
        var stack = new StackPanel
        {
            Children =
            {
                Kit.Display("No AI tools found", 20),
                Spaced(Kit.Body("Limit Testing reads the sign-in your AI tools already saved on this PC. Sign in to one of these, then check again."), 6)
            }
        };
        foreach (var id in ProviderInfo.All)
        {
            stack.Children.Add(Spaced(Kit.Caps(ProviderInfo.Name(id), Theme.Ink), 10));
            stack.Children.Add(Kit.Body(ProviderInfo.SetupHint(id), 12, Theme.Dim));
        }
        var check = Kit.Pill(isChecking ? "Checking…" : "Check again", false, onCheck);
        check.Background = Theme.TileRaised;
        check.HorizontalAlignment = HorizontalAlignment.Left;
        stack.Children.Add(Spaced(check, 14));
        return Kit.Tile(stack);
    }

    private static FrameworkElement ActionsRow(ProviderId? selected, PanelActions actions)
    {
        var grid = Kit.Columns(new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Auto));
        if (selected is ProviderId id)
        {
            grid.Children.Add(Kit.Place(Kit.Pill(ProviderInfo.OpenTitle(id), true, () => actions.Open(ProviderInfo.ChatUrl(id))), 0));
        }
        var exit = Kit.Pill("Exit", false, actions.Exit);
        exit.Margin = new Thickness(Gap, 0, 0, 0);
        grid.Children.Add(Kit.Place(exit, 1));
        return grid;
    }

    private static FrameworkElement Footer(string message, Action<ThemeChoice> setTheme)
    {
        var grid = Kit.Columns(new GridLength(1, GridUnitType.Auto), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Auto));
        grid.Children.Add(Kit.Place(ThemeSwitch(Settings.SelectedTheme, setTheme), 0));
        var note = new TextBlock
        {
            Text = message,
            FontFamily = Theme.Label,
            FontSize = 11,
            Foreground = Theme.Warn,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = message.Length > 0 ? message : null
        };
        grid.Children.Add(Kit.Place(note, 1));
        grid.Children.Add(Kit.Place(new TextBlock
        {
            Text = $"v{AppInfo.Version}",
            FontFamily = Theme.Label,
            FontSize = 11,
            Foreground = Theme.Faint,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        }, 2));
        grid.Margin = new Thickness(0, Gap, 0, 0);
        return grid;
    }

    private static FrameworkElement ThemeSwitch(ThemeChoice current, Action<ThemeChoice> onSelect)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var choice in new[] { ThemeChoice.Light, ThemeChoice.Auto, ThemeChoice.Dark })
        {
            var isOn = choice == current;
            var button = new Button
            {
                Template = Theme.ButtonTemplate,
                Content = ThemeIcon(choice, isOn ? Theme.Background : Theme.Dim),
                Background = isOn ? Theme.Ink : Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1.5),
                Width = 30,
                Height = 24,
                Margin = new Thickness(choice == ThemeChoice.Light ? 0 : 2, 0, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                FocusVisualStyle = null,
                ToolTip = $"{choice} theme"
            };
            System.Windows.Automation.AutomationProperties.SetName(button, $"{choice} theme");
            button.Click += (_, _) => onSelect(choice);
            row.Children.Add(button);
        }
        return new Border
        {
            Background = Theme.Tile,
            CornerRadius = new CornerRadius(99),
            Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = row
        };
    }

    private static UIElement ThemeIcon(ThemeChoice choice, Brush brush)
    {
        var icon = new Grid { Width = 14, Height = 14 };
        switch (choice)
        {
            case ThemeChoice.Light:
                icon.Children.Add(new Path
                {
                    Data = Geometry.Parse("M7,0.8 L7,2.4 M7,11.6 L7,13.2 M0.8,7 L2.4,7 M11.6,7 L13.2,7 M2.6,2.6 L3.7,3.7 M10.3,10.3 L11.4,11.4 M2.6,11.4 L3.7,10.3 M10.3,3.7 L11.4,2.6"),
                    Stroke = brush,
                    StrokeThickness = 1.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                icon.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = brush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                break;
            case ThemeChoice.Auto:
                icon.Children.Add(new Ellipse { Width = 12, Height = 12, Stroke = brush, StrokeThickness = 1.4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                icon.Children.Add(new Path { Data = Geometry.Parse("M7,1.7 A5.3,5.3 0 0 0 7,12.3 Z"), Fill = brush });
                break;
            default:
                icon.Children.Add(new Path { Data = Geometry.Parse("M8.6,1.2 A6,6 0 1 0 12.8,9.4 A4.6,4.6 0 0 1 8.6,1.2 Z"), Fill = brush });
                break;
        }
        return icon;
    }
}
