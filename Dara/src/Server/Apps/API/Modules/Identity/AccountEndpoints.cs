using System.Security.Claims;
using Dara.Server.Apps.API.Common.Authentication;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Identity.Application;
using Dara.Server.Modules.Identity.Application.Account;
using Dara.Server.Modules.Identity.Domain.Users.Rules;
using Dara.Shared.Contracts.Account;
using Dara.Shared.Contracts.Errors;
using Microsoft.AspNetCore.Mvc;

namespace Dara.Server.Apps.API.Modules.Identity;

// the account panel reads its account and changes the e-mail and the password with the current password (the cookie
// of the panel); the clients of the account are in AccountClientsEndpoints
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AccountRoutes.Account)
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<AccountProblems>();

        group.MapGet("/", GetAsync);
        group.MapPut("/email", ChangeEmailAsync);
        group.MapPut("/password", ChangePasswordAsync);

        return app;
    }

    private static async Task<IResult> GetAsync(ClaimsPrincipal user, [FromServices] IIdentityModule identity)
    {
        var account = await identity.ExecuteQueryAsync<GetAccountQuery, AccountDto?>(new GetAccountQuery(user.UserId()));
        return account is null
            ? ClientProblems.Problem(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound, "No such account")
            : TypedResults.Ok(new AccountResponse(account.UserId, account.Login, account.Email));
    }

    private static async Task<IResult> ChangeEmailAsync(ChangeEmailRequest request, ClaimsPrincipal user, [FromServices] IIdentityModule identity)
    {
        await identity.ExecuteCommandAsync(new ChangeAccountEmailCommand(user.UserId(), request.CurrentPassword, request.NewEmail));
        return TypedResults.NoContent();
    }

    // the other browsers of the account sign in again, this one and the clients of the hub stay
    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, ClaimsPrincipal user, [FromServices] IIdentityModule identity)
    {
        await identity.ExecuteCommandAsync(new ChangeAccountPasswordCommand(user.UserId(), user.PanelSignInId(), request.CurrentPassword, request.NewPassword));
        return TypedResults.NoContent();
    }

    // a wrong current password is 403 (the cookie is fine, the proof is not), any other rule is 400 with its name
    private class AccountProblems : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            try
            {
                return await next(context);
            }
            catch (BuisnessRuleValidationException exception) when (exception.BrokenRule is CurrentPasswordMustMatchRule)
            {
                return ClientProblems.Problem(StatusCodes.Status403Forbidden, ApiErrorCodes.Forbidden, exception.BrokenRule.Message);
            }
            catch (BuisnessRuleValidationException exception)
            {
                return ClientProblems.From(exception.BrokenRule);
            }
        }
    }
}
