using PicoLink.Core;
using Windows.Storage.Pickers;

namespace PicoLink;

public sealed class WindowsDialogs : IUserInterface
{
    private static Window Window => Application.Current!.Windows[0];

    public Task<bool> ConfirmFlash(string path) => Window.Page!.DisplayAlertAsync(
        "Overwrite Pico firmware?",
        $"Only connect the intended Pico. Check that this UF2 matches your board.\n\n{path}\n\nExisting firmware will be replaced. Do not disconnect during writing.",
        "Reflash Pico", "Cancel");

    public async Task Report(string title, string details)
    {
        var close = new Button { Text = "Close", BackgroundColor = Color.FromArgb("#096CB4"), TextColor = Colors.White };
        var body = new Grid { Padding = 28, RowSpacing = 18, RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        body.Add(new Label { Text = title, FontSize = 22, TextColor = Colors.White });
        body.Add(new Editor { Text = details, IsReadOnly = true, FontFamily = "Consolas", FontSize = 15,
            TextColor = Color.FromArgb("#D6E8F7"), BackgroundColor = Color.FromArgb("#16191D") }, 0, 1);
        body.Add(close, 0, 2);
        var page = new ContentPage { BackgroundColor = Color.FromArgb("#202327"), Content = body };
        close.Clicked += async (_, _) => await page.Navigation.PopModalAsync();
        await Window.Page!.Navigation.PushModalAsync(page);
    }

    public async Task<string?> Pick(string key)
    {
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(Window.Handler!.PlatformView);
        if (key is nameof(Settings.Tool) or nameof(Settings.Firmware))
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, handle);
            picker.FileTypeFilter.Add(key == nameof(Settings.Tool) ? ".exe" : ".uf2");
            return (await picker.PickSingleFileAsync())?.Path;
        }
        var folder = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(folder, handle);
        folder.FileTypeFilter.Add("*");
        return (await folder.PickSingleFolderAsync())?.Path;
    }
}
