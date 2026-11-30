using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

// one function of the confirmed release on the client, Class.Method like in the plugin
public class InstalledFunction : Entity
{
    public InstallationFunctionId Id { get; private set; }

    public string FunctionName { get; private set; }

    public bool IsEnabled { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private InstalledFunction() { }
#pragma warning restore CS8618

    private InstalledFunction(string functionName)
    {
        Id = new InstallationFunctionId(Guid.NewGuid());
        FunctionName = functionName;
    }

    // a new function waits for the user to enable it
    internal static InstalledFunction CreateDisabled(string functionName)
    {
        return new InstalledFunction(functionName);
    }

    internal void Switch(bool enabled)
    {
        IsEnabled = enabled;
    }
}
