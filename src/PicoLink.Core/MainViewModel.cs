using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PicoLink.Core;

public interface IUserInterface
{
    Task<bool> ConfirmFlash(string path);
    Task Report(string title, string details);
    Task<string?> Pick(string key);
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ISerial serial;
    private readonly PicoTool tool;
    private readonly IUserInterface ui;
    private readonly TerminalBuffer buffer = new();
    private readonly string settingsFile;
    private StreamWriter? log;
    private DateTime clearWarning;
    private bool scanning, closing;
    private string? pendingError;
    public Settings Config { get; }
    public string[] BaudOptions { get; } = ["1200","2400","4800","9600","19200","38400","57600","115000","115200","230400","460800","921600","1000000","2000000"];

    [ObservableProperty] private string[] ports = [];
    [ObservableProperty] private string? port;
    [ObservableProperty] private string baudText;
    [ObservableProperty] private string limitText;
    [ObservableProperty] private string input = "";
    [ObservableProperty] private string output = "";
    [ObservableProperty] private string status = "Ready";
    [ObservableProperty] private string warning = "";
    [ObservableProperty] private bool logging;
    [ObservableProperty] private bool sending;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PlayLabel))]
    private bool playing;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanConfigure), nameof(CanSend), nameof(Connection), nameof(ConnectLabel))]
    private bool connected;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanConfigure), nameof(CanSend), nameof(Idle))]
    private bool busy;
    public bool CanConfigure => !Connected && !Busy;
    public bool CanSend => Connected && !Busy;
    public bool Idle => !Busy;
    public string ConnectLabel => Connected ? "Disconnect" : "Connect";
    public string PlayLabel => Playing ? "Pause" : "Start";
    public string Connection => Connected ? $"{Port}  ·  {Config.Baud} baud" : "Disconnected";
    public string Count => $"{buffer.Count:N0} / {buffer.Limit:N0} lines";

    public MainViewModel(ISerial serial, PicoTool tool, IUserInterface ui, string settingsFile)
    {
        this.serial = serial;
        this.tool = tool;
        this.ui = ui;
        this.settingsFile = settingsFile;
        try { Config = Settings.Load(settingsFile); }
        catch (Exception ex) { Config = new(); Warn("Settings could not be loaded. " + ex.Message); }
        BaudText = Config.Baud.ToString();
        LimitText = Config.MaxLines.ToString();
        buffer.SetLimit(Config.MaxLines);
        Config.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings.LogFolder)) Logging = false;
            try { Config.Save(settingsFile); }
            catch (Exception ex) { Warn("Could not save settings. " + ex.Message); }
        };
    }

    private void Warn(string message)
    {
        Warning = message;
        clearWarning = DateTime.UtcNow.AddSeconds(6);
    }

    public async Task Tick()
    {
        if (closing) return;
        if (Warning.Length > 0 && DateTime.UtcNow >= clearWarning) Warning = "";
        if (!Connected) return;
        Drain();
        if (pendingError != null && !Busy && !Sending)
        {
            Busy = true;
            try { await Disconnect(); }
            catch (Exception ex) { Warn(ex.Message); }
            finally { Busy = false; }
        }
    }

    private void Drain()
    {
        var (text, error) = serial.Input.Drain();
        pendingError ??= error;
        if (text.Length == 0) return;
        buffer.Append(text);
        Refresh();
        try { log?.Write(text); }
        catch (Exception ex) { Logging = false; Warn("Logging stopped. " + ex.Message); }
    }

    private void Refresh()
    {
        Output = buffer.ToString();
        OnPropertyChanged(nameof(Count));
    }

    [RelayCommand]
    private void Clear()
    {
        Drain();
        buffer.Clear();
        Refresh();
    }

    [RelayCommand]
    private void SetLimit()
    {
        if (!int.TryParse(LimitText, out int limit) || limit < 1)
        {
            Warn("Enter a positive line limit.");
            return;
        }
        buffer.SetLimit(limit);
        Config.MaxLines = limit;
        Refresh();
    }

    [RelayCommand]
    private void Play()
    {
        if (!CanSend) return;
        Playing = !Playing;
        serial.Input.Display(Playing);
        Status = Playing ? "Receiving" : "Paused · incoming data is discarded";
    }

    partial void OnLoggingChanged(bool value)
    {
        var previous = log;
        log = null;
        try
        {
            previous?.Dispose();
            if (!value) { Status = "Logging off"; return; }
            var path = Config.OutputPath("Picolink_log", "txt");
            log = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
            Status = "Logging to " + path;
        }
        catch (Exception ex) { Logging = false; Warn(ex.Message); }
    }

    [RelayCommand]
    private async Task Export()
    {
        try
        {
            Drain();
            var path = Config.OutputPath("Picolink_export", "txt");
            await File.WriteAllTextAsync(path, Output);
            Status = "Saved " + path;
        }
        catch (Exception ex) { Warn(ex.Message); }
    }

    [RelayCommand]
    private async Task Scan() => await ScanPorts(true);

    public async Task ScanPorts(bool manual = false)
    {
        if (scanning || Busy || closing) return;
        scanning = true;
        try
        {
            var found = await Task.Run(serial.Ports);
            if (Busy || closing) return;
            if (manual) Status = found.Length == 0 ? "No COM ports found" : $"Found {found.Length} port(s)";
            if (Ports.SequenceEqual(found)) return;
            string? old = Port;
            Ports = found;
            Port = found.Contains(old) ? old : found.FirstOrDefault();
            OnPropertyChanged(nameof(Port));
            if (Connected && !found.Contains(old))
            {
                pendingError = "Serial device removed.";
                await Tick();
                return;
            }
            if (Config.AutoConnect && found.Length == 1 && !Connected) await Connect();
        }
        catch (Exception ex) { Warn(ex.Message); }
        finally { scanning = false; }
    }

    [RelayCommand]
    private async Task Connect()
    {
        if (Busy || Sending || closing) return;
        Busy = true;
        try
        {
            if (Connected) { await Disconnect(); return; }
            var port = Port ?? throw new InvalidOperationException("Select a COM port first.");
            if (!int.TryParse(BaudText, out var baud) || baud <= 0)
                throw new ArgumentException("Enter a positive baud rate.");
            await serial.Open(port, baud, Config.AutoStart);
            Config.Baud = baud;
            if (Config.ClearOnConnect) Clear();
            Playing = Config.AutoStart;
            Connected = true;
            Status = Playing ? "Receiving" : "Paused · press Start to receive output";
        }
        catch (Exception ex) { Warn(ex.Message); }
        finally { Busy = false; }
    }

    private async Task Disconnect()
    {
        Connected = false;
        Playing = false;
        try { await serial.Close(); }
        finally
        {
            Drain();
            Status = pendingError ?? "Disconnected";
            if (pendingError != null) Warn(pendingError);
            pendingError = null;
        }
    }

    [RelayCommand]
    private async Task Send()
    {
        if (!CanSend || Sending || closing) return;
        Sending = true;
        try
        {
            string original = Input;
            await serial.Send(TerminalBuffer.EncodeCommand(original, Config.Raw));
            if (original.Length == 0) Warn("Empty command. Sent a newline.");
            if (original == Input) Input = "";
        }
        catch (Exception ex) { Warn("Write failed. " + ex.Message); }
        finally { Sending = false; }
    }

    [RelayCommand]
    private async Task Device(Operation operation)
    {
        if (Busy || Sending || closing) return;
        Busy = true;
        try
        {
            var serialReset = operation == Operation.Enter && !Config.UseTool;
            var target = Port;
            if (serialReset && target == null) throw new InvalidOperationException("Select a COM port first.");
            if (!serialReset) tool.Resolve(Config);
            if (operation == Operation.Backup && !Directory.Exists(Config.BackupFolder))
                throw new DirectoryNotFoundException("Choose a UF2 backup folder in Settings.");
            if (operation == Operation.Reflash)
            {
                PicoTool.CheckUf2(Config.Firmware);
                if (!await ui.ConfirmFlash(Config.Firmware)) return;
            }
            if (Connected) await Disconnect();
            Status = $"{operation} in progress… Keep the Pico connected.";
            string details = "";
            if (serialReset) await serial.Reset(target!);
            else details = await tool.Execute(operation, Config);
            Status = $"{operation} completed";
            if (details.Length > 0) await ui.Report(Status, details);
        }
        catch (Exception ex)
        {
            Status = $"{operation} failed";
            await ui.Report(Status, ex.Message);
        }
        finally { Busy = false; }
    }

    [RelayCommand]
    private async Task Browse(string key)
    {
        if (Busy) return;
        try
        {
            var value = await ui.Pick(key);
            if (value != null) SetPath(key, value);
        }
        catch (Exception ex) { Warn(ex.Message); }
    }

    [RelayCommand]
    private void ClearPath(string key) => SetPath(key, "");

    private void SetPath(string key, string value)
    {
        switch (key)
        {
            case nameof(Settings.Tool): Config.Tool = value; break;
            case nameof(Settings.Firmware): Config.Firmware = value; break;
            case nameof(Settings.LogFolder): Config.LogFolder = value; break;
            case nameof(Settings.BackupFolder): Config.BackupFolder = value; break;
        }
    }

    public async Task Shutdown()
    {
        closing = true;
        if (Connected) await Disconnect();
        Logging = false;
    }
}
