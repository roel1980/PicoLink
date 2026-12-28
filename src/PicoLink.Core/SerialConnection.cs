using System.IO.Ports;
using System.Text;

namespace PicoLink.Core;

public sealed class SerialConnection : ISerial
{
    private SerialPort? current;
    private CancellationTokenSource? stop;
    private Task? reader;
    public Inbox Input { get; } = new();
    public string[] Ports() => SerialPort.GetPortNames().Distinct().OrderBy(x => x.Length).ThenBy(x => x).ToArray();

    public async Task Open(string port, int baud, bool autoStart)
    {
        if (current != null) throw new InvalidOperationException("Already connected.");
        var device = new SerialPort(port, baud, Parity.None, 8, StopBits.One)
        {
            DtrEnable = true, RtsEnable = true, Encoding = Encoding.UTF8,
            ReadTimeout = 150, WriteTimeout = 1000, ReadBufferSize = 65536
        };
        try { await Task.Run(device.Open); }
        catch { device.Dispose(); throw; }
        current = device;
        Input.Start(autoStart);
        stop = new();
        var token = stop.Token;
        reader = Task.Run(() => Read(device, token));
    }

    private void Read(SerialPort device, CancellationToken token)
    {
        var buffer = new byte[8192];
        var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
        var decoder = Encoding.UTF8.GetDecoder();
        try
        {
            while (!token.IsCancellationRequested)
            {
                int count;
                try { count = device.Read(buffer, 0, buffer.Length); }
                catch (TimeoutException) { continue; }
                if (count == 0) throw new IOException("The device stopped responding.");
                int length = decoder.GetChars(buffer, 0, count, chars, 0);
                if (!Input.Receive(new string(chars, 0, length))) break;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            if (!token.IsCancellationRequested) Input.Fail(ex.Message);
        }
        finally
        {
            if (!token.IsCancellationRequested)
                try { device.Close(); } catch (Exception ex) { Input.Fail(ex.Message); }
        }
    }

    public async Task Close()
    {
        var device = current;
        if (device == null) return;
        current = null;
        stop!.Cancel();
        try { await reader!; }
        finally
        {
            stop.Dispose();
            await Task.Run(device.Dispose);
        }
    }

    public Task Send(string text)
    {
        var device = current ?? throw new InvalidOperationException("Connect a serial port first.");
        return Task.Run(() => device.Write(text));
    }

    public Task Reset(string port) => Task.Run(() =>
    {
        using var device = new SerialPort(port, 1200) { DtrEnable = true };
        device.Open();
        Thread.Sleep(100);
        device.DtrEnable = false;
    });
}
