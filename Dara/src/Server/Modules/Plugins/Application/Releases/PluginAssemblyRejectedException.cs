namespace Dara.Server.Modules.Plugins.Application.Releases;

// the uploaded file cannot be mapped; the api answers with the problems, nothing was saved
public class PluginAssemblyRejectedException : Exception
{
    public IReadOnlyList<string> Problems { get; }

    public PluginAssemblyRejectedException(IReadOnlyList<string> problems) : base(string.Join("; ", problems))
    {
        Problems = problems;
    }
}
