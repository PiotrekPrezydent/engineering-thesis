using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;

namespace Dara.Modules.Plugins.Domain.Plugins.Documentation;

// what people wrote about the methods of one release; it never changes, an edit is a new documentation of the release
public class PluginDocumentation : Entity
{
    public PluginDocumentationId Id { get; private set; }

    public PluginReleaseId ReleaseId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    // a method nobody described has no entry
    public IReadOnlyList<MethodDocumentation> Methods { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginDocumentation() { }
#pragma warning restore CS8618

    private PluginDocumentation(PluginReleaseId releaseId, IReadOnlyList<MethodDocumentation> methods, DateTime now)
    {
        Id = new PluginDocumentationId(Guid.NewGuid());
        ReleaseId = releaseId;
        CreatedAt = now;
        Methods = methods.ToList();
    }

    internal static PluginDocumentation Create(PluginReleaseId releaseId, IReadOnlyList<MethodDocumentation> methods, DateTime now)
    {
        return new PluginDocumentation(releaseId, methods, now);
    }

    public MethodDocumentation? FindMethod(string methodKey)
    {
        return Methods.FirstOrDefault(m => m.MethodKey == methodKey);
    }

    // the order of the methods and of their parameters says nothing
    internal bool HasSameContent(IReadOnlyList<MethodDocumentation> methods)
    {
        return Methods.Count == methods.Count
            && Methods.OrderBy(m => m.MethodKey).Zip(methods.OrderBy(m => m.MethodKey)).All(pair =>
                pair.First.MethodKey == pair.Second.MethodKey
                && pair.First.Description == pair.Second.Description
                && pair.First.Parameters.ToHashSet().SetEquals(pair.Second.Parameters));
    }

    // without the methods and parameters the new file does not have
    internal IReadOnlyList<MethodDocumentation> CopyFor(IReadOnlyList<MethodSignature> signatures)
    {
        return Methods
            .Join(signatures, m => m.MethodKey, s => s.Key, (method, signature) => method with
            {
                Parameters = method.Parameters.Where(p => signature.FindParameter(p.ParameterName) is not null).ToList()
            })
            .ToList();
    }
}
