using Dara.Contracts.Plugins.Values;

namespace Dara.Api.IntegrationTests.Hosting;

// a real plugin of the repository as an uploaded file
public static class SamplePlugin
{
    public static byte[] File => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Dara.Plugins.Randomizer.dll"));

    // a new plugin; without a server it goes to the default one
    public static FormContent Form(string name, Guid? serverId = null)
    {
        var fields = new Dictionary<string, string> { [PluginFormFields.Name] = name };
        if (serverId is { } id)
            fields[PluginFormFields.ServerId] = id.ToString();
        return new FormContent(fields, PluginFormFields.File, File);
    }

    // the next release of a plugin
    public static FormContent Release() => new(new Dictionary<string, string>(), PluginFormFields.File, File);
}
