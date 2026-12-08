using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LimitTesting;

static class PanelBuilder
{
    public static void Build(Panel host, Palette palette, UsageStore store, DateTimeOffset now, Action refresh, Action open, Action exit)
    {
        host.Children.Clear();
        var state = store.State;
        var body = new StackPanel { Margin = new Thickness(16, 16, 16, 12) };
        body.Children.Add(Header(palette, state, now, refresh));

        if (state.Snapshot is { } snapshot)
        {
            if (snapshot.DateTile is { } renewal) body.Children.Add(RenewalCard(palette, renewal, now));
            body.Children.Add(UsageColumns(palette, snapshot, now));
            if (snapshot.Offers.Count > 0) body.Children.Add(Offers(palette, snapshot.Offers));
            if (state.ErrorMessage is string message) body.Children.Add(Note(palette, message));
        }
        else if (state.ErrorMessage is string message)
        {
            body.Children.Add(ErrorBlock(palette, message, refresh));
        }
        else
        {
            body.Children.Add(Center(Label(palette, "Loading your usage…", 12, palette.TextSecondary), 140));
        }

        host.Children.Add(body);
        host.Children.Add(Footer(palette, open, exit));
    }

    private static TextBlock Label(Palette palette, string text, double size, Brush? color = null, FontWeight? weight = null) => new()
    {
        Text = text,
        FontFamily = Theme.Font,
        FontSize = size,
        FontWeight = weight ?? FontWeights.Normal,
        Foreground = color ?? palette.Text,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static Grid Row(UIElement left, UIElement right)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private static FrameworkElement Bar(Palette palette, double fraction, Brush fill)
    {
        var clamped = Math.Clamp(fraction, 0, 1);
        var grid = new Grid { Height = 4, Margin = new Thickness(0, 6, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(clamped, 0.0001), GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - clamped, 0.0001), GridUnitType.Star) });
        var track = new Border { Background = palette.Track, CornerRadius = new CornerRadius(2) };
        Grid.SetColumnSpan(track, 2);
        grid.Children.Add(track);
        if (clamped > 0)
        {
            grid.Children.Add(new Border { Background = fill, CornerRadius = new CornerRadius(2) });
        }
        return grid;
    }

    private static UIElement Header(Palette palette, ProviderState state, DateTimeOffset now, Action refresh)
    {
        var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Label(palette, AppInfo.Name, 16, null, FontWeights.SemiBold));
        if (state.Snapshot?.Plan is string plan)
        {
            title.Children.Add(new Border
            {
                Background = palette.Badge,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 1, 8, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Label(palette, PlanLabel(plan), 12, palette.BadgeText)
            });
        }

        var hasError = state.ErrorMessage is not null && state.Snapshot is not null;
        var status = state.IsLoading ? "Updating…"
            : hasError ? "Update failed"
            : state.Snapshot is { } snapshot ? Format.Relative(snapshot.FetchedAt, now)
            : "Refresh";
        var tint = hasError ? palette.Warn : palette.TextSecondary;
        var button = new Button
        {
            Template = Theme.ButtonTemplate,
            Background = Brushes.Transparent,
            BorderBrush = palette.Accent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 3, 6, 3),
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null,
            ToolTip = state.ErrorMessage ?? "Refresh (Ctrl+R)",
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock { Text = "\uE72C", FontFamily = Theme.Icons, FontSize = 11, Foreground = tint, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) },
                    Label(palette, status, 12, tint)
                }
            }
        };
        System.Windows.Automation.AutomationProperties.SetName(button, "Refresh Claude usage");
        button.Click += (_, _) => refresh();

        var row = Row(title, button);
        row.Margin = new Thickness(0, 0, 0, 12);
        return row;
    }

    private static string PlanLabel(string plan) =>
        plan.EndsWith("plan", StringComparison.OrdinalIgnoreCase) ? plan : $"{plan} Plan";

    private static UIElement RenewalCard(Palette palette, DateTile renewal, DateTimeOffset now)
    {
        var row = Row(
            Label(palette, $"Renews {Format.MonthDay(renewal.Date)}", 12, palette.TextSecondary),
            Label(palette, Format.DaysUntil(renewal.Date, now), 12, palette.TextSecondary));
        row.Margin = new Thickness(0, 0, 0, 12);
        return row;
    }

    private static UIElement UsageColumns(Palette palette, ProviderSnapshot snapshot, DateTimeOffset now)
    {
        var meters = snapshot.Meters;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (meters.Count == 0)
        {
            var empty = Label(palette, "Claude didn't report any usage this time.", 13, palette.TextSecondary);
            Grid.SetColumnSpan(empty, 2);
            grid.Children.Add(empty);
        }
        for (var row = 0; row < Math.Max(1, (meters.Count + 1) / 2); row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (var index = 0; index < meters.Count; index++)
        {
            var column = MeterColumn(palette, meters[index], now);
            var isLeft = index % 2 == 0;
            var single = isLeft && index == meters.Count - 1;
            column.Margin = new Thickness(isLeft ? 0 : 12, index >= 2 ? 12 : 0, isLeft && !single ? 12 : 0, 0);
            Grid.SetRow(column, index / 2);
            Grid.SetColumn(column, isLeft ? 0 : 1);
            Grid.SetColumnSpan(column, single ? 2 : 1);
            grid.Children.Add(column);
        }

        return new Border
        {
            BorderBrush = palette.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 12, 0, 12),
            Child = grid
        };
    }

    private static FrameworkElement MeterColumn(Palette palette, Meter meter, DateTimeOffset now)
    {
        var fill = palette.For(UsageLevels.From(meter.Utilization));
        var footnote = meter.Caption ?? (meter.ResetsAt is { } reset ? Format.ResetText(reset, now) : "");
        var stack = new StackPanel();
        stack.Children.Add(Row(Label(palette, meter.Title, 14), Label(palette, Format.Percent(meter.Utilization), 14, null, FontWeights.SemiBold)));
        stack.Children.Add(Bar(palette, meter.Fraction, fill));
        if (meter.Id == "week")
        {
            stack.Children.Add(Row(Label(palette, "All models", 12, palette.TextSecondary), Label(palette, footnote, 12, palette.TextSecondary)));
        }
        else
        {
            stack.Children.Add(Label(palette, footnote, 12, palette.TextSecondary));
        }
        foreach (var sub in meter.SubMeters)
        {
            var row = Row(Label(palette, sub.Title, 12, palette.TextSecondary), Label(palette, Format.Percent(sub.Utilization), 12, palette.TextSecondary));
            row.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(row);
            stack.Children.Add(Bar(palette, sub.Fraction, palette.For(UsageLevels.From(sub.Utilization))));
        }
        System.Windows.Automation.AutomationProperties.SetName(stack, $"{meter.Title}: {Format.Percent(meter.Utilization)} used. {footnote}");
        return stack;
    }

    private static UIElement Offers(Palette palette, IReadOnlyList<Offer> offers)
    {
        var stack = new StackPanel();
        foreach (var offer in offers)
        {
            var detail = string.Join(" ", new[] { offer.Detail, offer.ExpiresAt is { } expires ? $"Expires {Format.MonthDay(expires)}." : null }
                .Where(part => !string.IsNullOrEmpty(part)));
            var content = new StackPanel();
            content.Children.Add(Label(palette, offer.Title, 13, palette.Success, FontWeights.SemiBold));
            if (detail.Length > 0)
            {
                var text = Label(palette, detail, 12, palette.TextSecondary);
                text.TextWrapping = TextWrapping.Wrap;
                text.Margin = new Thickness(0, 2, 0, 0);
                content.Children.Add(text);
            }
            stack.Children.Add(new Border
            {
                Background = palette.SuccessFill,
                BorderBrush = palette.SuccessLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, stack.Children.Count == 0 ? 0 : 8, 0, 0),
                Child = content
            });
        }
        return new Border
        {
            BorderBrush = palette.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 12, 0, 0),
            Child = stack
        };
    }

    private static UIElement Note(Palette palette, string message)
    {
        var text = Label(palette, message, 11, palette.Warn);
        text.Margin = new Thickness(0, 10, 0, 0);
        text.ToolTip = message;
        return text;
    }

    private static UIElement ErrorBlock(Palette palette, string message, Action retry)
    {
        var text = Label(palette, message, 13);
        text.TextWrapping = TextWrapping.Wrap;
        text.TextAlignment = TextAlignment.Center;
        var button = ActionButton(palette, "Try again", false, retry);
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.Margin = new Thickness(0, 12, 0, 0);
        var stack = new StackPanel { Margin = new Thickness(12, 24, 12, 24), Children = { text, button } };
        return stack;
    }

    private static UIElement Center(FrameworkElement child, double minHeight)
    {
        child.HorizontalAlignment = HorizontalAlignment.Center;
        child.VerticalAlignment = VerticalAlignment.Center;
        return new Grid { MinHeight = minHeight, Children = { child } };
    }

    private static Button ActionButton(Palette palette, string text, bool primary, Action onClick)
    {
        var button = new Button
        {
            Template = Theme.ButtonTemplate,
            Content = new TextBlock { Text = text, FontFamily = Theme.Font, FontSize = 13 },
            Background = primary ? palette.Accent : palette.Surface,
            Foreground = primary ? palette.OnAccent : palette.Text,
            BorderBrush = primary ? Brushes.Transparent : palette.Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 0, 12, 0),
            Height = 32,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static UIElement Footer(Palette palette, Action open, Action exit)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(ActionButton(palette, "Open chat", true, open));
        var exitButton = ActionButton(palette, "Exit", false, exit);
        exitButton.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(exitButton);
        var version = Label(palette, $"v{AppInfo.Version}", 11, palette.TextSecondary);
        version.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Background = palette.Card,
            BorderBrush = palette.Line,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 12, 16, 12),
            Child = Row(version, buttons)
        };
    }
}
