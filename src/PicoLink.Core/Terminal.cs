using System.Text;

namespace PicoLink.Core;

public sealed class Inbox
{
    public const int Limit = 150_000;
    private readonly StringBuilder pending = new();
    private bool enabled;
    private string? fault;

    public void Start(bool autoStart)
    {
        lock (pending)
        {
            pending.Clear();
            fault = null;
            enabled = autoStart;
        }
    }

    public void Display(bool value)
    {
        lock (pending) enabled = value;
    }

    public bool Receive(string text)
    {
        lock (pending)
        {
            if (fault != null) return false;
            if (!enabled) return true;
            if (text.Length > Limit - pending.Length)
            {
                fault = "Serial overload. More than 150,000 characters pending. Reduce the output rate and reconnect.";
                return false;
            }
            pending.Append(text);
            return true;
        }
    }

    public void Fail(string message)
    {
        lock (pending) fault ??= message;
    }

    public (string Text, string? Error) Drain()
    {
        lock (pending)
        {
            var result = (pending.ToString(), fault);
            pending.Clear();
            fault = null;
            return result;
        }
    }
}

public sealed class TerminalBuffer
{
    private readonly Queue<string> lines = new();
    private readonly StringBuilder tail = new();
    private bool afterCr;
    private int size;
    private const int CharLimit = 2_000_000;
    public int Limit { get; private set; } = 2000;
    public int Count => lines.Count + (tail.Length == 0 ? 0 : 1);
    public override string ToString() => string.Concat(lines) + tail.ToString();

    public void SetLimit(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        Limit = value;
        Trim();
    }

    public void Clear()
    {
        lines.Clear();
        tail.Clear();
        afterCr = false;
        size = 0;
    }

    public void Append(string batch)
    {
        foreach (var ch in batch)
        {
            var skip = afterCr && ch == '\n';
            afterCr = ch == '\r';
            if (skip) continue;
            if (ch is '\r' or '\n')
            {
                var line = tail.Append('\n').ToString();
                lines.Enqueue(line);
                size += line.Length;
                tail.Clear();
            }
            else tail.Append(ch);
        }
        Trim();
    }

    private void Trim()
    {
        while (lines.Count > 0 && (Count > Limit || size + tail.Length > CharLimit))
            size -= lines.Dequeue().Length;
        if (tail.Length > CharLimit) tail.Remove(0, tail.Length - CharLimit);
    }

    public static string EncodeCommand(string text, bool raw) =>
        raw && text.Length != 0 ? text : text + "\n";
}

public interface ISerial
{
    string[] Ports();
    Inbox Input { get; }
    Task Open(string port, int baud, bool autoStart);
    Task Close();
    Task Send(string text);
    Task Reset(string port);
}
