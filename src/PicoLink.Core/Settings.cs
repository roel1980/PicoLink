using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace PicoLink.Core;

public sealed partial class Settings : ObservableObject
{
    public const int DefaultBaud = 115000;
    [ObservableProperty] private string tool = "";
    [ObservableProperty] private string firmware = "";
    [ObservableProperty] private string logFolder = "";
    [ObservableProperty] private string backupFolder = "";
    [ObservableProperty] private bool autoConnect;
    [ObservableProperty] private bool autoStart = true;
    [ObservableProperty] private bool clearOnConnect;
    [ObservableProperty] private bool useTool = true;
    [ObservableProperty] private bool raw;
    [ObservableProperty] private int baud = DefaultBaud;
    [ObservableProperty] private int maxLines = 2000;

    public string ResolveTool(string appFolder)
    {
        if (File.Exists(Tool)) return Tool;
        return Path.Combine(appFolder, "Dependencies", "picotool.exe");
    }

    public string OutputPath(string prefix, string extension, bool backup = false)
    {
        var folder = backup ? BackupFolder : LogFolder;
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"Choose an existing {(backup ? "UF2 backup" : "log output")} folder in Settings.");
        return Path.Combine(folder, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fffffff}_{Guid.NewGuid().ToString("N")[..6]}.{extension}");
    }

    public static Settings Load(string file)
    {
        if (!File.Exists(file)) return new();
        var config = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file)) ?? new();
        if (config.MaxLines <= 0) config.MaxLines = 2000;
        if (config.Baud <= 0) config.Baud = DefaultBaud;
        return config;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this));
        File.Move(file + ".tmp", file, true);
    }
}
