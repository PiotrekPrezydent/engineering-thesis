using Dara.Modules.Plugins.Domain.Plugins.Signatures;

namespace Dara.Modules.Plugins.Domain.Plugins.Releases;

// what the server read from one .dll without running it
public record AssemblyContents(string Hash, IReadOnlyList<MethodSignature> Methods) : IValueObject;
