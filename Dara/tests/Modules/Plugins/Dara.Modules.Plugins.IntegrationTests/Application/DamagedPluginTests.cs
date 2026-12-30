using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Infrastructure.Releases;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// anybody may upload any bytes, a file that cannot be read is refused like every other wrong file
public class DamagedPluginTests
{
    [Fact]
    public async Task DamagedFileIsRefusedAndNothingIsSaved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var assembly = Scenario.Plugin();

        var refused = await Assert.ThrowsAsync<PluginAssemblyRejectedException>(
            () => Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", assembly[..(assembly.Length / 2)]));

        Assert.NotEmpty(refused.Problems);
        Assert.Empty(await Scenario.GetPluginIdsAsync(host, host.DefaultServer.Id.Value));
        Assert.Empty(host.Files.Keys);
    }

    // a change in one place may leave a plugin that still can be read, but it never ends in another error
    [Fact]
    public void FileWithAWrongByteIsReadOrRefused()
    {
        var reader = new MetadataPluginAssemblyReader();
        var assembly = Scenario.Plugin();
        var refused = 0;

        for (var position = 0; position < assembly.Length; position += 5)
        {
            var damaged = assembly.ToArray();
            damaged[position] = (position % 3) switch { 0 => 0x00, 1 => 0xFF, _ => (byte)(damaged[position] ^ 0x01) };
            refused += IsRefused(reader, damaged, $"byte {position} is {damaged[position]}") ? 1 : 0;
        }

        Assert.NotEqual(0, refused);
    }

    [Fact]
    public void FileCutShortIsReadOrRefused()
    {
        var reader = new MetadataPluginAssemblyReader();
        var assembly = Scenario.Plugin();

        for (var length = 0; length < assembly.Length; length += 29)
            IsRefused(reader, assembly[..length], $"{length} bytes");
    }

    // the runtime has a native library with this name, which has nothing to do with a plugin
    [Fact]
    public async Task PluginNamedLikeANativeLibraryIsAccepted()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var assembly = TestAssemblies.Compile("namespace Sample.Plugin; public class Tools { public void Run() { } }", "coreclr");

        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", assembly);

        var plugin = await Scenario.GetPluginAsync(host, pluginId);
        Assert.Equal(["Tools.Run"], plugin.Methods.Select(m => m.MethodKey));
    }

    private static bool IsRefused(MetadataPluginAssemblyReader reader, byte[] bytes, string damage)
    {
        try
        {
            reader.ReadOrThrow(bytes);
            return false;
        }
        catch (PluginAssemblyRejectedException)
        {
            return true;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"{damage}: {exception.GetType().Name}", exception);
        }
    }
}
