using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.FileStorageServers;

namespace Dara.Modules.Plugins.Domain.Plugins;

// one uploaded file, the hash identifies it and its signatures never change
public class PluginRelease : Entity
{
    public PluginReleaseId Id { get; private set; }

    // sha-256 in lowercase hex of the stored file
    public string Hash { get; private set; }

    public string Version { get; private set; }

    public DateTime UploadedAt { get; private set; }

    public IReadOnlyList<FunctionSignature> Functions { get; private set; }

    // where the file was stored at upload, a later change of the collection moves no file
    public FileStorageServerId FileStorageServerId { get; private set; }

    public string ContainerPath { get; private set; }

    // <plugin id>/<hash>.dll inside the container
    public string RemoteFileName { get; private set; }

    // the last download whose bytes matched the hash
    public DateTime? LastValidatedAt { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginRelease() { }
#pragma warning restore CS8618

    private PluginRelease(AssemblyContents contents, PluginId pluginId, FileStorageServerId storageServerId, string containerPath)
    {
        Id = new PluginReleaseId(Guid.NewGuid());
        Hash = contents.Hash.ToLowerInvariant();
        Version = contents.Version;
        UploadedAt = DateTime.UtcNow;
        Functions = contents.Functions.ToList();
        FileStorageServerId = storageServerId;
        ContainerPath = containerPath;
        RemoteFileName = $"{pluginId.Value}/{Hash}.dll";
    }

    internal static PluginRelease Create(AssemblyContents contents, PluginId pluginId, FileStorageServerId storageServerId,
        string containerPath)
    {
        return new PluginRelease(contents, pluginId, storageServerId, containerPath);
    }

    // the path of the file on its server
    public string ObjectKey => $"{ContainerPath}/{RemoteFileName}";

    // the downloaded bytes had the hash of the release
    public void MarkValidated(DateTime validatedAt)
    {
        LastValidatedAt = validatedAt;
    }

    public FunctionSignature? FindFunction(string name)
    {
        return Functions.FirstOrDefault(f => f.Name == name);
    }
}
