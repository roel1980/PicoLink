using PicoLink.Core;
using PicoLink.Views;

namespace PicoLink;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>();
        builder.Services.AddSingleton<ISerial, SerialConnection>();
        builder.Services.AddSingleton<IToolRunner, ToolRunner>();
        builder.Services.AddSingleton(s => new PicoTool(s.GetRequiredService<IToolRunner>(), AppContext.BaseDirectory));
        builder.Services.AddSingleton<IUserInterface, WindowsDialogs>();
        builder.Services.AddSingleton(s => new MainViewModel(s.GetRequiredService<ISerial>(),
            s.GetRequiredService<PicoTool>(), s.GetRequiredService<IUserInterface>(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PicoLink", "settings.json")));
        builder.Services.AddSingleton<Workspace>();
        return builder.Build();
    }
}

public sealed class App : Application
{
    private readonly Workspace page;
    public App(Workspace page)
    {
        UserAppTheme = AppTheme.Dark;
        this.page = page;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(page)
        {
            Title = "PicoLink", Width = 1160, Height = 790, MinimumWidth = 940, MinimumHeight = 620
        };
        window.Created += (_, _) =>
        {
            if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
            native.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Resources", "picolink.ico"));
            var allowClose = false;
            var shuttingDown = false;
            native.AppWindow.Closing += async (_, e) =>
            {
                if (allowClose) return;
                e.Cancel = true;
                if (shuttingDown || page.Model.Busy || page.Model.Sending) return;
                shuttingDown = true;
                await page.StopAsync();
                allowClose = true;
                native.DispatcherQueue.TryEnqueue(() => native.Close());
            };
        };
        return window;
    }
}
