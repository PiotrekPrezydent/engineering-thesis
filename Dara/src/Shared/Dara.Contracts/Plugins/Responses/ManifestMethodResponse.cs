namespace Dara.Contracts.Plugins.Responses;

// the client creates the class with its empty constructor and calls the method; a fixed value always replaces the
// argument of the model, a default one fills a missing argument
public record ManifestMethodResponse(
    string MethodKey,
    string TypeFullName,
    string MethodName,
    IReadOnlyList<ManifestValueResponse> DefaultValues,
    IReadOnlyList<ManifestValueResponse> FixedValues);
