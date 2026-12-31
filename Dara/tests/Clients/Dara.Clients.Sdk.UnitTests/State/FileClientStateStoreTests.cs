using Dara.Clients.Sdk.State;

namespace Dara.Clients.Sdk.UnitTests.State;

public class FileClientStateStoreTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SavedStateIsLoadedBack()
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(folder.Path);
        var state = new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh-1", new Uri("https://dara.test"));

        await store.SaveAsync(state, Token);

        Assert.Equal(state, await new FileClientStateStore(folder.Path).LoadAsync(Token));
    }

    [Fact]
    public async Task StateOfAnOlderClientHasNoServer()
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(folder.Path);
        await File.WriteAllTextAsync(store.FilePath,
            """{ "userId": "00000000-0000-0000-0000-000000000001", "clientId": "00000000-0000-0000-0000-000000000002", "refreshToken": "x" }""", Token);

        var state = await store.LoadAsync(Token);

        Assert.Equal("x", state!.RefreshToken);
        Assert.Null(state.ServerUrl);
    }

    [Fact]
    public async Task SaveReplacesTheFileAndLeavesNoTemporaryFile()
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(folder.Path);
        var clientId = Guid.NewGuid();

        await store.SaveAsync(new ClientState(Guid.NewGuid(), clientId, "refresh-1"), Token);
        await store.SaveAsync(new ClientState(Guid.NewGuid(), clientId, "refresh-2"), Token);

        Assert.Equal("refresh-2", (await store.LoadAsync(Token))!.RefreshToken);
        Assert.Equal([FileClientStateStore.FileName], Directory.GetFiles(folder.Path).Select(Path.GetFileName));
    }

    [Fact]
    public async Task SaveCreatesAMissingFolder()
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(Path.Combine(folder.Path, "instance"));

        await store.SaveAsync(new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh"), Token);

        Assert.NotNull(await store.LoadAsync(Token));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("""{ "userId": "00000000-0000-0000-0000-000000000001", "clientId": "00000000-0000-0000-0000-000000000002" }""")]
    [InlineData("""{ "userId": "00000000-0000-0000-0000-000000000001", "clientId": "00000000-0000-0000-0000-000000000000", "refreshToken": "x" }""")]
    public async Task BrokenOrIncompleteFileIsNoState(string content)
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(folder.Path);
        await File.WriteAllTextAsync(store.FilePath, content, Token);

        Assert.Null(await store.LoadAsync(Token));
    }

    [Fact]
    public async Task MissingFileIsNoStateAndClearRemovesTheFile()
    {
        using var folder = new TemporaryFolder();
        var store = new FileClientStateStore(folder.Path);
        Assert.Null(await store.LoadAsync(Token));

        await store.SaveAsync(new ClientState(Guid.NewGuid(), Guid.NewGuid(), "refresh"), Token);
        await store.ClearAsync(Token);

        Assert.False(File.Exists(store.FilePath));
        Assert.Null(await store.LoadAsync(Token));
    }
}
