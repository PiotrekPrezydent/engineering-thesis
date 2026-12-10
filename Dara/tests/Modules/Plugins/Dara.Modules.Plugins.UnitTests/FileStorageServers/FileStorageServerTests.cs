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
        var owner = User();

        var server = FileStorageServer.CreateDefault(id, owner, " Dara storage ", " dara-storage ", " http://localhost:5290/dara-plugins/ ",
            """{"apiKey":"key"}""");

        Assert.Equal(id, server.Id);
        Assert.Equal(owner, server.OwnerId);
        Assert.Equal("Dara storage", server.Name);
        Assert.Equal("dara-storage", server.ServerTypeName);
        Assert.Equal("http://localhost:5290/dara-plugins", server.Url);
        Assert.Equal("""{"apiKey":"key"}""", server.AuthConfig);
        Assert.True(server.IsDefault);
        Assert.False(server.IsRemoved);
    }

    [Fact]
    public void EmptyAuthConfigIsAnEmptyObject()
    {
        var server = FileStorageServer.Register(User(), "Local", "memory", "http://localhost", null);

        Assert.Equal("{}", server.AuthConfig);
        Assert.NotEqual(Guid.Empty, server.Id.Value);
        Assert.False(server.IsDefault);
    }

    [Fact]
    public void NameAndTypeMustBeProvided()
    {
        AssertBroken<StorageServerNameMustBeProvidedRule>(() => FileStorageServer.Register(User(), " ", "dara-storage", "http://localhost", null));
        AssertBroken<StorageServerTypeMustBeProvidedRule>(() => FileStorageServer.Register(User(), "Local", "", "http://localhost", null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dara-plugins")]
    [InlineData("/dara-plugins")]
    [InlineData("ftp://localhost/dara-plugins")]
    public void UrlMustBeAbsoluteHttp(string url)
    {
        AssertBroken<StorageServerUrlMustBeAbsoluteRule>(() => FileStorageServer.Register(User(), "Local", "dara-storage", url, null));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"key\"")]
    [InlineData("{apiKey}")]
    public void AuthConfigMustBeJsonObject(string authConfig)
    {
        AssertBroken<StorageServerAuthConfigMustBeJsonObjectRule>(
            () => FileStorageServer.Register(User(), "Local", "dara-storage", "http://localhost", authConfig));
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
