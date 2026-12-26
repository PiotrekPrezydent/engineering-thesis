using Dara.Database.IntegrationTests.Groups;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.Identity;
using Dara.Database.IntegrationTests.Plugins;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests;

// the longest text the rules of the domain allow fits in its column, and the column takes nothing longer; the characters are
// polish, because a column counts them in another way than bytes
public class TextLengthTests(LocalDbInstance server)
{
    [Fact]
    public async Task LongestTextsOfIdentityFit()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var login = new string('a', 32);
        var email = $"{new string('b', 254 - "@example.com".Length)}@example.com";
        var name = new string('ż', 50);
        await module.SaveAsync(async services =>
        {
            var user = IdentityData.NewUser(services, login, email);
            var phone = Client.Register(user.Id, ClientKind.PluginHost, ClientDeviceType.Phone, name, 0, IdentityData.Now);
            await services.GetRequiredService<DbContext>().AddRangeAsync([user, phone], TestContext.Current.CancellationToken);
        });

        await AssertFullAsync(module, "Users", "Login", login);
        await AssertFullAsync(module, "Users", "Email", email);
        await AssertFullAsync(module, "Clients", "Name", name);
    }

    [Fact]
    public async Task LongestTextsOfGroupsFit()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var (name, provider, model, prompt) = (new string('ż', 100), new string('ó', 50), new string('ł', 200), new string('ś', 4000));
        // longer than any key, an encrypted text has no limit
        var encryptedKey = new string('k', 10_000);
        var phone = Home.NewMember("Phone");
        var owner = AgentOwner.Create(phone.UserId!);
        var apiKey = owner.AddApiKey(new ApiKeyId(Guid.NewGuid()), name, provider, new EncryptedApiKey(encryptedKey));
        owner.AddConfiguration(name, provider, model, apiKey.Id, null, prompt);
        await module.AddAsync(phone, owner, Group.Create(phone.Id, name, Now));

        await AssertFullAsync(module, "Groups", "Name", name);
        await AssertFullAsync(module, "AgentApiKeys", "Name", name);
        await AssertFullAsync(module, "AgentApiKeys", "ProviderName", provider);
        await AssertFullAsync(module, "AgentConfigurations", "Name", name);
        await AssertFullAsync(module, "AgentConfigurations", "ProviderName", provider);
        await AssertFullAsync(module, "AgentConfigurations", "ModelName", model);
        Assert.Equal([[prompt]], await module.Database.ReadAsync("SELECT SystemPrompt FROM AgentConfigurations"));
        Assert.Equal([[encryptedKey]], await module.Database.ReadAsync("SELECT EncryptedKey FROM AgentApiKeys"));
    }

    [Fact]
    public async Task LongestAnswerOfAPlanFits()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Groups);
        var home = await Home.SaveAsync(module);
        var (message, run) = home.NewRun("check the battery");
        var answer = new string('ź', 2000);
        var tool = home.Phone.Installations.Single();
        run.CreatePlan([new ToolCall(new ToolId(tool.Id, tool.Tools.Single().MethodKey), [])], new TokenUsage(1, 1), Now, answer);
        await module.AddAsync(message, run);

        await AssertFullAsync(module, "ExecutionPlans", "AnswerTemplate", answer);
    }

    [Fact]
    public async Task LongestTextsOfPluginsFit()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Plugins);
        var defaultServer = PluginsData.DefaultServer();
        var plugin = PluginsData.Plugin(defaultServer, new string('ż', 100));
        var subscriber = PluginsData.Subscriber();
        var installation = PluginInstallation.Create(subscriber, plugin);
        // the error of a device may be of any length
        installation.ReportFailure(plugin.CurrentReleaseId, new string('ą', 3000));
        await module.AddAsync(defaultServer, plugin, subscriber, installation);

        await AssertFullAsync(module, "Plugins", "Name", new string('ż', 100));
        await AssertFullAsync(module, "PluginInstallations", "FailureReason", new string('ą', 500));
    }

    // the text is there whole and one character more is refused
    private static async Task AssertFullAsync(SqlModule module, string table, string column, string expected)
    {
        Assert.Equal([[expected]], await module.Database.ReadAsync($"SELECT {column} FROM {table} WHERE {column} = @text", ("@text", expected)));

        var refused = await Assert.ThrowsAsync<SqlException>(() => module.Database.ExecuteAsync(
            $"UPDATE {table} SET {column} = @text WHERE {column} = @old", ("@text", expected + "x"), ("@old", expected)));
        Assert.Equal(2628, refused.Number);
    }
}
