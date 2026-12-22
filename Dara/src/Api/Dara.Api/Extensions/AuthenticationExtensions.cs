using Dara.Api.Authentication;
using Dara.Contracts.Hub;
using Dara.Modules.Identity.Application.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Dara.Api.Extensions;

// two ways of signing in under one policy (AuthPolicies.AnySession): the client token (jwt) and the cookie of the panel
public static class AuthenticationExtensions
{
    public static WebApplicationBuilder AddDaraAuthentication(this WebApplicationBuilder builder)
    {
        var jwt = JwtOptions.FromConfiguration(builder.Configuration);
        // the section the identity module reads, so the lifetime of the cookie follows the one of the sign-in it holds
        var identity = builder.Configuration.GetSection("Modules:Identity").Get<IdentityOptions>() ?? new IdentityOptions();
        builder.Services.AddSingleton(jwt);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<AccessTokenIssuer>();
        builder.Services.AddSingleton<RevokedClientsRegistry>();
        builder.Services.AddHostedService<RevokedClientsWarmup>();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // claims keep their jwt names (sub, scope, client, sid)
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    // one server issues and checks, without it an expired token would work 5 more minutes
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = AuthClaims.Subject
                };
                options.Events = new JwtBearerEvents
                {
                    // a browser without the cookie cannot set headers on a websocket, so the hub also takes the token from the query
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query[HubSettings.AccessTokenQuery];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/" + HubSettings.Name))
                            context.Token = token;

                        return Task.CompletedTask;
                    },
                    // a revoked client is refused at once, not only when its access token expires; the panel cookie
                    // belongs to the main client, which cannot be revoked
                    OnTokenValidated = context =>
                    {
                        var registry = context.HttpContext.RequestServices.GetRequiredService<RevokedClientsRegistry>();
                        var client = context.Principal?.FindFirst(AuthClaims.Client)?.Value;
                        if (Guid.TryParse(client, out var clientId) && registry.IsRevoked(clientId))
                            context.Fail("the client was revoked");

                        return Task.CompletedTask;
                    }
                };
            })
            .AddCookie(AccountCookie.Scheme, options => AccountCookie.Configure(options, identity.PanelSignInIdleLifetime));

        builder.Services.AddAuthorization(AuthPolicies.Configure);

        return builder;
    }

    // after UseAuthorization: changes and hub connections with the panel cookie must come from the panel
    public static WebApplication UsePanelOrigin(this WebApplication app)
    {
        app.UseMiddleware<PanelOriginMiddleware>();
        return app;
    }
}
