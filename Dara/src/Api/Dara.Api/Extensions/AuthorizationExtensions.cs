using Dara.Api.Authorization;

namespace Dara.Api.Extensions;

// what the host checks itself before it calls a module; the policies of the schemes are in AuthenticationSetup
public static class AuthorizationExtensions
{
    public static WebApplicationBuilder AddDaraAuthorization(this WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<ActingClientResolver>();

        return builder;
    }
}
