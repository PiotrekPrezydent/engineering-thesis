using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Microsoft.AspNetCore.Identity;
using IdentityOptions = Dara.Modules.Identity.Application.Options.IdentityOptions;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace Dara.Modules.Identity.Infrastructure.Users.Passwords;

// PasswordHasher<T>: PBKDF2-HMAC-SHA512 with a random salt and PasswordHashIterations; the settings are kept in the hash,
// so an old password still works, and a hash with fewer iterations is replaced on the next sign-in
internal class AspNetPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher;

    public AspNetPasswordHasher(IdentityOptions options)
    {
        _hasher = new PasswordHasher<User>(OptionsFactory.Create(new PasswordHasherOptions { IterationCount = options.PasswordHashIterations }));
    }

    // the default implementation does not use the user, the hash carries everything it needs
    public string Hash(string password)
    {
        return _hasher.HashPassword(null!, password);
    }

    public PasswordCheck Verify(string passwordHash, string password)
    {
        return _hasher.VerifyHashedPassword(null!, passwordHash, password) switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
            _ => PasswordCheck.Failed
        };
    }
}
