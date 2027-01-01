using Dara.Clients.Web.Api.Groups;
using Dara.Clients.Web.Api.Http;
using Dara.Clients.Web.Api.Identity;
using Dara.Clients.Web.Components.Feedback;
using Dara.Clients.Web.Live;
using Dara.Clients.Web.Session;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Dara.Clients.Web.UnitTests.Support;

// the services of the panel in a stub browser against a stub server, and single components drawn with them
public sealed class Panel : IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly HtmlRenderer _renderer;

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
            .AddSingleton<MessagesApi>()
            .AddSingleton<AgentRunsApi>()
            .AddSingleton<ToolCallsApi>()
            .AddSingleton<AccountSession>()
            .AddSingleton<ActingClientState>()
            .AddSingleton<ToastService>()
            .AddSingleton<CrumbNames>()
            .AddSingleton<PanelHubEvents>()
            .AddSingleton<PanelHub>()
            .BuildServiceProvider();
        _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
    }

    public StubServer Server { get; } = new();
    public StubNavigation Navigation { get; }
    public TabStorage Tab { get; } = new();

    public PanelHttp Http => _services.GetRequiredService<PanelHttp>();
    public ActingClientState Acting => _services.GetRequiredService<ActingClientState>();
    public AccountSession Account => _services.GetRequiredService<AccountSession>();
    public PanelHub Hub => _services.GetRequiredService<PanelHub>();

    // the component after everything it reads at the start
    public Task<Screen> OpenAsync<T>(params (string Name, object? Value)[] parameters) where T : IComponent
    {
        return _renderer.Dispatcher.InvokeAsync(async () =>
            new Screen(_renderer, await _renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters.ToDictionary(p => p.Name, p => p.Value)))));
    }

    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _services.DisposeAsync();
    }
}
