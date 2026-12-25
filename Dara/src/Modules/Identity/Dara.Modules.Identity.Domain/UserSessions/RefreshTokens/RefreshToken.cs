namespace Dara.Modules.Identity.Domain.UserSessions.RefreshTokens;

// one refresh token of a session; only the hash of the token is stored, the token itself goes to the client once
public class RefreshToken : Entity
{
    public RefreshTokenId Id { get; private set; }
    public string TokenHash { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    // set when the token was exchanged for a new one
    public DateTime? ConsumedAt { get; private set; }
    // set on sign-out, on a new sign-in of the client, on revocation and when a used token comes back
    public DateTime? RevokedAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private RefreshToken() { }
#pragma warning restore CS8618

    private RefreshToken(string tokenHash, DateTime issuedAt, DateTime expiresAt)
    {
        Id = new RefreshTokenId(Guid.NewGuid());
        TokenHash = tokenHash;
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
    }

    internal static RefreshToken Create(string tokenHash, DateTime now, TimeSpan lifetime)
    {
        return new RefreshToken(tokenHash, now, now + lifetime);
    }

    public bool IsActive(DateTime now)
    {
        return ConsumedAt == null && RevokedAt == null && ExpiresAt > now;
    }

    public bool IsExpired(DateTime now)
    {
        return ExpiresAt <= now;
    }

    internal void Consume(DateTime now)
    {
        ConsumedAt = now;
    }

    internal void Revoke(DateTime now)
    {
        RevokedAt ??= now;
    }
}