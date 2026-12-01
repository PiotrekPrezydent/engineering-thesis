using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Releases;

public static class PluginAssemblyReaderExtensions
{
    // the contents of the file, or the exception with what the author must fix
    public static AssemblyContents ReadOrThrow(this IPluginAssemblyReader reader, byte[] assembly)
    {
        return reader.Read(assembly) switch
        {
            AssemblyRead read => read.Contents,
            AssemblyRejected rejected => throw new PluginAssemblyRejectedException(rejected.Problems),
            var other => throw new InvalidOperationException($"Unknown result {other.GetType().Name}")
        };
    }
}
