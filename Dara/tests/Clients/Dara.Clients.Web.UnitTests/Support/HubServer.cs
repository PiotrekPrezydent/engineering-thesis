using Dara.Contracts.Hub;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Web.UnitTests.Support;

// a hub at /app on a free port that writes down for which client each connection came
public sealed class HubServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly Connections _connections;

    private HubServer(WebApplication app)
    {
        _app = app;
        _connections = app.Services.GetRequiredService<Connections>();
    }

    public string Origin => _app.Urls.Single() + "/";

    public IReadOnlyList<Guid?> ActAs
    {
        get { lock (_connections) return _connections.Select(c => c.ActAs).ToList(); }
    }

    public static async Task<HubServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<Connections>()
            // like the real hub: a client without a ping gives the connection up by itself
            .AddSignalR(hub => hub.KeepAliveInterval = HubSettings.ClientKeepAliveInterval);
        var app = builder.Build();
        app.MapHub<AppHub>("/" + HubSettings.Name);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new HubServer(app);
    }

    // ends the last connection from the side of the server
    public void Break()
    {
        lock (_connections) _connections[^1].Caller.Abort();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private sealed class Connections : List<(Guid? ActAs, HubCallerContext Caller)>;

    private sealed class AppHub(Connections connections) : Hub
    {
        public override Task OnConnectedAsync()
        {
            var actAs = Context.GetHttpContext()!.Request.Query[HubSettings.ActAsQuery].ToString();
            lock (connections) connections.Add((actAs.Length == 0 ? null : Guid.Parse(actAs), Context));
            return Task.CompletedTask;
        }
    }
}
