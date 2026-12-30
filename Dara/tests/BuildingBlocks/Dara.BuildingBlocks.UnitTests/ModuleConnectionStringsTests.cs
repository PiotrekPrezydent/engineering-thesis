using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.UnitTests;

// the api and the program that migrates the databases must mean the same database
public class ModuleConnectionStringsTests
{
    [Fact]
    public void ModuleHasADatabaseOfItsOwnOnTheSharedServer()
    {
        var address = Read("Groups", ("ConnectionStrings:Dara", "Server=db;Database=Dara;User ID=dara"));

        Assert.Equal(("db", "Dara_Groups", "dara"), (address.DataSource, address.InitialCatalog, address.UserID));
    }

    [Fact]
    public void ModuleCanLiveOnAServerOfItsOwn()
    {
        var address = Read("Groups", ("ConnectionStrings:Dara", "Server=db;Database=Dara"), ("ConnectionStrings:Groups", "Server=other;Database=Talks"));

        Assert.Equal(("other", "Talks"), (address.DataSource, address.InitialCatalog));
    }

    // a module that kept its state somewhere else would lose it without a word
    [Fact]
    public void ModuleWithoutAnAddressIsRefused()
    {
        var refusal = Assert.Throws<InvalidOperationException>(() => Read("Groups", ("ConnectionStrings:Identity", "Server=db;Database=Dara_Identity")));

        Assert.Contains("ConnectionStrings:Groups", refusal.Message);
    }

    private static SqlConnectionStringBuilder Read(string module, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, string? (s) => s.Value))
            .Build();
        return new SqlConnectionStringBuilder(ModuleConnectionStrings.Of(configuration, module));
    }
}
