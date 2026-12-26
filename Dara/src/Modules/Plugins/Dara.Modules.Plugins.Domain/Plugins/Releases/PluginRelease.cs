using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;

namespace Dara.Modules.Plugins.Domain.Plugins.Releases;

// one uploaded file, the hash identifies it and nothing in it ever changes
public class PluginRelease : Entity
{
    // the folder of uploaded files on every server, other folders are the server's own
    public const string UploadsFolder = "users/";

    public PluginReleaseId Id { get; private set; }

    // sha-256 in lowercase hex of the stored file
    public string Hash { get; private set; }

    // the path of the file on the server of the plugin, users/<owner id>/<plugin id>/<release id>.dll; of this
    // release alone, so the file of a failed upload can go while the same bytes are uploaded again. Older releases have the
    // hash in place of the id
    public string FileKey { get; private set; }

    public DateTime UploadedAt { get; private set; }

    public IReadOnlyList<MethodSignature> Methods { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginRelease() { }
#pragma warning restore CS8618

    private PluginRelease(AssemblyContents contents, UserId ownerId, PluginId pluginId, DateTime now)
    {
        Id = new PluginReleaseId(Guid.NewGuid());
        Hash = contents.Hash.ToLowerInvariant();
        FileKey = $"{UploadsFolder}{ownerId.Value}/{pluginId.Value}/{Id.Value}.dll";
        UploadedAt = now;
        Methods = contents.Methods.ToList();
    }

    internal static PluginRelease Create(AssemblyContents contents, UserId ownerId, PluginId pluginId, DateTime now)
    {
        return new PluginRelease(contents, ownerId, pluginId, now);
    }

    public MethodSignature? FindMethod(string key)
    {
        return Methods.FirstOrDefault(m => m.Key == key);
    }
}
