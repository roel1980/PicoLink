using System.Buffers.Binary;
using System.Diagnostics;

namespace PicoLink.Core;

public enum Operation { Info, Backup, Reflash, Reboot, Enter, Leave }

public interface IToolRunner
{
    Task<string> Run(string exe, params string[] arguments);
}

public sealed class ToolRunner : IToolRunner
{
    public async Task<string> Run(string exe, params string[] arguments)
    {
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(exe))!
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Could not start picotool.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var result = (await stdout + Environment.NewLine + await stderr).Trim();
        if (process.ExitCode != 0)
            throw new IOException($"picotool {arguments[0]} failed ({process.ExitCode}).\n{result}");
        return result;
    }
}

public sealed class PicoTool(IToolRunner runner, string appFolder)
{
    public static void CheckUf2(string path)
    {
        if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".uf2", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a .uf2 firmware file in Settings.");
        using var input = File.OpenRead(path);
        if (input.Length == 0 || input.Length % 512 != 0)
            throw new InvalidDataException("Invalid UF2 file size.");
        Span<byte> block = stackalloc byte[512];
        while (input.Position < input.Length)
        {
            input.ReadExactly(block);
            if (BinaryPrimitives.ReadUInt32LittleEndian(block) != 0x0A324655 ||
                BinaryPrimitives.ReadUInt32LittleEndian(block[4..]) != 0x9E5D5157 ||
                BinaryPrimitives.ReadUInt32LittleEndian(block[508..]) != 0x0AB16F30 ||
                BinaryPrimitives.ReadUInt32LittleEndian(block[16..]) > 476)
                throw new InvalidDataException($"Invalid UF2 block at offset {input.Position - 512}.");
        }
    }

    public string Resolve(Settings settings)
    {
        var exe = settings.ResolveTool(appFolder);
        if (!File.Exists(exe)) throw new FileNotFoundException(
            @"Select picotool.exe in Settings or put it in Dependencies\picotool.exe.");
        return exe;
    }

    public async Task<string> Execute(Operation operation, Settings settings)
    {
        var exe = Resolve(settings);
        switch (operation)
        {
            case Operation.Enter: return await runner.Run(exe, "reboot", "-u", "-f");
            case Operation.Leave: return await runner.Run(exe, "reboot");
            case Operation.Reboot: return await runner.Run(exe, "reboot", "-f");
            case Operation.Info:
                // -F brings a compatible board into BOOTSEL and leaves it there.
                var info = await runner.Run(exe, "info", "-a", "-F");
                try { await runner.Run(exe, "reboot"); }
                catch (Exception ex) { return info + "\n\nCould not reboot automatically.\n" + ex.Message; }
                return info;
            case Operation.Backup:
                var output = settings.OutputPath("Picolink_backup", "uf2", true);
                var temp = Path.ChangeExtension(output, "partial.uf2");
                try
                {
                    await runner.Run(exe, "save", "-a", temp, "-f");
                    CheckUf2(temp);
                    File.Move(temp, output);
                    return "Backup saved to\n" + output;
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            case Operation.Reflash:
                CheckUf2(settings.Firmware);
                return await runner.Run(exe, "load", "-v", "-x", settings.Firmware, "-F");
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}
