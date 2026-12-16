using Dara.DevTools.Environment;

namespace Dara.DevTools.Logs;

// the end of a log file, read while the part still writes it, with every line through the redactor; --follow waits for
// new lines until Ctrl+C, --grep keeps the lines with a text
public static class LogTail
{
    private static readonly TimeSpan FollowInterval = TimeSpan.FromMilliseconds(500);

    public static async Task<int> ShowAsync(string file, int lines, bool follow, string? grep, SecretRedactor redactor, TextWriter output,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(file))
        {
            output.WriteLine($"no log {file}");
            return 1;
        }

        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var last = new Queue<string>();
        while (await reader.ReadLineAsync(cancellationToken) is { } read)
        {
            // the search sees the hidden text only
            var line = redactor.Redact(read);
            if (!Matches(line, grep))
                continue;

            last.Enqueue(line);
            if (last.Count > lines)
                last.Dequeue();
        }

        foreach (var line in last)
            output.WriteLine(line);

        if (!follow)
            return 0;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var read = await reader.ReadLineAsync(cancellationToken);
                if (read is null)
                    await Task.Delay(FollowInterval, cancellationToken);
                else if (redactor.Redact(read) is var line && Matches(line, grep))
                    output.WriteLine(line);
            }
        }
        catch (OperationCanceledException)
        {
        }

        return 0;
    }

    private static bool Matches(string line, string? grep)
    {
        return grep is null || line.Contains(grep, StringComparison.OrdinalIgnoreCase);
    }
}
