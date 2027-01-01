using Dara.Api.Authentication;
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
        builder.Services.AddSingleton<EndedSignInsRegistry>();
        builder.Services.AddHostedService<EndedSessionsWarmup>();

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
                    // a revoked client and an ended sign-in are refused at once, not only when the access token expires;
                    // the panel cookie belongs to the main client, which cannot be revoked
                    OnTokenValidated = context =>
                    {
                        var services = context.HttpContext.RequestServices;
                        var user = context.Principal!;
                        if (!user.HasClaim(c => c.Type == AuthClaims.SignedInAt))
                            context.Fail("a token of an earlier version of the server, the client refreshes it");
                        else if (services.GetRequiredService<RevokedClientsRegistry>().IsRevoked(user.ClientId()))
                            context.Fail("the client was revoked");
                        else if (services.GetRequiredService<EndedSignInsRegistry>().IsEnded(user.ClientId(), user.SignedInAt()))
                            context.Fail("the sign-in of the client ended");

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
