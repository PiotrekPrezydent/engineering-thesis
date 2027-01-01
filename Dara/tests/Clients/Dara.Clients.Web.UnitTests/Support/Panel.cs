using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Live;
using Dara.Clients.Web.Session;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Dara.Clients.Web.UnitTests.Support;

// the services of the panel without its pages, in a stub browser against a stub server
public sealed class Panel : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public Panel(string origin = "http://dara.test/")
    {
        Navigation = new StubNavigation(origin);
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(new HttpClient(Server) { BaseAddress = new Uri(origin) })
            .AddSingleton<NavigationManager>(Navigation)
            .AddSingleton<IJSRuntime>(Tab)
            .AddSingleton<PanelHttp>()
            .AddSingleton<AntiforgeryTokenStore>()
            .AddSingleton<AuthApi>()
            .AddSingleton<AccountApi>()
            .AddSingleton<ClientsApi>()
            .AddSingleton<AccountSession>()
            .AddSingleton<ActingClientState>()
            .AddSingleton<ToastService>()
            .AddSingleton<CrumbNames>()
            .AddSingleton<PanelHubEvents>()
            .AddSingleton<PanelHub>()
            .BuildServiceProvider();
    }

    public StubServer Server { get; } = new();
    public StubNavigation Navigation { get; }
    public TabStorage Tab { get; } = new();

    public PanelHttp Http => _services.GetRequiredService<PanelHttp>();
    public ActingClientState Acting => _services.GetRequiredService<ActingClientState>();
    public AccountSession Account => _services.GetRequiredService<AccountSession>();
    public PanelHub Hub => _services.GetRequiredService<PanelHub>();

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
