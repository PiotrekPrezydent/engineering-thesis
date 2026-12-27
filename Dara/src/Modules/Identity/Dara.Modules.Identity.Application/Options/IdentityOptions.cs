namespace Dara.Modules.Identity.Application.Options;

public record IdentityOptions
{
    // a client session: every new refresh token gets the full lifetime (30 days from the last refresh)
    public TimeSpan RefreshTokenLifetime { get; init; } = TimeSpan.FromDays(30);

    // a used refresh token works once more within this time, for a client that lost the answer with the new one; zero
    // turns it off. Longer than the 100 s a client waits for an answer, so a request that timed out can be sent again
    public TimeSpan RefreshTokenGracePeriod { get; init; } = TimeSpan.FromMinutes(2);

    // a sign-in of the panel (the cookie of a browser) ends after this time without a request
    public TimeSpan PanelSignInIdleLifetime { get; init; } = TimeSpan.FromDays(30);

    // a use of the panel sign-in is saved at most this often, not with every request; much shorter than the idle lifetime
    public TimeSpan PanelSignInUseInterval { get; init; } = TimeSpan.FromMinutes(5);

    // a registration code of the panel registers one new client within this time
    public TimeSpan ClientRegistrationCodeLifetime { get; init; } = TimeSpan.FromMinutes(10);

    // a login code of the panel is used once within this time
    public TimeSpan ClientLoginCodeLifetime { get; init; } = TimeSpan.FromMinutes(10);

    // how often the expired codes of both kinds are removed from the database
    public TimeSpan ExpiredClientCodesInterval { get; init; } = TimeSpan.FromMinutes(10);

    // PBKDF2-HMAC-SHA512: 220 000 is what OWASP recommends; a hash with fewer is replaced when its account signs in
    public int PasswordHashIterations { get; init; } = 220_000;
}
