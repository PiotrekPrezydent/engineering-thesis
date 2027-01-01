using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Dara.Clients.Cli.UnitTests;

// a server on this computer for a whole DaraClient, which makes its own http client; the test says what a route answers
public sealed class LocalServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly List<string> _requests = [];

    // the status and the body, null for an answer without one
    private readonly Func<string, (HttpStatusCode Status, object? Body)> _answer;

    public LocalServer(Func<string, (HttpStatusCode Status, object? Body)> answer)
    {
        _answer = answer;
        Address = new Uri($"http://127.0.0.1:{FreePort()}/");
        _listener.Prefixes.Add(Address.ToString());
        _listener.Start();
        _ = AnswerAsync();
    }

    public Uri Address { get; }

    // the method and the path of every request
    public IReadOnlyList<string> Requests
    {
        get
        {
            lock (_requests)
                return [.. _requests];
        }
    }

    public void Dispose() => _listener.Close();

    private async Task AnswerAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            var request = $"{context.Request.HttpMethod} {context.Request.Url!.AbsolutePath}";
            lock (_requests)
                _requests.Add(request);

            var (status, body) = _answer(request);
            context.Response.StatusCode = (int)status;
            context.Response.ContentType = (int)status < 400 ? "application/json" : "application/problem+json";
            context.Response.Close(body is null ? [] : JsonSerializer.SerializeToUtf8Bytes(body, JsonSerializerOptions.Web), willBlock: false);
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
