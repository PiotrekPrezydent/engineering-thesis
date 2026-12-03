using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Modules.Plugins.UnitTests.FileStorageServers;

public class FileStorageServerTests
{
    [Fact]
    public void CreatedServerKeepsTrimmedValues()
    {
        var id = new FileStorageServerId(Guid.NewGuid());

        var server = FileStorageServer.Create(" Dara storage ", " dara-storage ", " http://localhost:5290/dara-plugins/ ",
            """{"apiKey":"key"}""", isDefault: true, id);

        Assert.Equal(id, server.Id);
        Assert.Equal("Dara storage", server.Name);
        Assert.Equal("dara-storage", server.TypeName);
        Assert.Equal("http://localhost:5290/dara-plugins", server.Url);
        Assert.Equal("""{"apiKey":"key"}""", server.AuthConfig);
        Assert.True(server.IsDefault);
    }

    [Fact]
    public void EmptyAuthConfigIsAnEmptyObject()
    {
        var server = FileStorageServer.Create("Local", "memory", "http://localhost", null, isDefault: false);

        Assert.Equal("{}", server.AuthConfig);
        Assert.NotEqual(Guid.Empty, server.Id.Value);
    }

    [Fact]
    public void NameAndTypeMustBeProvided()
    {
        AssertBroken<StorageServerNameMustBeProvidedRule>(() => FileStorageServer.Create(" ", "dara-storage", "http://localhost", null, false));
        AssertBroken<StorageServerTypeMustBeProvidedRule>(() => FileStorageServer.Create("Local", "", "http://localhost", null, false));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dara-plugins")]
    [InlineData("/dara-plugins")]
    [InlineData("ftp://localhost/dara-plugins")]
    public void UrlMustBeAbsoluteHttp(string url)
    {
        AssertBroken<StorageServerUrlMustBeAbsoluteRule>(() => FileStorageServer.Create("Local", "dara-storage", url, null, false));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"key\"")]
    [InlineData("{apiKey}")]
    public void AuthConfigMustBeJsonObject(string authConfig)
    {
        AssertBroken<StorageServerAuthConfigMustBeJsonObjectRule>(
            () => FileStorageServer.Create("Local", "dara-storage", "http://localhost", authConfig, false));
    }

    [Fact]
    public void ConnectionChangesWithTheSameRules()
    {
        var server = Server();

        server.ChangeConnection("https://files.example/dara", """{"apiKey":"other"}""");

        Assert.Equal("https://files.example/dara", server.Url);
        Assert.Equal("""{"apiKey":"other"}""", server.AuthConfig);
        AssertBroken<StorageServerUrlMustBeAbsoluteRule>(() => server.ChangeConnection("files", null));
    }
}
