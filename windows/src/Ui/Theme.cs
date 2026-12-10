using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace LimitTesting;

enum ThemeChoice
{
    Light,
    Auto,
    Dark
}

sealed record Palette(
    SolidColorBrush Background,
    SolidColorBrush Edge,
    SolidColorBrush Tile,
    SolidColorBrush TileRaised,
    SolidColorBrush Ink,
    SolidColorBrush InkSoft,
    SolidColorBrush Dim,
    SolidColorBrush Faint,
    SolidColorBrush Go,
    SolidColorBrush Warn,
    SolidColorBrush Stop);

static class Theme
{
    private static readonly Palette DarkPalette = new(
        Solid(0x0A0A0B), Solid(0x2A2A2D), Solid(0x1C1C1E), Solid(0x262628),
        Solid(0xF5F5F7), Solid(0xD6D6DA), Solid(0x9A9AA0), Solid(0x6C6C72),
        Solid(0x30D158), Solid(0xFFB340), Solid(0xFF453A));

    private static readonly Palette LightPalette = new(
        Solid(0xF2F2F7), Solid(0xD1D1D6), Solid(0xFFFFFF), Solid(0xE5E5EA),
        Solid(0x1C1C1E), Solid(0x3A3A3C), Solid(0x6E6E73), Solid(0x8A8A8E),
        Solid(0x1A7F37), Solid(0xB25000), Solid(0xC9252D));

    public static Palette Current { get; private set; } = DarkPalette;

    public static void Apply(ThemeChoice choice) => Current = choice switch
    {
        ThemeChoice.Light => LightPalette,
        ThemeChoice.Dark => DarkPalette,
        _ => Settings.AppsUseLightTheme ? LightPalette : DarkPalette
    };

    public static SolidColorBrush Background => Current.Background;
    public static SolidColorBrush Edge => Current.Edge;
    public static SolidColorBrush Tile => Current.Tile;
    public static SolidColorBrush TileRaised => Current.TileRaised;
    public static SolidColorBrush Ink => Current.Ink;
    public static SolidColorBrush InkSoft => Current.InkSoft;
    public static SolidColorBrush Dim => Current.Dim;
    public static SolidColorBrush Faint => Current.Faint;
    public static SolidColorBrush Go => Current.Go;
    public static SolidColorBrush Warn => Current.Warn;
    public static SolidColorBrush Stop => Current.Stop;

    public static readonly FontFamily Display = new(new Uri("pack://application:,,,/"), "./Fonts/#Space Mono, Consolas");
    public static readonly FontFamily Label = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public const double RemainderOpacity = 0.32;

    public static readonly ControlTemplate ButtonTemplate = (ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
        "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
        "<Border x:Name='Chrome' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
        "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'>" +
        "<ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>" +
        "</Border>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Chrome' Property='Opacity' Value='0.88'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='Chrome' Property='Opacity' Value='0.72'/></Trigger>" +
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Chrome' Property='BorderBrush' Value='#30D158'/></Trigger>" +
        "</ControlTemplate.Triggers>" +
        "</ControlTemplate>");

    public static SolidColorBrush For(UsageLevel level) => level switch
    {
        UsageLevel.Critical => Stop,
        UsageLevel.High => Warn,
        _ => Go
    };

    public static Thickness DisplayTrim(double size)
    {
        const double keep = 3;
        var typeface = new Typeface(Display, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var top = Math.Clamp((Display.Baseline - typeface.CapsHeight) * size - keep, 0, size * 0.45);
        var bottom = Math.Clamp((Display.LineSpacing - Display.Baseline) * size - keep, 0, size * 0.45);
        return new Thickness(0, -top, 0, -bottom);
    }

    private static SolidColorBrush Solid(uint hex)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex));
        brush.Freeze();
        return brush;
    }
}

static class Kit
{
    public static Border Tile(UIElement child, Brush? background = null) => new()
    {
        Background = background ?? Theme.Tile,
        CornerRadius = new CornerRadius(16),
        Padding = new Thickness(14, 11, 14, 11),
        Child = child
    };

    public static TextBlock Caps(string text, Brush? color = null, double size = 11.5) => new()
    {
        Text = text.ToUpperInvariant(),
        FontFamily = Theme.Label,
        FontSize = size,
        FontWeight = FontWeights.Medium,
        Foreground = color ?? Theme.Dim,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static FrameworkElement Display(string text, double size, Brush? color = null) => new Border
    {
        Child = new TextBlock
        {
            Text = text,
            FontFamily = Theme.Display,
            FontWeight = FontWeights.Bold,
            FontSize = size,
            Foreground = color ?? Theme.Ink,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = Theme.DisplayTrim(size)
        }
    };

    public static TextBlock Body(string text, double size = 12.5, Brush? color = null) => new()
    {
        Text = text,
        FontFamily = Theme.Label,
        FontSize = size,
        Foreground = color ?? Theme.InkSoft,
        TextWrapping = TextWrapping.Wrap
    };

    public static Button Pill(string text, bool primary, Action onClick)
    {
        var button = new Button
        {
            Template = Theme.ButtonTemplate,
            Content = new TextBlock
            {
                Text = text.ToUpperInvariant(),
                FontFamily = Theme.Label,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            },
            Background = primary ? Theme.Ink : Theme.Tile,
            Foreground = primary ? Theme.Background : Theme.Ink,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(18, 0, 18, 0),
            Height = 40,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Grid Columns(params GridLength[] widths)
    {
        var grid = new Grid();
        foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        return grid;
    }

    public static T Place<T>(T element, int column, int columnSpan = 1, int row = 0) where T : UIElement
    {
        Grid.SetColumn(element, column);
        Grid.SetColumnSpan(element, columnSpan);
        Grid.SetRow(element, row);
        return element;
    }
}

sealed class DottedBar : FrameworkElement
{
    private const double Spacing = 5;
    private const double Radius = 1.05;
    private static readonly Dictionary<Color, Brush> DotBrushes = new();

    private readonly double fraction;
    private readonly SolidColorBrush fill;
    private readonly Brush dots;

    public DottedBar(double fraction, SolidColorBrush tint, double height)
    {
        this.fraction = Math.Clamp(fraction, 0, 1);
        fill = tint;
        dots = DotBrush(tint.Color);
        Height = height;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext context)
    {
        var width = ActualWidth;
        var filled = width * fraction;
        if (width - filled > 0) context.DrawRectangle(dots, null, new Rect(filled, 0, width - filled, ActualHeight));
        if (filled > 0) context.DrawRectangle(fill, null, new Rect(0, 0, filled, ActualHeight));
    }

    private static Brush DotBrush(Color color)
    {
        if (DotBrushes.TryGetValue(color, out var cached)) return cached;
        var faded = new SolidColorBrush(Color.FromArgb((byte)Math.Round(Theme.RemainderOpacity * 255), color.R, color.G, color.B));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, Spacing, Spacing))));
        drawing.Children.Add(new GeometryDrawing(faded, null, new EllipseGeometry(new Point(Spacing / 2, Spacing / 2), Radius, Radius)));
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, Spacing, Spacing),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, Spacing, Spacing),
            ViewboxUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        DotBrushes[color] = brush;
        return brush;
    }
}
