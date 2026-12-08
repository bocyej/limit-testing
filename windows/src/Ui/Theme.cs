using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LimitTesting;

static class Theme
{
    public static readonly SolidColorBrush Background = Solid(0x0A, 0x0A, 0x0B);
    public static readonly SolidColorBrush Edge = Solid(0x2A, 0x2A, 0x2D);
    public static readonly SolidColorBrush Tile = Solid(0x1C, 0x1C, 0x1E);
    public static readonly SolidColorBrush TileRaised = Solid(0x26, 0x26, 0x28);
    public static readonly SolidColorBrush Ink = Solid(0xF5, 0xF5, 0xF7);
    public static readonly SolidColorBrush InkSoft = Solid(0xD6, 0xD6, 0xDA);
    public static readonly SolidColorBrush Dim = Solid(0x9A, 0x9A, 0xA0);
    public static readonly SolidColorBrush Faint = Solid(0x6C, 0x6C, 0x72);
    public static readonly SolidColorBrush Go = Solid(0x30, 0xD1, 0x58);
    public static readonly SolidColorBrush Warn = Solid(0xFF, 0xB3, 0x40);
    public static readonly SolidColorBrush Stop = Solid(0xFF, 0x45, 0x3A);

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

    public static SolidColorBrush WithOpacity(SolidColorBrush brush, double opacity)
    {
        var color = brush.Color;
        var result = new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity * 255), color.R, color.G, color.B));
        result.Freeze();
        return result;
    }

    private static SolidColorBrush Solid(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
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

    public static TextBlock Display(string text, double size, Brush? color = null) => new()
    {
        Text = text,
        FontFamily = Theme.Display,
        FontWeight = FontWeights.Bold,
        FontSize = size,
        Foreground = color ?? Theme.Ink,
        TextTrimming = TextTrimming.CharacterEllipsis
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

    public static UIElement DashedTile(UIElement child, SolidColorBrush tint) => new Grid
    {
        Children =
        {
            new Rectangle
            {
                RadiusX = 16,
                RadiusY = 16,
                Fill = Theme.WithOpacity(tint, 0.08),
                Stroke = Theme.WithOpacity(tint, 0.55),
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 3, 2.5 }
            },
            new Border { Padding = new Thickness(14, 11, 14, 11), Child = child }
        }
    };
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
