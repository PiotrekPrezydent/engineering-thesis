using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Dara.Testing;

// a small http server on this computer that only the test knows; it reads whole requests, keeps their heads and bodies and
// closes the connection after every answer
public sealed class LoopbackServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentQueue<string> _requests = new();
    private readonly ConcurrentQueue<string> _bodies = new();
    private readonly Func<string, byte[]> _answer;
    private readonly Task _accepting;

    // the answer is the whole one with its head, for the first line of the request; an empty one only closes the connection
    public LoopbackServer(Func<string, byte[]> answer)
    {
        _answer = answer;
        _listener.Start();
        _accepting = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public IReadOnlyList<string> Requests => _requests.ToArray();

    // of the requests that had one, a character is a byte
    public IReadOnlyList<string> Bodies => _bodies.ToArray();

    public static byte[] Answer(string status, string body = "", string headers = "") =>
        Encoding.UTF8.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n{headers}\r\n{body}");

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        // only then stop: the loop must not accept on a stopped listener
        await _accepting;
        _listener.Stop();
        _stopping.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stopping.Token);
                await AnswerAsync(client.GetStream());
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
    }

    private async Task AnswerAsync(NetworkStream stream)
    {
        try
        {
            // one byte is one character, so the length of the body counts characters
            using var reader = new StreamReader(stream, Encoding.Latin1, false, 1024, leaveOpen: true);
            var head = new List<string>();
            while (await reader.ReadLineAsync(_stopping.Token) is { Length: > 0 } line)
                head.Add(line);

            // a connection without a request
            if (head.Count == 0)
                return;

            // a connection closed with an unread body would break the answer
            const string lengthHeader = "Content-Length:";
            var length = int.Parse(head.FirstOrDefault(h => h.StartsWith(lengthHeader, StringComparison.OrdinalIgnoreCase))?[lengthHeader.Length..] ?? "0");
            var body = head.Any(h => h.StartsWith("Transfer-Encoding: chunked", StringComparison.OrdinalIgnoreCase))
                ? await ReadChunksAsync(reader)
                : await ReadAsync(reader, length);
            if (body.Length > 0)
                _bodies.Enqueue(body);

            _requests.Enqueue(string.Join('\n', head));
            await stream.WriteAsync(_answer(head[0]), _stopping.Token);
        }
        catch (IOException)
        {
            // the client went away
        }
    }

    private async Task<string> ReadAsync(StreamReader reader, int length)
    {
        // a read of nothing would wait for the client
        if (length == 0)
            return "";

        var text = new char[length];
        await reader.ReadBlockAsync(text, _stopping.Token);
        return new string(text);
    }

    // a json body of HttpClient comes without its length: parts with their own, an empty one ends them
    private async Task<string> ReadChunksAsync(StreamReader reader)
    {
        var body = new StringBuilder();
        while (true)
        {
            var length = Convert.ToInt32(await reader.ReadLineAsync(_stopping.Token), 16);
            body.Append(await ReadAsync(reader, length));
            await reader.ReadLineAsync(_stopping.Token);
            if (length == 0)
                return body.ToString();
        }
    }
}
