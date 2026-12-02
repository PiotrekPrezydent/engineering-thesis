namespace Dara.Modules.Plugins.Application.Releases;

// types the server cannot map, overloads, references outside .net, or a file that is not a .net assembly
public sealed record AssemblyRejected(IReadOnlyList<string> Problems) : AssemblyReadResult;
