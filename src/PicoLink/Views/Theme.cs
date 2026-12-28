using Microsoft.Maui.Controls.Shapes;
using System.Windows.Input;

namespace PicoLink.Views;

internal static class Theme
{
    internal static readonly Color Canvas = Color.FromArgb("#181A1F"), Panel = Color.FromArgb("#21242A"),
        Raised = Color.FromArgb("#30343C"), Divider = Color.FromArgb("#363A42"), Ink = Color.FromArgb("#E9EDF3"),
        Muted = Color.FromArgb("#B3BDCB"), Primary = Color.FromArgb("#096AB3"), Blue = Color.FromArgb("#61C9FF"),
        Amber = Color.FromArgb("#FFBC4B"), Green = Color.FromArgb("#57D3AE");

    public static T Bound<T>(this T view, BindableProperty property, string path, BindingMode mode = BindingMode.OneWay) where T : BindableObject
    {
        view.SetBinding(property, new Binding(path, mode));
        return view;
    }

    public static Label Text(string text, double size = 14, Color? color = null, bool bold = false) => new()
    {
        Text = text, FontSize = size, TextColor = color ?? Ink,
        FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, VerticalOptions = LayoutOptions.Center
    };

    public static Label Heading(string text) => new()
    {
        Text = text, FontSize = 12, CharacterSpacing = 1.4, TextColor = Muted, FontAttributes = FontAttributes.Bold,
        VerticalOptions = LayoutOptions.Center
    };

    public static Button ActionButton(string caption, ICommand? command = null, Color? background = null, Color? color = null, object? argument = null)
    {
        var button = new Button
        {
            Text = caption, BackgroundColor = background ?? Raised, TextColor = color ?? Ink,
            FontSize = 14, CornerRadius = 5, MinimumHeightRequest = 34, Padding = new Thickness(12, 6),
            CommandParameter = argument, Command = command
        };
        button.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Button.IsEnabled)) button.Opacity = button.IsEnabled ? 1 : .48;
        };
        return button;
    }

    public static Entry Field(string path, string hint) => new Entry
    {
        BackgroundColor = Canvas, TextColor = Ink, FontFamily = "Consolas", FontSize = 15,
        Placeholder = hint, PlaceholderColor = Muted, MinimumHeightRequest = 36,
        IsSpellCheckEnabled = false, IsTextPredictionEnabled = false
    }.Bound(Entry.TextProperty, path, BindingMode.TwoWay);

    public static Grid Row(string widths, params View[] items)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var width in widths.Split(','))
            grid.ColumnDefinitions.Add(new(width switch { "*" => GridLength.Star, "a" => GridLength.Auto, _ => new GridLength(int.Parse(width)) }));
        for (int i = 0; i < items.Length; i++) grid.Add(items[i], i, 0);
        return grid;
    }

    public static View Toggle(string title, string path)
    {
        var check = new CheckBox { Color = Blue, WidthRequest = 26, HeightRequest = 28, VerticalOptions = LayoutOptions.Center }
            .Bound(CheckBox.IsCheckedProperty, path, BindingMode.TwoWay);
        SemanticProperties.SetDescription(check, title);
        var label = Text(title, 13);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => check.IsChecked = !check.IsChecked;
        label.GestureRecognizers.Add(tap);
        return Row("a,a", check, label);
    }

    public static Border Surface(View content, Color color, Thickness padding) => new()
    {
        BackgroundColor = color, Stroke = Divider, StrokeThickness = 1,
        StrokeShape = new RoundRectangle { CornerRadius = 7 }, Content = content, Padding = padding
    };

    public static BoxView Line() => new() { Color = Divider, HeightRequest = 1, Margin = new Thickness(0, 6) };
}
