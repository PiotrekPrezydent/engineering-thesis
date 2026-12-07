namespace Dara.Api.Modules.Contracts;

// requests of the identity endpoints

// auth
public sealed record AccountLoginRequest(string Email, string Password);

public sealed record RegisterClientRequest(string RegistrationCode, string Name);

public sealed record ClientLoginRequest(string LoginCode);

public sealed record RefreshTokensRequest(string RefreshToken);

public sealed record LogoutRequest(string? RefreshToken);

// account
public sealed record GetAccountRequest(bool? WithClients);

public sealed record ChangeEmailRequest(string NewEmail, string CurrentPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

// clients of the account; the route value is accountClientId, clientId is always the client that sends the request
public sealed record ListAccountClientsRequest(bool? IncludeRevoked);

public sealed record GetAccountClientRequest(Guid AccountClientId);

public sealed record UpdateAccountClientRequest(string? Name);

public sealed record RevokeAccountClientRequest(Guid AccountClientId);

public sealed record CreateRegistrationCodeRequest(string? ClientName);

public sealed record CreateLoginCodeRequest(Guid AccountClientId);

// users the caller has any access to
public sealed record ListUsersRequest(string? Search);

public sealed record GetUserRequest(Guid UserId);
