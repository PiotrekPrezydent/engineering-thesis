using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Identity;

// two requests that found no such value yet: the module checked both, only the database can refuse the second one
public class IdentityUniqueValuesTests(LocalDbInstance server)
{
    [Fact]
    public async Task LoginBelongsToOneAccountWhateverTheCase()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);

        await module.AssertSecondIsRefusedAsync("IX_Users_Login",
            services => AddAsync(services, IdentityData.NewUser(services, "alice", "first@example.com")),
            services => AddAsync(services, IdentityData.NewUser(services, "ALICE", "second@example.com")));
    }

    [Fact]
    public async Task EmailBelongsToOneAccountWhateverTheCase()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);

        await module.AssertSecondIsRefusedAsync("IX_Users_NormalizedEmail",
            services => AddAsync(services, IdentityData.NewUser(services, "alice", "home@example.com")),
            services => AddAsync(services, IdentityData.NewUser(services, "bob", "Home@Example.com")));
    }

    [Fact]
    public async Task AccountHasOneMainClientAndAnyNumberOfOthers()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var userId = new UserId(Guid.NewGuid());
        await module.AddAsync(Phone(0), Phone(1));

        await module.AssertSecondIsRefusedAsync("IX_Clients_UserId_IsMain",
            services => AddAsync(services, Client.CreateMain(new ClientId(Guid.NewGuid()), userId, "alice", IdentityData.Now)),
            services => AddAsync(services, Client.CreateMain(new ClientId(Guid.NewGuid()), userId, "alice", IdentityData.Now)));

        Client Phone(int earlier) => Client.Register(userId, ClientKind.PluginHost, ClientDeviceType.Phone, null, earlier, IdentityData.Now);
    }

    // with two sessions a revocation would end only one of them
    [Fact]
    public async Task ClientHasOneSession()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var (clientId, userId) = (new ClientId(Guid.NewGuid()), new UserId(Guid.NewGuid()));

        await module.AssertSecondIsRefusedAsync("IX_UserSessions_ClientId",
            services => AddAsync(services, UserSession.StartWithTokens(clientId, userId, "first", IdentityData.Now, TimeSpan.FromDays(30))),
            services => AddAsync(services, UserSession.StartWithTokens(clientId, userId, "second", IdentityData.Now, TimeSpan.FromDays(30))));
    }

    private static async Task AddAsync(IServiceProvider services, object entity) =>
        await services.GetRequiredService<DbContext>().AddAsync(entity, TestContext.Current.CancellationToken);
}
