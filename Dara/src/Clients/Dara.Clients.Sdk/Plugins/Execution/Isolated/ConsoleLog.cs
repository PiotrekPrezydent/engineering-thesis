namespace Dara.Clients.Sdk.Plugins.Execution.Isolated;

// the output of a plugin process without a window: the arguments and results of its calls are in it, so a line is cut and
// the file starts again once it is full instead of growing for as long as the client lives
internal sealed class ConsoleLog : IDisposable
{
    private const long MaxLength = 1024 * 1024;
    private const int MaxLine = 500;

    private readonly Lock _lock = new();
    private readonly StreamWriter _writer;
    private bool _disposed;

    public ConsoleLog(string path)
    {
        var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        file.Seek(0, SeekOrigin.End);
        _writer = new StreamWriter(file) { AutoFlush = true };
    }

    // null is the end of the output; a line after the dispose is lost
    public void Write(string? line)
    {
        lock (_lock)
        {
            if (line is null || _disposed)
                return;

            if (_writer.BaseStream.Length > MaxLength)
                _writer.BaseStream.SetLength(0);

            _writer.WriteLine(line.Length <= MaxLine ? line : $"{line[..MaxLine]}...");
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _writer.Dispose();
        }
    }
}
