using Dara.Api.Modules.Contracts;
using Dara.Modules.Identity.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Identity;

// the account, its clients and the users the caller has access to. A client of the account is the route value
// accountClientId, clientId is always the client that sends the request; the antiforgery token of the panel stays in
// Common/AccountAntiforgeryEndpoints.cs
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/account").RequireAuthorization();

        account.MapGet("", GetAccountAsync);
        account.MapPut("/email", ChangeEmailAsync);
        account.MapPut("/password", ChangePasswordAsync);

        var clients = account.MapGroup("/clients");

        clients.MapGet("", ListClientsAsync);
        clients.MapGet("/{accountClientId:guid}", GetClientAsync);
        clients.MapPatch("/{accountClientId:guid}", UpdateClientAsync);
        clients.MapPost("/{accountClientId:guid}/revoke", RevokeClientAsync);
        clients.MapPost("/registration-code", CreateRegistrationCodeAsync);
        clients.MapPost("/{accountClientId:guid}/login-code", CreateLoginCodeAsync);

        var users = app.MapGroup("/users").RequireAuthorization();

        users.MapGet("", ListUsersAsync);
        users.MapGet("/{userId:guid}", GetUserAsync);

        return app;
    }

    private static async Task<IResult> GetAccountAsync(IIdentityModule module, Guid clientId, [AsParameters] GetAccountRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ChangeEmailAsync(IIdentityModule module, Guid clientId, ChangeEmailRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ChangePasswordAsync(IIdentityModule module, Guid clientId, ChangePasswordRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ListClientsAsync(IIdentityModule module, Guid clientId, [AsParameters] ListAccountClientsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetClientAsync(IIdentityModule module, Guid clientId, [AsParameters] GetAccountClientRequest request)
    {
        return TypedResults.Ok();
    }

    // a new name of the client
    private static async Task<IResult> UpdateClientAsync(IIdentityModule module, Guid clientId, Guid accountClientId, UpdateAccountClientRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> RevokeClientAsync(IIdentityModule module, Guid clientId, [AsParameters] RevokeAccountClientRequest request)
    {
        return TypedResults.Ok();
    }

    // a code that registers one new client
    private static async Task<IResult> CreateRegistrationCodeAsync(IIdentityModule module, Guid clientId, CreateRegistrationCodeRequest request)
    {
        return TypedResults.Ok();
    }

    // a code that signs in an existing client once
    private static async Task<IResult> CreateLoginCodeAsync(IIdentityModule module, Guid clientId, [AsParameters] CreateLoginCodeRequest request)
    {
        return TypedResults.Ok();
    }

    // the accounts the caller has any access to
    private static async Task<IResult> ListUsersAsync(IIdentityModule module, Guid clientId, [AsParameters] ListUsersRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetUserAsync(IIdentityModule module, Guid clientId, [AsParameters] GetUserRequest request)
    {
        return TypedResults.Ok();
    }
}
