using Dara.Api.IntegrationTests.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.IntegrationTests;

// the test host is worth as much as it is the same as the real one
public class HostCompositionTests
{
    [Fact]
    public async Task TestHostHasTheServicesOfTheRealHost()
    {
        var settings = TestHost.DefaultSettings();
        var modules = HostModules.Create();
        var test = TestHost.CreateBuilder(settings, modules);

        // the real host insists on a database; nothing connects to it before the start
        settings["ConnectionStrings:Dara"] = "Server=nowhere.invalid;Database=Dara;";
        var real = Program.CreateApplicationBuilder(settings.Select(s => $"--{s.Key}={s.Value}").ToArray());

        Assert.Equal(Describe(real.Services), Describe(test.Services));

        await modules.Identity.DisposeAsync();
        await modules.Groups.DisposeAsync();
        await modules.Plugins.DisposeAsync();
        await modules.Authorization.DisposeAsync();
    }

    // without a database the modules would work in memory and lose everything at a restart
    [Fact]
    public void HostWithoutADatabaseDoesNotStart()
    {
        var settings = TestHost.DefaultSettings();
        settings["ConnectionStrings:Dara"] = "";

        var refusal = Assert.Throws<InvalidOperationException>(
            () => Program.CreateApplicationBuilder(settings.Select(s => $"--{s.Key}={s.Value}").ToArray()));

        Assert.Contains("ConnectionStrings__Dara", refusal.Message);
    }

    // the api copies the .env of a developer to its output; the tests must work the same with and without it
    [Fact]
    public void NoEnvFileIsNextToTheTests()
    {
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, ".env")));
    }

    private static List<string> Describe(IServiceCollection services)
    {
        return services
            .Select(s => $"{s.Lifetime} {s.ServiceType} {s.ServiceKey} {(s.IsKeyedService ? s.KeyedImplementationType : s.ImplementationType)}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
