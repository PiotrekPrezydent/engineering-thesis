using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Plugins.UnitTests.FileStorageServers;

public class FileStorageServerTests
{
    [Fact]
    public void CreatedServerKeepsTrimmedValues()
    {
        var id = new FileStorageServerId(Guid.NewGuid());
        var owner = User();

        var server = FileStorageServer.CreateDefault(id, owner, " Dara storage ", " dara-storage ", " http://localhost:5290/dara-plugins/ ",
            new EncryptedAuthConfig("encrypted"));

        Assert.Equal(id, server.Id);
        Assert.Equal(owner, server.OwnerId);
        Assert.Equal("Dara storage", server.Name);
        Assert.Equal("dara-storage", server.ServerTypeName);
        Assert.Equal("http://localhost:5290/dara-plugins", server.Url);
        Assert.Equal(new EncryptedAuthConfig("encrypted"), server.EncryptedAuthConfig);
        Assert.True(server.IsDefault);
        Assert.False(server.IsRemoved);
    }

    [Fact]
    public void ServerWithoutCredentialsHasNoAuthConfig()
    {
        var server = FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), User(), "Local", "memory", "http://localhost", null);

        Assert.Null(FileStorageServer.ReadAuthConfig(" {} "));
        Assert.Null(FileStorageServer.ReadAuthConfig(null));
        Assert.False(server.HasAuthConfig);
        Assert.NotEqual(Guid.Empty, server.Id.Value);
        Assert.False(server.IsDefault);
    }

    [Fact]
    public void NameAndTypeMustBeProvided()
    {
        AssertBroken<StorageServerNameMustBeProvidedRule>(() => FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), User(), " ", "dara-storage", "http://localhost", null));
        AssertBroken<StorageServerTypeMustBeProvidedRule>(() => FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), User(), "Local", "", "http://localhost", null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dara-plugins")]
    [InlineData("/dara-plugins")]
    [InlineData("ftp://localhost/dara-plugins")]
    public void UrlMustBeAbsoluteHttp(string url)
    {
        AssertBroken<StorageServerUrlMustBeAbsoluteRule>(() => FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), User(), "Local", "dara-storage", url, null));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"key\"")]
    [InlineData("{apiKey}")]
    public void AuthConfigMustBeJsonObject(string authConfig)
    {
        AssertBroken<StorageServerAuthConfigMustBeJsonObjectRule>(
            () => FileStorageServer.ReadAuthConfig(authConfig));
    }

    [Fact]
    public void ConnectionChangesWithTheSameRules()
    {
        var server = Server();

        server.ChangeConnection("https://files.example/dara", new EncryptedAuthConfig("other"));

        Assert.Equal("https://files.example/dara", server.Url);
        Assert.Equal(new EncryptedAuthConfig("other"), server.EncryptedAuthConfig);
        AssertBroken<StorageServerUrlMustBeAbsoluteRule>(() => server.ChangeConnection("files", null));
    }

    // its row stays for the old plugins, but nobody looks after the server any more
    [Fact]
    public void RemovedServerTakesNoPluginAndNoChange()
    {
        var server = Server();
        server.Remove(livePluginCount: 0);

        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.AddSample());
        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.Rename("Files"));
        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.ChangeConnection("https://files.example/dara", null));
        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.EnsureMayBeScanned(Now, TimeSpan.Zero));
        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.MarkScanned(Now));
        AssertBroken<StorageServerMustNotBeRemovedRule>(() => server.Remove(livePluginCount: 0));
    }
}
