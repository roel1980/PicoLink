using PicoLink.Core;
using static PicoLink.Views.Theme;

namespace PicoLink.Views;

public sealed partial class Workspace
{
    private View SettingsPage()
    {
        var back = ActionButton("Back to terminal", null, Primary);
        back.Clicked += (_, _) => Navigate(false);
        var stack = new VerticalStackLayout
        {
            Spacing = 14, MaximumWidthRequest = 880, Padding = new Thickness(28, 22),
            Children =
            {
                Row("*,a", Text("Settings", 26, Ink, true), back),
                Text("Changes are saved automatically on this computer.", 14, Muted),
                PathCard("picotool.exe", "Used for board information, backups, firmware and boot modes.", nameof(Settings.Tool), () => Model.Config.Tool),
                PathCard("UF2 firmware", "Firmware to write when you choose Reflash Pico.", nameof(Settings.Firmware), () => Model.Config.Firmware),
                PathCard("Log output folder", "Destination for continuous logs and terminal exports.", nameof(Settings.LogFolder), () => Model.Config.LogFolder),
                PathCard("UF2 backup folder", "Destination for a full flash backup.", nameof(Settings.BackupFolder), () => Model.Config.BackupFolder)
            }
        };
        return new ScrollView { Content = stack };
    }

    private View PathCard(string name, string explanation, string key, Func<string> value)
    {
        var path = Text("", 14);
        path.LineBreakMode = LineBreakMode.MiddleTruncation;
        var state = Text("", 13);
        var buttons = Row("*,a,a", Text(name, 16, Ink, true), ActionButton("Browse…", Model.BrowseCommand, Raised, Blue, key),
            ActionButton("Clear", Model.ClearPathCommand, Raised, Ink, key));
        buttons.SetBinding(IsEnabledProperty, nameof(Model.Idle));
        void Refresh()
        {
            var location = value();
            var fallback = key == nameof(Settings.Tool) ? Model.Config.ResolveTool(AppContext.BaseDirectory) : "";
            var valid = key is nameof(Settings.Tool) or nameof(Settings.Firmware) ? File.Exists(location) : Directory.Exists(location);
            var bundled = !valid && File.Exists(fallback);
            state.Text = valid ? "Configured" : bundled ? "Using Dependencies\\picotool.exe" : string.IsNullOrEmpty(location) ? "Not configured" : "Path unavailable";
            state.TextColor = valid || bundled ? Green : Amber;
            path.Text = location.Length == 0 ? (bundled ? fallback : "—") : location;
            ToolTipProperties.SetText(path, path.Text);
        }
        Model.Config.PropertyChanged += (_, e) => { if (e.PropertyName == key) Refresh(); };
        Refresh();
        return Surface(new VerticalStackLayout { Spacing = 6, Children =
        {
            buttons, Text(explanation, 13, Muted), Row("*,a", path, state)
        }}, Panel, 16);
    }
}
