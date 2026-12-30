using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.Releases;

public sealed record AssemblyRead(AssemblyContents Contents) : AssemblyReadResult;
