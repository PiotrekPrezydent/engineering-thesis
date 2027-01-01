using Dara.Api.Authentication;
using Dara.Api.Extensions;
using Dara.Api.Hubs.Connections;
using Dara.Api.Modules.Identity.Mapping;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.Commands.RegisterClient;
using Dara.Modules.Identity.Application.PanelSignIns.Commands.SignInAccount;
using Dara.Modules.Identity.Application.PanelSignIns.Commands.SignOutAccount;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.UserSessions.Commands.RefreshSession;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignInClient;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignOutClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Dara.Api.Modules.Identity.Endpoints;

// sign-in and sign-out; every route is anonymous except logout. A refused sign-in is a result of the module (AuthError),
// not an exception, so it becomes a problem here (AuthErrorProblems)
public static class AuthEndpoints
{
    // far more than a login and the longest password need; the body is kept in memory before the attempt is counted
    private const long MaxPasswordSignInBytes = 16 * 1024;

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup(AuthRoutes.Prefix);

        auth.MapPost(AuthRoutes.AccountLoginTemplate, SignInAccountAsync).AllowAnonymous().RequireRateLimiting(IdentityApi.PasswordRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(MaxPasswordSignInBytes));
        auth.MapPost(AuthRoutes.ClientRegisterTemplate, RegisterClientAsync).AllowAnonymous().RequireRateLimiting(IdentityApi.ClientCodeRateLimit);
        auth.MapPost(AuthRoutes.ClientLoginTemplate, SignInClientAsync).AllowAnonymous().RequireRateLimiting(IdentityApi.ClientCodeRateLimit);
        auth.MapPost(AuthRoutes.RefreshTemplate, RefreshSessionAsync).AllowAnonymous();
        auth.MapPost(AuthRoutes.LogoutTemplate, SignOutAsync);

        return app;
    }

    // the panel: the answer sets the cookie, the body is empty
    private static async Task<Results<NoContent, ProblemHttpResult>> SignInAccountAsync(SignInAccountRequest request, IIdentityModule identity,
        HttpContext context)
    {
        var result = await identity.ExecuteCommandAsync<SignInAccountCommand, AccountSignInResult>(
            new SignInAccountCommand(request.Login, request.Password));
        if (!result.Succeeded)
            return result.Error!.Value.ToProblem();

        await context.SignInAsync(AccountCookie.Scheme, AccountCookie.CreatePrincipal(result.UserId, result.MainClientId, result.PanelSignInId));
        return TypedResults.NoContent();
    }

    // a new client with the registration code of the panel
    private static async Task<Results<Ok<AuthTokensResponse>, ProblemHttpResult>> RegisterClientAsync(RegisterClientRequest request,
        IIdentityModule identity, AccessTokenIssuer issuer)
    {
        var result = await identity.ExecuteCommandAsync<RegisterClientCommand, ClientTokensResult>(
            new RegisterClientCommand(request.Code, request.Kind, request.ClientDeviceType, request.Name));

        return Tokens(result, issuer);
    }

    // an existing client (a new copy of its app) with the login code of the panel; the earlier copy stops working before the
    // answer, so two copies never run the same call
    private static async Task<Results<Ok<AuthTokensResponse>, ProblemHttpResult>> SignInClientAsync(SignInClientRequest request,
        IIdentityModule identity, AccessTokenIssuer issuer, EndedSignInsRegistry endedSignIns, ClientConnections connections)
    {
        var result = await identity.ExecuteCommandAsync<SignInClientCommand, ClientTokensResult>(new SignInClientCommand(request.Code));
        if (result.Succeeded)
        {
            endedSignIns.Add(result.ClientId, result.SignedInAt!.Value);
            connections.AbortOwn(result.ClientId);
        }

        return Tokens(result, issuer);
    }

    // a refresh token works once, and once more for a short time when the answer got lost; any other reuse ends the session
    // of the client in the module, so every copy of the client stops working here
    private static async Task<Results<Ok<AuthTokensResponse>, ProblemHttpResult>> RefreshSessionAsync(RefreshSessionRequest request,
        IIdentityModule identity, AccessTokenIssuer issuer, EndedSignInsRegistry endedSignIns, ClientConnections connections)
    {
        var result = await identity.ExecuteCommandAsync<RefreshSessionCommand, ClientTokensResult>(new RefreshSessionCommand(request.RefreshToken));
        if (result.EndedAt is { } endedAt)
        {
            endedSignIns.Add(result.ClientId, endedAt);
            connections.AbortOwn(result.ClientId);
        }

        return Tokens(result, issuer);
    }

    // always the own session from the claims, X-Act-As means nothing here: the sign-in of the panel with its cookie, or
    // the whole session of a client (all its tokens). signalr does not check the cookie or the token again during a
    // connection, so the hub connections of the ended sign-in are closed here
    private static async Task<NoContent> SignOutAsync(IIdentityModule identity, EndedSignInsRegistry endedSignIns, ClientConnections connections,
        TimeProvider timeProvider, HttpContext context)
    {
        var user = context.User;
        if (user.IsPanel())
        {
            await identity.ExecuteCommandAsync(new SignOutAccountCommand(user.UserId(), user.PanelSignInId()));
            connections.AbortPanelSignIn(user.PanelSignInId());
            await context.SignOutAsync(AccountCookie.Scheme);
        }
        else
        {
            // taken before the command, so a login code typed right after the sign-out is not refused
            var endedAt = timeProvider.GetUtcNow().UtcDateTime;
            await identity.ExecuteCommandAsync(new SignOutClientCommand(user.UserId(), user.ClientId()));
            endedSignIns.Add(user.ClientId(), endedAt);
            connections.AbortOwn(user.ClientId());
        }

        return TypedResults.NoContent();
    }

    private static Results<Ok<AuthTokensResponse>, ProblemHttpResult> Tokens(ClientTokensResult result, AccessTokenIssuer issuer)
    {
        if (!result.Succeeded)
            return result.Error!.Value.ToProblem();

        return TypedResults.Ok(result.ToResponse(issuer));
    }
}
