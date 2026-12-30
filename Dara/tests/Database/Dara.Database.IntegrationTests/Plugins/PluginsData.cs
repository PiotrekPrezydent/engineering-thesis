using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Subscribers;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Plugins;

// new aggregates of the module with the values a test does not care about
internal static class PluginsData
{
    public static UserId NewUserId() => new(Guid.NewGuid());

    public static FileStorageServer DefaultServer(string name = "Default") =>
        FileStorageServer.CreateDefault(new FileStorageServerId(Guid.NewGuid()), NewUserId(), name, "memory", "http://memory.test/default", null);

    public static FileStorageServer Server(string name = "Own", EncryptedAuthConfig? authConfig = null) =>
        FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), NewUserId(), name, "memory", "http://memory.test/own", authConfig);

    public static Plugin Plugin(FileStorageServer server, string name = "Files", UserId? ownerId = null) =>
        Dara.Modules.Plugins.Domain.Plugins.Plugin.Create(server, ownerId ?? NewUserId(), [], name, null, Contents('a'), Now, []);

    public static AssemblyContents Contents(char hash) => new(new string(hash, 64), []);

    public static PluginSubscriber Subscriber() => PluginSubscriber.Register(new ClientId(Guid.NewGuid()), NewUserId(), hostsPlugins: true);
}
