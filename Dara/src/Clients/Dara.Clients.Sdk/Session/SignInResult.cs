namespace Dara.Clients.Sdk.Session;

// the end of a registration or a sign-in: the ids on success, otherwise the code of the problem (invalid_registration_code,
// invalid_login_code, invalid_client_kind, client_revoked), so the app reacts by the code, and the text of the refusal
public sealed record SignInResult(bool Succeeded, Guid? UserId, Guid? ClientId, string? ErrorCode, string? Error)
{
    // the pause the server asks for (Retry-After), next to too_many_requests
    public TimeSpan? RetryAfter { get; init; }

    public static SignInResult Success(Guid userId, Guid clientId) => new(true, userId, clientId, null, null);

    public static SignInResult Failure(string? errorCode, string error) => new(false, null, null, errorCode, error);
}
