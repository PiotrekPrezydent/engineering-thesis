namespace Dara.Modules.Plugins.Application.Installations.Queries.GetClientManifest;

// only methods available now, from the confirmed release; the client creates the class with its empty constructor, a fixed
// value always replaces the argument of the model and a default one fills a missing argument
public record ManifestMethodDto(
    string MethodKey,
    string TypeFullName,
    string MethodName,
    IReadOnlyList<ManifestValueDto> DefaultValues,
    IReadOnlyList<ManifestValueDto> FixedValues);
