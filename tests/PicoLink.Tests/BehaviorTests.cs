using PicoLink.Core;
using Xunit;

namespace PicoLink.Tests;

public sealed class BehaviorTests : IDisposable, ISerial, IToolRunner, IUserInterface
{
    private readonly string folder = Directory.CreateTempSubdirectory("picolink-").FullName;
    private readonly MainViewModel vm;
    private readonly List<string[]> calls = [];
    private string[] ports = ["COM5"];
    private string? sent, report;
    private int baud;
    private bool open, confirmed;
    public Inbox Input { get; } = new();
    public string[] Ports() => ports;
    Task ISerial.Open(string port, int rate, bool autoStart)
    {
        open = true;
        baud = rate;
        Input.Start(autoStart);
        return Task.CompletedTask;
    }
    Task ISerial.Close() { open = false; return Task.CompletedTask; }
    Task ISerial.Send(string text) { sent = text; return Task.CompletedTask; }
    Task ISerial.Reset(string port)
    {
        Assert.False(open);
        baud = 1200;
        return Task.CompletedTask;
    }
    public Task<string> Run(string exe, params string[] arguments)
    {
        Assert.False(open);
        calls.Add(arguments);
        if (arguments[0] == "save") File.WriteAllBytes(arguments[2], Uf2());
        return Task.FromResult("Device details");
    }
    public Task<bool> ConfirmFlash(string path) => Task.FromResult(confirmed);
    Task IUserInterface.Report(string title, string details) { report = details; return Task.CompletedTask; }
    public Task<string?> Pick(string key) => Task.FromResult<string?>(folder);

    private static byte[] Uf2()
    {
        byte[] bytes = new byte[512];
        BitConverter.GetBytes(0x0A324655u).CopyTo(bytes, 0);
        BitConverter.GetBytes(0x9E5D5157u).CopyTo(bytes, 4);
        BitConverter.GetBytes(256u).CopyTo(bytes, 16);
        BitConverter.GetBytes(1u).CopyTo(bytes, 24);
        BitConverter.GetBytes(0x0AB16F30u).CopyTo(bytes, 508);
        return bytes;
    }

    private string FileName(string name) => Path.Combine(folder, name);
    public BehaviorTests()
    {
        Directory.CreateDirectory(FileName("Dependencies"));
        File.WriteAllText(FileName("Dependencies/picotool.exe"), "");
        vm = new MainViewModel(this, new PicoTool(this, folder), this, FileName("settings.json"));
    }

    private async Task Connect()
    {
        await vm.ScanPorts();
        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.True(vm.Connected);
    }

    [Fact]
    public async Task DefaultAndCustomBaudPersist()
    {
        await Connect();
        Assert.Equal(115000, baud);
        await vm.ConnectCommand.ExecuteAsync(null);
        vm.BaudText = "115200";
        await Connect();
        Assert.Equal(115200, baud);
        Assert.Equal(baud, Settings.Load(FileName("settings.json")).Baud);
    }

    [Fact]
    public async Task RejectInvalidRate()
    {
        vm.BaudText = "-2";
        await vm.ScanPorts();
        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.False(open);
        Assert.NotEmpty(vm.Warning);
    }

    [Fact]
    public async Task AutoConnectOnlyOnChangesWithOnePort()
    {
        vm.Config.AutoConnect = true;
        ports = ["COM4","COM5"];
        await vm.ScanPorts();
        Assert.False(open);
        ports = ["COM5"];
        await vm.ScanPorts();
        Assert.True(open);
        await vm.ConnectCommand.ExecuteAsync(null);
        await vm.ScanPorts();
        Assert.False(open);
    }

    [Fact]
    public async Task PauseDropsDataAndClearOnConnectResetsWindow()
    {
        vm.Config.AutoStart = false;
        await Connect();
        Input.Receive("lost");
        vm.PlayCommand.Execute(null);
        Input.Receive("shown");
        vm.PlayCommand.Execute(null);
        Input.Receive("lost too");
        await vm.Tick();
        Assert.Equal("shown", vm.Output);
        vm.Config.ClearOnConnect = true;
        await vm.ConnectCommand.ExecuteAsync(null);
        await Connect();
        Assert.Empty(vm.Output);
    }

    [Fact]
    public async Task OverloadDisconnectsAboveLimitOnly()
    {
        await Connect();
        Assert.True(Input.Receive(new string('x', 150000)));
        Assert.False(Input.Receive("!"));
        await vm.Tick();
        Assert.False(open);
        Assert.Contains("overload", vm.Warning);
    }

    [Theory]
    [InlineData("ping", false, "ping\n")]
    [InlineData("ping", true, "ping")]
    [InlineData("", true, "\n")]
    [InlineData("", false, "\n")]
    public async Task CommandEncoding(string text, bool raw, string expected)
    {
        await Connect();
        vm.Input = text;
        vm.Config.Raw = raw;
        await vm.SendCommand.ExecuteAsync(null);
        Assert.Equal(expected, sent);
        Assert.Equal(text.Length == 0, vm.Warning.Length > 0);
    }

    [Fact]
    public async Task ExportRespectsLineLimitAndLogRetainsRawText()
    {
        await Connect();
        vm.Config.LogFolder = folder;
        vm.Logging = true;
        vm.LimitText = "2";
        vm.SetLimitCommand.Execute(null);
        Input.Receive("one\r");
        await vm.Tick();
        Input.Receive("\ntwo\nthree");
        await vm.ExportCommand.ExecuteAsync(null);
        vm.ClearCommand.Execute(null);
        vm.Logging = false;
        Assert.Empty(vm.Output);
        Assert.Equal("two\nthree", File.ReadAllText(Directory.GetFiles(folder, "*export*.txt").Single()));
        Assert.Equal("one\r\ntwo\nthree", File.ReadAllText(Directory.GetFiles(folder, "*log*.txt").Single()));
    }

    [Fact]
    public async Task InfoClosesPortAndReboots()
    {
        await Connect();
        await vm.DeviceCommand.ExecuteAsync(Operation.Info);
        Assert.False(open);
        Assert.Equal(["info","-a","-F"], calls[0]);
        Assert.Equal(["reboot"], calls[1]);
        Assert.Equal("Device details", report);
    }

    [Fact]
    public async Task BackupIsACompleteUf2()
    {
        vm.Config.BackupFolder = folder;
        await vm.DeviceCommand.ExecuteAsync(Operation.Backup);
        var path = Directory.GetFiles(folder, "Picolink_backup_*.uf2").Single();
        Assert.Equal(Uf2(), File.ReadAllBytes(path));
        Assert.Contains(path, report);
    }

    [Fact]
    public async Task OnlyValidConfirmedFirmwareCanBeFlashed()
    {
        await Connect();
        vm.Config.Firmware = FileName("test firmware.uf2");
        File.WriteAllBytes(vm.Config.Firmware, new byte[512]);
        confirmed = true;
        await vm.DeviceCommand.ExecuteAsync(Operation.Reflash);
        Assert.Empty(calls);
        File.WriteAllBytes(vm.Config.Firmware, Uf2());
        confirmed = false;
        await vm.DeviceCommand.ExecuteAsync(Operation.Reflash);
        Assert.True(open);
        Assert.Empty(calls);
        confirmed = true;
        await vm.DeviceCommand.ExecuteAsync(Operation.Reflash);
        Assert.Equal(["load","-v","-x",vm.Config.Firmware,"-F"], calls.Single());
    }

    [Fact]
    public async Task SerialResetDoesNotRequireTool()
    {
        File.Delete(FileName("Dependencies/picotool.exe"));
        await Connect();
        vm.Config.UseTool = false;
        await vm.DeviceCommand.ExecuteAsync(Operation.Enter);
        Assert.Empty(calls);
        Assert.False(open);
        Assert.Equal(1200, baud);
        Assert.Equal(115000, vm.Config.Baud);
    }

    [Fact]
    public async Task AllRebootModes()
    {
        await vm.DeviceCommand.ExecuteAsync(Operation.Enter);
        await vm.DeviceCommand.ExecuteAsync(Operation.Leave);
        await vm.DeviceCommand.ExecuteAsync(Operation.Reboot);
        Assert.Equal(["reboot","-u","-f"], calls[0]);
        Assert.Equal(["reboot"], calls[1]);
        Assert.Equal(["reboot","-f"], calls[2]);
    }

    public void Dispose() => Directory.Delete(folder, true);
}
