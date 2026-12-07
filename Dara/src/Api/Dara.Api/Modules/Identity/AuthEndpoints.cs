using Dara.Api.Modules.Contracts;
using Dara.Modules.Identity.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Identity;

// sessions and tokens; every handler takes the module, the client that sends the request (from the query) and the request
public static class AuthEndpoints
{
    public const string ClientCodeRateLimit = "client-code";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth");

        auth.MapPost("/account/login", LoginAccountAsync).AllowAnonymous();
        auth.MapPost("/client/register", RegisterClientAsync).AllowAnonymous().RequireRateLimiting(ClientCodeRateLimit);
        auth.MapPost("/client/login", LoginClientAsync).AllowAnonymous().RequireRateLimiting(ClientCodeRateLimit);
        auth.MapPost("/refresh", RefreshAsync).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization();

        return app;
    }

    // the cookie of the panel
    private static async Task<IResult> LoginAccountAsync(IIdentityModule module, Guid clientId, AccountLoginRequest request)
    {
        return TypedResults.Ok();
    }

    // tokens for a new client, for a registration code
    private static async Task<IResult> RegisterClientAsync(IIdentityModule module, Guid clientId, RegisterClientRequest request)
    {
        return TypedResults.Ok();
    }

    // tokens for an existing client, for a login code
    private static async Task<IResult> LoginClientAsync(IIdentityModule module, Guid clientId, ClientLoginRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> RefreshAsync(IIdentityModule module, Guid clientId, RefreshTokensRequest request)
    {
        return TypedResults.Ok();
    }

    // clears the cookie or revokes the refresh token
    private static async Task<IResult> LogoutAsync(IIdentityModule module, Guid clientId, LogoutRequest request)
    {
        return TypedResults.Ok();
    }
}
