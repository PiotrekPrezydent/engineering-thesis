namespace Dara.Clients.Core.Session;

// the end of a registration or a sign-in: the ids on success, otherwise the status and problem details of the refusal
public sealed record SignInResult(bool Succeeded, Guid? UserId, Guid? ClientId, string? Error)
{
    public static SignInResult Success(Guid userId, Guid clientId) => new(true, userId, clientId, null);

    public static SignInResult Failure(string error) => new(false, null, null, error);
}
