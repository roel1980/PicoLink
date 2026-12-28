using PicoLink.Core;
using static PicoLink.Views.Theme;

namespace PicoLink.Views;

public sealed partial class Workspace : ContentPage
{
    internal MainViewModel Model { get; }
    private readonly IDispatcherTimer timer;
    private readonly Grid main;
    private readonly View settings;
    private readonly Grid drawer;
    private readonly Label title = Text("Terminal", 14, Muted);
    private int ticks;

    public Workspace(MainViewModel model)
    {
        Model = model;
        BindingContext = model;
        BackgroundColor = Canvas;
        main = Row("288,*", Sidebar(), Terminal());
        main.ColumnSpacing = 16;
        main.Margin = new Thickness(16, 16);
        settings = SettingsPage();
        settings.IsVisible = false;
        var body = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        body.Add(Header());
        body.Add(main, 0, 1);
        body.Add(settings, 0, 1);
        body.Add(Footer(), 0, 2);
        drawer = Drawer();
        Content = new Grid { Children = { body, drawer } };
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(80);
        timer.Tick += async (_, _) =>
        {
            await Model.Tick();
            if (++ticks % 20 == 0) await Model.ScanPorts();
        };
        Loaded += async (_, _) =>
        {
            if (timer.IsRunning) return;
            timer.Start();
            await Model.ScanPorts();
        };
    }

    internal async Task StopAsync()
    {
        timer.Stop();
        try { await Model.Shutdown(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private Grid Header()
    {
        var menu = ActionButton("\uE700", null, Panel);
        menu.FontFamily = "Segoe MDL2 Assets";
        menu.FontSize = 17;
        SemanticProperties.SetDescription(menu, "Open menu");
        menu.Clicked += (_, _) => drawer.IsVisible = true;
        var icon = new Image { Source = ImageSource.FromStream(() =>
            File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Resources", "picolink.png"))), WidthRequest = 40, HeightRequest = 40 };
        var connection = Text("", 14, Muted, true).Bound(Label.TextProperty, nameof(Model.Connection));
        var dot = Text("●", 15, Muted);
        Model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Model.Connected))
                dot.TextColor = connection.TextColor = Model.Connected ? Green : Muted;
        };
        var header = Row("a,a,a,a,*,a,a", menu, icon, Text("PicoLink", 21, Ink, true), Text(" / ", 18, Muted), title, dot, connection);
        header.BackgroundColor = Panel;
        header.Padding = new Thickness(12, 8, 24, 8);
        return header;
    }

    private Grid Drawer()
    {
        var shade = new Grid { BackgroundColor = Color.FromArgb("#88000000") };
        var dismiss = new TapGestureRecognizer();
        dismiss.Tapped += (_, _) => drawer.IsVisible = false;
        shade.GestureRecognizers.Add(dismiss);
        var terminal = ActionButton("Terminal");
        var paths = ActionButton("Settings");
        var close = ActionButton("✕", null, Panel);
        SemanticProperties.SetDescription(close, "Close menu");
        close.Clicked += (_, _) => drawer.IsVisible = false;
        terminal.Clicked += (_, _) => Navigate(false);
        paths.Clicked += (_, _) => Navigate(true);
        var nav = new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Start, WidthRequest = 250, BackgroundColor = Panel, Padding = 18, Spacing = 12,
            Children = { Row("*,a", Text("PicoLink", 20, Ink, true), close), Line(), terminal, paths }
        };
        return new Grid { IsVisible = false, Children = { shade, nav } };
    }

    private void Navigate(bool showSettings)
    {
        drawer.IsVisible = false;
        main.IsVisible = !showSettings;
        settings.IsVisible = showSettings;
        title.Text = showSettings ? "Settings" : "Terminal";
    }

    private Grid Footer()
    {
        var message = Text("", 13).Bound(Label.TextProperty, nameof(Model.Status));
        message.LineBreakMode = LineBreakMode.MiddleTruncation;
        var warning = Text("", 13, Amber, true).Bound(Label.TextProperty, nameof(Model.Warning));
        warning.LineBreakMode = LineBreakMode.WordWrap;
        var activity = new ActivityIndicator { Color = Blue, WidthRequest = 18, HeightRequest = 18 }
            .Bound(ActivityIndicator.IsRunningProperty, nameof(Model.Busy));
        var bar = Row("a,*,a", activity, message, Text("UTF-8    8N1", 12, Muted));
        var area = new Grid { BackgroundColor = Panel, Padding = new Thickness(16, 8), Children = { bar, warning } };
        void Update()
        {
            warning.IsVisible = Model.Warning.Length > 0;
            bar.IsVisible = !warning.IsVisible;
        }
        Model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Model.Warning)) Update(); };
        Update();
        return area;
    }

    private View Sidebar()
    {
        var ports = new Picker { Title = "COM port", BackgroundColor = Canvas, TextColor = Ink, TitleColor = Muted, FontSize = 14 }
            .Bound(Picker.ItemsSourceProperty, nameof(Model.Ports))
            .Bound(Picker.SelectedItemProperty, nameof(Model.Port), BindingMode.TwoWay);
        var baud = Field(nameof(Model.BaudText), "115000");
        SemanticProperties.SetDescription(baud, "Baud rate");
        var rates = ActionButton("Rates ▾");
        rates.Clicked += async (_, _) =>
        {
            string? result = await DisplayActionSheetAsync("Baud rate", "Cancel", null, Model.BaudOptions);
            if (result != null && Model.BaudOptions.Contains(result)) Model.BaudText = result;
        };
        var fields = new VerticalStackLayout
        {
            Spacing = 7, Children =
            {
                Heading("COM PORT"), Row("*,82", ports, ActionButton("Scan", Model.ScanCommand)),
                Heading("BAUD RATE"), Row("*,82", baud, rates)
            }
        }.Bound(IsEnabledProperty, nameof(Model.CanConfigure));
        var connect = ActionButton("Connect", Model.ConnectCommand, Primary).Bound(Button.TextProperty, nameof(Model.ConnectLabel));
        Button Device(string label, Operation operation, Color? color = null) =>
            ActionButton(label, Model.DeviceCommand, Raised, color, operation);
        var stack = new VerticalStackLayout
        {
            Spacing = 9,
            Children =
            {
                fields, connect, Toggle("Auto-connect", "Config.AutoConnect"), Line(),
                Heading("PICO ACTIONS"),
                Row("*,*", Device("Pico Info", Operation.Info), Device("Backup Pico", Operation.Backup)),
                Device("Normal reboot", Operation.Reboot),
                Row("*,*", Device("Enter BOOTSEL", Operation.Enter), Device("Leave BOOTSEL", Operation.Leave)),
                Toggle("Enter BOOTSEL via picotool", "Config.UseTool"),
                Line(), Device("Reflash Pico…", Operation.Reflash, Amber),
                Text("For picotool actions, connect only the target board.", 13, Muted)
            }
        }.Bound(IsEnabledProperty, nameof(Model.Idle));
        return Surface(new ScrollView { Content = stack }, Panel, 14);
    }

    private View Terminal()
    {
        var play = ActionButton("Start", Model.PlayCommand, Raised, Blue)
            .Bound(Button.TextProperty, nameof(Model.PlayLabel)).Bound(IsEnabledProperty, nameof(Model.CanSend));
        var toolbar = Row("*,a,a,a", Heading("PICO OUTPUT"), play, ActionButton("Export…", Model.ExportCommand), ActionButton("Clear", Model.ClearCommand));
        var terminal = new Editor
        {
            IsReadOnly = true, FontFamily = "Consolas", FontSize = 15, TextColor = Color.FromArgb("#CDF2DF"),
            BackgroundColor = Color.FromArgb("#121419"), PlaceholderColor = Muted,
            Placeholder = "Select a COM port and connect to see output here.", AutoSize = EditorAutoSizeOption.Disabled
        }.Bound(Editor.TextProperty, nameof(Model.Output));
        terminal.HandlerChanged += (_, _) =>
        {
            if (terminal.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.TextBox box) return;
            box.MaxLength = 0;
            box.TextChanged += (_, _) =>
            {
                if (box.SelectionLength == 0) box.Select(box.Text.Length, 0);
            };
        };
        var limit = Field(nameof(Model.LimitText), "2000");
        limit.ReturnCommand = Model.SetLimitCommand;
        var options = Row("*,a,82,a", Text("", 13, Muted).Bound(Label.TextProperty, nameof(Model.Count)),
            Text("Max. output lines", 13, Muted), limit, ActionButton("Set", Model.SetLimitCommand));
        var flags = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            Children = { Toggle("Auto-start", "Config.AutoStart"), Toggle("Clear on connect", "Config.ClearOnConnect"), Toggle("Log output to file", nameof(Model.Logging)) } };
        foreach (View item in flags.Children) item.Margin = new Thickness(0, 0, 16, 0);
        var command = Field(nameof(Model.Input), "Type a command and press Enter");
        command.ReturnCommand = Model.SendCommand;
        var send = Row("a,*,90", Text("❯", 18, Blue), command, ActionButton("Send", Model.SendCommand, Primary))
            .Bound(IsEnabledProperty, nameof(Model.CanSend));
        var bottom = new VerticalStackLayout { Spacing = 8, Children =
        {
            options, flags, Line(), send, Toggle(@"Send raw command (without '\n')", "Config.Raw")
        }};
        var pane = new Grid { RowSpacing = 12, RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        pane.Add(toolbar);
        pane.Add(terminal, 0, 1);
        pane.Add(bottom, 0, 2);
        return Surface(pane, Panel, 16);
    }
}
