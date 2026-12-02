using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

// what the server read from one .dll without running it
public record AssemblyContents(
    string Hash,
    string Version,
    IReadOnlyList<FunctionSignature> Functions,
    IReadOnlyList<FunctionHint> Hints) : IValueObject;
