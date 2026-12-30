using Dara.Api.Authentication;
using Dara.Api.Authorization;
using Dara.Api.Extensions;
using Dara.Api.Hubs.Connections;
using Dara.Api.Modules.Identity.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Users.Commands.ChangeAccountEmail;
using Dara.Modules.Identity.Application.Users.Commands.ChangeAccountPassword;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetAccount;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Dara.Api.Modules.Identity.Endpoints;

// the account of the acting client; a change needs the permission on that account (RequireAccountPermission)
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup(AccountRoutes.Prefix);

        account.MapGet("", GetAccountAsync);
        account.MapPut(AccountRoutes.EmailTemplate, ChangeAccountEmailAsync)
            .RequireRateLimiting(IdentityApi.CurrentPasswordRateLimit)
            .RequireAccountPermission(IdentityAuth.Permissions.ChangeUserEmail);
        account.MapPut(AccountRoutes.PasswordTemplate, ChangeAccountPasswordAsync)
            .RequireAuthorization(AuthPolicies.Panel)
            .RequireRateLimiting(IdentityApi.CurrentPasswordRateLimit)
            .RequireAccountPermission(IdentityAuth.Permissions.ChangeUserPassword);
        account.MapGet(AccountRoutes.AntiforgeryTemplate, GetAntiforgeryToken)
            .RequireAuthorization(AuthPolicies.Panel);

        return app;
    }

    private static async Task<Results<Ok<AccountResponse>, ProblemHttpResult>> GetAccountAsync(ActingClient acting, IIdentityModule identity)
    {
        var account = await identity.ExecuteQueryAsync<GetAccountQuery, AccountDto?>(new GetAccountQuery(acting.UserId));
        if (account is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(account.ToResponse());
    }

    // a wrong current password is 403 invalid_password, a wrong format or a taken e-mail 400
    private static async Task<NoContent> ChangeAccountEmailAsync(ChangeAccountEmailRequest request, ActingClient acting, IIdentityModule identity)
    {
        await identity.ExecuteCommandAsync(new ChangeAccountEmailCommand(acting.UserId, request.CurrentPassword, request.NewEmail));
        return TypedResults.NoContent();
    }

    // only the panel: the module ends the other sign-ins of the panel and their open connections close, this one and the
    // sessions of the clients stay
    private static async Task<NoContent> ChangeAccountPasswordAsync(ChangeAccountPasswordRequest request, ActingClient acting,
        IIdentityModule identity, ClientConnections connections, HttpContext context)
    {
        var user = context.User;
        await identity.ExecuteCommandAsync(new ChangeAccountPasswordCommand(acting.UserId, user.PanelSignInId(),
            request.CurrentPassword, request.NewPassword));
        connections.AbortOtherPanelSignIns(user.ClientId(), user.PanelSignInId());
        return TypedResults.NoContent();
    }

    // the panel takes a token here for its forms with a file (the upload of a plugin); the token is bound to the
    // identity of the cookie, so after a new sign-in the panel takes a new one. Json requests of the panel need none
    private static Ok<AntiforgeryTokenResponse> GetAntiforgeryToken(HttpContext context, IAntiforgery antiforgery,
        IOptions<AntiforgeryOptions> options)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        return TypedResults.Ok(new AntiforgeryTokenResponse(tokens.RequestToken!, options.Value.FormFieldName, options.Value.HeaderName));
    }
}
