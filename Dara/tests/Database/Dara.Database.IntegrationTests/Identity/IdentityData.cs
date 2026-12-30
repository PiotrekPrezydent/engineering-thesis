using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Identity;

internal static class IdentityData
{
    public const string Password = "correct horse battery";

    public static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    // the checks of the module against the database run here, like in a registration
    public static User NewUser(IServiceProvider services, string login, string? email = null) =>
        User.Register(login, email ?? $"{login}@example.com", Password, new ClientId(Guid.NewGuid()), Now,
            services.GetRequiredService<IPasswordHasher>(), services.GetRequiredService<IUserUniquenessChecker>());
}
