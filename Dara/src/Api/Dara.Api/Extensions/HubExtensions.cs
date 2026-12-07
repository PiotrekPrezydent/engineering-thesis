using Dara.Api.Authentication;
using Dara.Api.Hubs;
using Dara.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Dara.Api.Extensions;

// the signalr hub of the host: its timing from the section SignalR of appsettings.json, checked at the start
public static class HubExtensions
{
    public static WebApplicationBuilder AddDaraHub(this WebApplicationBuilder builder)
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

        return builder;
    }

    // only a client token connects; the server closes the connection when the token expires, the client refreshes the
    // token over http and connects again
    public static WebApplication MapDaraHub(this WebApplication app)
    {
        app.MapHub<AppHub>(Connections.HubName, options => options.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(AuthPolicies.Client);

        return app;
    }
}
