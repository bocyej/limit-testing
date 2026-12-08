using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace LimitTesting;

sealed class Palette
{
    public required SolidColorBrush Surface { get; init; }
    public required SolidColorBrush Card { get; init; }
    public required SolidColorBrush Text { get; init; }
    public required SolidColorBrush TextSecondary { get; init; }
    public required SolidColorBrush Line { get; init; }
    public required SolidColorBrush Track { get; init; }
    public required SolidColorBrush Accent { get; init; }
    public required SolidColorBrush OnAccent { get; init; }
    public required SolidColorBrush Badge { get; init; }
    public required SolidColorBrush BadgeText { get; init; }
    public required SolidColorBrush Success { get; init; }
    public required SolidColorBrush SuccessFill { get; init; }
    public required SolidColorBrush SuccessLine { get; init; }
    public required SolidColorBrush Warn { get; init; }
    public required SolidColorBrush Stop { get; init; }

    public static Palette Current
    {
        get
        {
            var palette = Settings.TaskbarUsesLightTheme ? Light : Dark;
            var accent = Settings.AccentColor;
            if (accent is not { } color) return palette;
            return palette.WithBadge(Theme.Solid(color.R, color.G, color.B, 0x26), Theme.Solid(color.R, color.G, color.B));
        }
    }

    private Palette WithBadge(SolidColorBrush badge, SolidColorBrush badgeText) => new()
    {
        Surface = Surface,
        Card = Card,
        Text = Text,
        TextSecondary = TextSecondary,
        Line = Line,
        Track = Track,
        Accent = Accent,
        OnAccent = OnAccent,
        Badge = badge,
        BadgeText = badgeText,
        Success = Success,
        SuccessFill = SuccessFill,
        SuccessLine = SuccessLine,
        Warn = Warn,
        Stop = Stop
    };

    public static readonly Palette Light = new()
    {
        Surface = Theme.Solid(0xF3, 0xF3, 0xF3),
        Card = Theme.Solid(0xFB, 0xFB, 0xFB),
        Text = Theme.Solid(0x1A, 0x1A, 0x1A),
        TextSecondary = Theme.Solid(0x5C, 0x5C, 0x5C),
        Line = Theme.Solid(0x00, 0x00, 0x00, 0x14),
        Track = Theme.Solid(0x00, 0x00, 0x00, 0x17),
        Accent = Theme.Solid(0x00, 0x5F, 0xB8),
        OnAccent = Theme.Solid(0xFF, 0xFF, 0xFF),
        Badge = Theme.Solid(0x00, 0x5F, 0xB8, 0x26),
        BadgeText = Theme.Solid(0x00, 0x5F, 0xB8),
        Success = Theme.Solid(0x0F, 0x7B, 0x0F),
        SuccessFill = Theme.Solid(0x0F, 0x7B, 0x0F, 0x1F),
        SuccessLine = Theme.Solid(0x0F, 0x7B, 0x0F, 0x4D),
        Warn = Theme.Solid(0x9D, 0x5D, 0x00),
        Stop = Theme.Solid(0xC4, 0x2B, 0x1C)
    };

    public static readonly Palette Dark = new()
    {
        Surface = Theme.Solid(0x20, 0x20, 0x20),
        Card = Theme.Solid(0x2B, 0x2B, 0x2B),
        Text = Theme.Solid(0xFF, 0xFF, 0xFF),
        TextSecondary = Theme.Solid(0xC5, 0xC5, 0xC5),
        Line = Theme.Solid(0xFF, 0xFF, 0xFF, 0x14),
        Track = Theme.Solid(0xFF, 0xFF, 0xFF, 0x1F),
        Accent = Theme.Solid(0x4C, 0xC2, 0xFF),
        OnAccent = Theme.Solid(0x00, 0x00, 0x00),
        Badge = Theme.Solid(0x4C, 0xC2, 0xFF, 0x26),
        BadgeText = Theme.Solid(0x4C, 0xC2, 0xFF),
        Success = Theme.Solid(0x6C, 0xCB, 0x5F),
        SuccessFill = Theme.Solid(0x6C, 0xCB, 0x5F, 0x1F),
        SuccessLine = Theme.Solid(0x6C, 0xCB, 0x5F, 0x4D),
        Warn = Theme.Solid(0xFF, 0xB3, 0x40),
        Stop = Theme.Solid(0xFF, 0x6B, 0x5E)
    };

    public SolidColorBrush For(UsageLevel level) => level switch
    {
        UsageLevel.Critical => Stop,
        UsageLevel.High => Warn,
        _ => Accent
    };
}

static class Theme
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static readonly ControlTemplate ButtonTemplate = (ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
        "<Border x:Name='Chrome' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
        "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='4' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>" +
        "<ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>" +
        "</Border>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Chrome' Property='Opacity' Value='0.9'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='Chrome' Property='Opacity' Value='0.75'/></Trigger>" +
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Chrome' Property='BorderThickness' Value='2'/></Trigger>" +
        "</ControlTemplate.Triggers>" +
        "</ControlTemplate>");

    public static SolidColorBrush Solid(byte r, byte g, byte b, byte a = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
