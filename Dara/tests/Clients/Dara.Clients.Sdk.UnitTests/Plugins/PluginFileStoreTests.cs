using Dara.Clients.Sdk.Plugins.Files;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class PluginFileStoreTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SavedFileIsReadBackUnderItsHash()
    {
        using var folder = new TemporaryFolder();
        var store = new PluginFileStore(folder.Path);
        byte[] bytes = [1, 2, 3];
        var hash = PluginFileStore.Hash(bytes);

        await store.SaveAsync(hash, bytes, Token);

        Assert.Equal(bytes, await store.ReadVerifiedAsync(hash, Token));
        Assert.Equal([$"{hash}.dll"], Directory.GetFiles(Path.Combine(folder.Path, "plugins")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task ChangedFileIsRemovedOnRead()
    {
        using var folder = new TemporaryFolder();
        var store = new PluginFileStore(folder.Path);
        byte[] bytes = [1, 2, 3];
        var hash = PluginFileStore.Hash(bytes);
        await store.SaveAsync(hash, bytes, Token);
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "plugins", $"{hash}.dll"), [9, 9], Token);

        Assert.Null(await store.ReadVerifiedAsync(hash, Token));
        Assert.Empty(Directory.GetFiles(Path.Combine(folder.Path, "plugins")));
    }

    [Fact]
    public async Task BytesWithAnotherHashAreNotSaved()
    {
        using var folder = new TemporaryFolder();
        var store = new PluginFileStore(folder.Path);

        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(PluginFileStore.Hash([1]), [2], Token));

        Assert.Empty(Directory.GetFiles(folder.Path, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("../state")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("abc")]
    public async Task TextThatIsNotALowerHexHashIsNoFileName(string hash)
    {
        using var folder = new TemporaryFolder();
        var store = new PluginFileStore(folder.Path);

        Assert.False(PluginFileStore.IsValidHash(hash));
        await Assert.ThrowsAsync<ArgumentException>(() => store.ReadVerifiedAsync(hash, Token));
    }

    [Fact]
    public async Task FilesOfUnassignedReleasesAreRemoved()
    {
        using var folder = new TemporaryFolder();
        var store = new PluginFileStore(folder.Path);
        byte[] kept = [1];
        byte[] dropped = [2];
        await store.SaveAsync(PluginFileStore.Hash(kept), kept, Token);
        await store.SaveAsync(PluginFileStore.Hash(dropped), dropped, Token);
        await File.WriteAllTextAsync(Path.Combine(folder.Path, "plugins", "left.tmp"), "", Token);

        var removed = store.RemoveAllExcept(new HashSet<string> { PluginFileStore.Hash(kept) });

        Assert.Equal(2, removed.Count);
        Assert.Equal(kept, await store.ReadVerifiedAsync(PluginFileStore.Hash(kept), Token));
        Assert.Single(Directory.GetFiles(Path.Combine(folder.Path, "plugins")));
    }
}
