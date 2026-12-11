using Dara.Api.Authentication;
using Dara.Api.Hubs;
using Dara.Api.Hubs.Connections;
using Dara.Api.Hubs.Delivery;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Contracts.Hub;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Dara.Api.Extensions;

// the signalr hub of the host: its timing from the section SignalR of appsettings.json (checked at the start), the
// connections, and the way from an integration event to a signal (handlers, queue, worker)
public static class HubExtensions
{
    public static WebApplicationBuilder AddDaraHub(this WebApplicationBuilder builder, IEventBus eventBus, ClientConnections connections)
    {
        builder.Services.AddOptions<SignalRTimingOptions>()
            .Bind(builder.Configuration.GetSection(SignalRTimingOptions.Section))
            .Validate(o => o.KeepAliveInterval > TimeSpan.Zero, "SignalR:KeepAliveInterval must be positive")
            .Validate(o => o.ClientTimeoutInterval >= 2 * o.KeepAliveInterval, "SignalR:ClientTimeoutInterval must be at least twice SignalR:KeepAliveInterval")
            .ValidateOnStart();

        builder.Services.AddSignalR();
        builder.Services.AddOptions<HubOptions>()
            .Configure<IOptions<SignalRTimingOptions>>((hub, timing) =>
            {
                hub.KeepAliveInterval = timing.Value.KeepAliveInterval;
                hub.ClientTimeoutInterval = timing.Value.ClientTimeoutInterval;
            });

        var queue = new HubDeliveryQueue();
        builder.Services.AddSingleton(connections);
        builder.Services.AddSingleton(queue);
        builder.Services.AddHostedService<HubDeliveryWorker>();

        // while the host is built, so before the outbox workers of the modules start
        HubEventSubscriptions.Subscribe(eventBus, queue);

        return builder;
    }

    // every client connects (AnySession); the server closes a connection when its token expires, the client refreshes
    // the token over http and connects again
    public static WebApplication MapDaraHub(this WebApplication app)
    {
        app.MapHub<AppHub>("/" + HubSettings.Name, options => options.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(AuthPolicies.AnySession);

        return app;
    }
}
