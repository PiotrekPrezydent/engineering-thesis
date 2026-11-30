using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// one uploaded file, the hash identifies it and its signatures never change
public class PluginRelease : Entity
{
    public PluginReleaseId Id { get; private set; }

    // sha-256 in lowercase hex, also the name of the stored file
    public string Hash { get; private set; }

    public string Version { get; private set; }

    public DateTime UploadedAt { get; private set; }

    public IReadOnlyList<FunctionSignature> Functions { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginRelease() { }
#pragma warning restore CS8618

    private PluginRelease(AssemblyContents contents)
    {
        Id = new PluginReleaseId(Guid.NewGuid());
        Hash = contents.Hash.ToLowerInvariant();
        Version = contents.Version;
        UploadedAt = DateTime.UtcNow;
        Functions = contents.Functions.ToList();
    }

    internal static PluginRelease Create(AssemblyContents contents)
    {
        return new PluginRelease(contents);
    }

    public FunctionSignature? FindFunction(string name)
    {
        return Functions.FirstOrDefault(f => f.Name == name);
    }
}
